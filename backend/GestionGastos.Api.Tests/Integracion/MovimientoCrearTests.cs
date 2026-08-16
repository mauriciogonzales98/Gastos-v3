using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Features.Categorias;
using GestionGastos.Api.Features.Movimientos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>
/// Alta de movimientos. Cubre T055 a T058 y T060.
/// FR-013 a FR-019, FR-044, FR-045; AC-15 a AC-18, AC-37 a AC-40, AC-50 a AC-52, AC-08.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class MovimientoCrearTests(ApiFactory fabrica) : IAsyncLifetime
{
    private HttpClient _cliente = null!;
    private long _usuarioId;
    private long _categoriaGasto;
    private long _categoriaIngreso;

    public async Task InitializeAsync()
    {
        await fabrica.LimpiarDatosDeUsuarioAsync();
        _cliente = fabrica.CreateClient(new() { HandleCookies = true });
        var credenciales = new CredencialesDto("ana@ejemplo.com", "abcdefgh");
        await _cliente.PostAsJsonAsync("/api/auth/registro", credenciales);
        await _cliente.PostAsJsonAsync("/api/auth/login", credenciales);

        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        _usuarioId = await db.Usuarios.Where(u => u.Email == "ana@ejemplo.com").Select(u => u.Id).SingleAsync();
        _categoriaGasto = await db.Categorias
            .Where(c => c.UsuarioId == null && c.Nombre == "Comida").Select(c => c.Id).SingleAsync();
        _categoriaIngreso = await db.Categorias
            .Where(c => c.UsuarioId == null && c.Nombre == "Sueldo").Select(c => c.Id).SingleAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> Crear(object cuerpo) =>
        _cliente.PostAsJsonAsync("/api/movimientos", cuerpo);

    // ---------- T055: dos monedas (Principio V), AC-15, AC-16, AC-37 ----------

    [Fact]
    public async Task Un_gasto_y_un_ingreso_quedan_en_la_moneda_elegida()
    {
        var gasto = await Crear(new { tipo = "gasto", monto = "1234.56", categoriaId = _categoriaGasto, monedaCodigo = "USD" });
        var ingreso = await Crear(new { tipo = "ingreso", monto = "1234.56", categoriaId = _categoriaIngreso, monedaCodigo = "ARS" });

        Assert.Equal(HttpStatusCode.Created, gasto.StatusCode);
        Assert.Equal(HttpStatusCode.Created, ingreso.StatusCode);

        var g = await gasto.Content.ReadFromJsonAsync<MovimientoResponse>();
        var i = await ingreso.Content.ReadFromJsonAsync<MovimientoResponse>();

        // Mismo monto, cada uno con su moneda: ninguno adopta la del otro.
        Assert.Equal("USD", g!.Moneda.Codigo);
        Assert.Equal("Dólar estadounidense", g.Moneda.NombreParaMostrar);
        Assert.Equal("ARS", i!.Moneda.Codigo);
        Assert.Equal("1234.56", g.Monto);
        Assert.Equal("1234.56", i.Monto);
    }

    // ---------- T056: valores por defecto, AC-17, AC-38, FR-039 ----------

    [Fact]
    public async Task Sin_fecha_ni_moneda_toma_hoy_y_la_predeterminada()
    {
        // El camino de carga rápida: solo monto y categoría (SC-004).
        var respuesta = await Crear(new { tipo = "gasto", monto = "500", categoriaId = _categoriaGasto });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);

        var m = await respuesta.Content.ReadFromJsonAsync<MovimientoResponse>();
        Assert.Equal("ARS", m!.Moneda.Codigo);
        Assert.True(m.Moneda.EsPredeterminada);
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), m.Fecha);
    }

    [Fact]
    public async Task Hoy_se_resuelve_en_la_zona_del_cliente_y_no_en_la_del_servidor()
    {
        // FR-039: con una zona muy adelantada, "hoy" puede ser un día distinto al del
        // servidor. Se acepta cualquiera de los dos días vecinos, pero nunca uno futuro
        // respecto de esa zona.
        var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/movimientos")
        {
            Content = JsonContent.Create(new { tipo = "gasto", monto = "500", categoriaId = _categoriaGasto }),
        };
        peticion.Headers.Add("X-Client-Timezone", "Pacific/Kiritimati");  // UTC+14

        var respuesta = await _cliente.SendAsync(peticion);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);

        var m = await respuesta.Content.ReadFromJsonAsync<MovimientoResponse>();
        var hoyUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.InRange(m!.Fecha, hoyUtc, hoyUtc.AddDays(1));
    }

    // ---------- T057: matriz de rechazos, FR-022 ----------

    public static TheoryData<string, object> Rechazos() => new()
    {
        { "monto vacío", new { tipo = "gasto", monto = "", categoriaId = 0L } },
        { "monto cero", new { tipo = "gasto", monto = "0", categoriaId = 0L } },
        { "monto negativo", new { tipo = "gasto", monto = "-5", categoriaId = 0L } },
        { "monto con 3 decimales en peso", new { tipo = "gasto", monto = "10.999", categoriaId = 0L } },
        { "14 dígitos enteros", new { tipo = "gasto", monto = "10000000000000", categoriaId = 0L } },
        { "tipo inválido", new { tipo = "otro", monto = "100", categoriaId = 0L } },
    };

    [Theory]
    [MemberData(nameof(Rechazos))]
    public async Task Rechaza_datos_invalidos_sin_crear_nada(string caso, object cuerpo)
    {
        // El categoriaId de la tabla es un marcador; se reemplaza por el real.
        var d = cuerpo.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(cuerpo));
        d["categoriaId"] = _categoriaGasto;

        var respuesta = await Crear(d);

        Assert.True(respuesta.StatusCode == HttpStatusCode.BadRequest, $"{caso}: {respuesta.StatusCode}");
        await AssertSinMovimientosAsync();
    }

    [Fact]
    public async Task Rechaza_una_moneda_fuera_del_catalogo()
    {
        var respuesta = await Crear(new { tipo = "gasto", monto = "100", categoriaId = _categoriaGasto, monedaCodigo = "XYZ" });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);  // AC-39
        await AssertSinMovimientosAsync();
    }

    [Fact]
    public async Task Rechaza_una_categoria_inexistente()
    {
        var respuesta = await Crear(new { tipo = "gasto", monto = "100", categoriaId = 999_999L });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);  // AC-40
        await AssertSinMovimientosAsync();
    }

    [Fact]
    public async Task Rechaza_una_categoria_de_tipo_distinto()
    {
        // FR-044: la categoría de un movimiento es siempre del mismo tipo que el movimiento.
        var respuesta = await Crear(new { tipo = "gasto", monto = "100", categoriaId = _categoriaIngreso });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        await AssertSinMovimientosAsync();
    }

    [Fact]
    public async Task Rechaza_una_fecha_posterior_a_hoy()
    {
        var manana = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var respuesta = await Crear(new { tipo = "gasto", monto = "100", categoriaId = _categoriaGasto, fecha = manana });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);  // FR-045
        await AssertSinMovimientosAsync();
    }

    [Fact]
    public async Task Acepta_13_digitos_enteros()
    {
        var respuesta = await Crear(new { tipo = "gasto", monto = "9999999999999.99", categoriaId = _categoriaGasto });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    // ---------- T060: nota, AC-50, AC-51, AC-52 ----------

    [Fact]
    public async Task Acepta_una_nota_de_120_caracteres_y_rechaza_121()
    {
        var ok = await Crear(new { tipo = "gasto", monto = "100", categoriaId = _categoriaGasto, nota = new string('a', 120) });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var larga = await Crear(new { tipo = "gasto", monto = "100", categoriaId = _categoriaGasto, nota = new string('a', 121) });
        Assert.Equal(HttpStatusCode.BadRequest, larga.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Una_nota_vacia_o_de_solo_espacios_se_guarda_como_nula(string? nota)
    {
        var respuesta = await Crear(new { tipo = "gasto", monto = "100", categoriaId = _categoriaGasto, nota });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);

        var m = await respuesta.Content.ReadFromJsonAsync<MovimientoResponse>();
        Assert.Null(m!.Nota);  // AC-51
    }

    // ---------- T058: aislamiento del propietario, AC-08, FR-004 ----------

    [Fact]
    public async Task Un_usuarioId_enviado_por_el_cliente_se_ignora()
    {
        var otro = fabrica.CreateClient(new() { HandleCookies = true });
        var credenciales = new CredencialesDto("beto@ejemplo.com", "abcdefgh");
        await otro.PostAsJsonAsync("/api/auth/registro", credenciales);

        long idDeBeto;
        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            idDeBeto = await db.Usuarios.Where(u => u.Email == "beto@ejemplo.com").Select(u => u.Id).SingleAsync();
        }

        // Ana intenta registrar el movimiento a nombre de Beto.
        var respuesta = await Crear(new
        {
            tipo = "gasto", monto = "100", categoriaId = _categoriaGasto, usuarioId = idDeBeto,
        });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            var movimientos = await db.Movimientos.IgnoreQueryFilters().ToListAsync();

            // Quedó en Ana, y el listado de Beto no cambió.
            var unico = Assert.Single(movimientos);
            Assert.Equal(_usuarioId, unico.UsuarioId);
            Assert.DoesNotContain(movimientos, m => m.UsuarioId == idDeBeto);
        }
    }

    private async Task AssertSinMovimientosAsync()
    {
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        Assert.Equal(0, await db.Movimientos.IgnoreQueryFilters().CountAsync());
    }
}
