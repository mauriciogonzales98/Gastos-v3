using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Features.Movimientos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>
/// Edición y eliminación. Cubre T075, T076 y T127.
/// FR-020, FR-021, FR-044, FR-049; AC-19, AC-20, AC-21, AC-47, AC-53.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class MovimientoEditarTests(ApiFactory fabrica) : IAsyncLifetime
{
    private HttpClient _cliente = null!;
    private long _usuarioId;
    private long _comida;
    private long _transporte;
    private long _sueldo;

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
        _comida = await db.Categorias.Where(c => c.UsuarioId == null && c.Nombre == "Comida").Select(c => c.Id).SingleAsync();
        _transporte = await db.Categorias.Where(c => c.UsuarioId == null && c.Nombre == "Transporte").Select(c => c.Id).SingleAsync();
        _sueldo = await db.Categorias.Where(c => c.UsuarioId == null && c.Nombre == "Sueldo").Select(c => c.Id).SingleAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.UtcNow);

    private async Task<long> CrearMovimientoAsync(
        long? categoriaId = null, string moneda = "ARS", string? nota = null)
    {
        var respuesta = await _cliente.PostAsJsonAsync("/api/movimientos", new
        {
            tipo = "gasto", monto = "1000", categoriaId = categoriaId ?? _comida,
            monedaCodigo = moneda, nota,
        });
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<MovimientoResponse>())!.Id;
    }

    private Task<HttpResponseMessage> Editar(long id, object cuerpo) =>
        _cliente.PutAsJsonAsync($"/api/movimientos/{id}", cuerpo);

    // ---------- T075: edición (AC-19, AC-20, AC-47, AC-53) ----------

    [Fact]
    public async Task Cambiar_el_monto_se_refleja_en_el_listado()
    {
        var id = await CrearMovimientoAsync();

        var respuesta = await Editar(id, new
        {
            monto = "2500.50", monedaCodigo = "ARS", categoriaId = _comida, fecha = Hoy,
        });
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        var actualizado = await respuesta.Content.ReadFromJsonAsync<MovimientoResponse>();
        Assert.Equal("2500.50", actualizado!.Monto);
    }

    [Fact]
    public async Task Cambiar_la_moneda_mueve_el_monto_de_una_a_otra()
    {
        // AC-47: deja de sumar en los totales de la anterior y suma en los de la nueva.
        var id = await CrearMovimientoAsync(moneda: "ARS");

        var respuesta = await Editar(id, new
        {
            monto = "1000", monedaCodigo = "USD", categoriaId = _comida, fecha = Hoy,
        });

        var actualizado = await respuesta.Content.ReadFromJsonAsync<MovimientoResponse>();
        Assert.Equal("USD", actualizado!.Moneda.Codigo);
    }

    [Fact]
    public async Task Editar_y_borrar_la_nota()
    {
        var id = await CrearMovimientoAsync(nota: "original");

        var conNota = await Editar(id, new
        {
            monto = "1000", monedaCodigo = "ARS", categoriaId = _comida, fecha = Hoy, nota = "corregida",
        });
        Assert.Equal("corregida", (await conNota.Content.ReadFromJsonAsync<MovimientoResponse>())!.Nota);

        var sinNota = await Editar(id, new
        {
            monto = "1000", monedaCodigo = "ARS", categoriaId = _comida, fecha = Hoy, nota = (string?)null,
        });
        Assert.Null((await sinNota.Content.ReadFromJsonAsync<MovimientoResponse>())!.Nota);  // AC-53
    }

    [Fact]
    public async Task No_admite_cambiar_el_tipo_del_movimiento()
    {
        // FR-044: el tipo no está entre los campos editables. Intentar asignarle una
        // categoría de ingreso a un gasto se rechaza.
        var id = await CrearMovimientoAsync();

        var respuesta = await Editar(id, new
        {
            monto = "1000", monedaCodigo = "ARS", categoriaId = _sueldo, fecha = Hoy,
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Rechaza_una_fecha_futura_al_editar()
    {
        var id = await CrearMovimientoAsync();

        var respuesta = await Editar(id, new
        {
            monto = "1000", monedaCodigo = "ARS", categoriaId = _comida, fecha = Hoy.AddDays(2),
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- T127: categoría dada de baja (FR-049) ----------

    [Fact]
    public async Task Con_la_categoria_dada_de_baja_se_puede_cambiar_solo_el_monto()
    {
        // El caso que descubrió el análisis de consistencia: sin FR-049, un movimiento cuya
        // categoría se dio de baja quedaba inmodificable, en contra de FR-020.
        var propia = await CrearCategoriaPropiaAsync("Mascotas");
        var id = await CrearMovimientoAsync(categoriaId: propia);
        await DarDeBajaAsync(propia);

        var respuesta = await Editar(id, new
        {
            monto = "777", monedaCodigo = "ARS", categoriaId = propia, fecha = Hoy,
        });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var actualizado = await respuesta.Content.ReadFromJsonAsync<MovimientoResponse>();
        Assert.Equal("777.00", actualizado!.Monto);
        Assert.Equal("Mascotas", actualizado.Categoria.Nombre);  // conserva su categoría
        Assert.False(actualizado.Categoria.Activa);
    }

    [Fact]
    public async Task No_se_puede_asignar_otra_categoria_dada_de_baja()
    {
        var propia = await CrearCategoriaPropiaAsync("Mascotas");
        var otra = await CrearCategoriaPropiaAsync("Regalos");
        var id = await CrearMovimientoAsync(categoriaId: propia);
        await DarDeBajaAsync(otra);

        var respuesta = await Editar(id, new
        {
            monto = "1000", monedaCodigo = "ARS", categoriaId = otra, fecha = Hoy,
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- T076: eliminación (AC-21) ----------

    [Fact]
    public async Task Eliminar_un_movimiento_propio_lo_saca_del_listado()
    {
        var id = await CrearMovimientoAsync();

        var respuesta = await _cliente.DeleteAsync($"/api/movimientos/{id}");
        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _cliente.GetAsync($"/api/movimientos/{id}")).StatusCode);

        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        Assert.Equal(0, await db.Movimientos.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task Eliminar_un_id_inexistente_devuelve_404()
    {
        Assert.Equal(HttpStatusCode.NotFound,
            (await _cliente.DeleteAsync("/api/movimientos/999999")).StatusCode);
    }

    private async Task<long> CrearCategoriaPropiaAsync(string nombre)
    {
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        var categoria = new Categoria
        {
            UsuarioId = _usuarioId, Nombre = nombre, Tipo = TipoMovimiento.Gasto, Activa = true,
        };
        db.Categorias.Add(categoria);
        await db.SaveChangesAsync();
        return categoria.Id;
    }

    private async Task DarDeBajaAsync(long categoriaId)
    {
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        await db.Categorias.IgnoreQueryFilters().Where(c => c.Id == categoriaId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Activa, false));
    }
}
