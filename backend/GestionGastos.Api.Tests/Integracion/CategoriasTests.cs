using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Features.Categorias;
using GestionGastos.Api.Features.Dashboard;
using GestionGastos.Api.Features.Movimientos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>
/// Categorías propias. Cubre T104 a T107 y T109.
/// FR-007 a FR-009; AC-11 a AC-14.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class CategoriasTests(ApiFactory fabrica) : IAsyncLifetime
{
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await fabrica.LimpiarDatosDeUsuarioAsync();
        _cliente = await CuentaAsync("ana@ejemplo.com");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<HttpClient> CuentaAsync(string email)
    {
        var cliente = fabrica.CreateClient(new() { HandleCookies = true });
        var credenciales = new CredencialesDto(email, "abcdefgh");
        await cliente.PostAsJsonAsync("/api/auth/registro", credenciales);
        await cliente.PostAsJsonAsync("/api/auth/login", credenciales);
        return cliente;
    }

    private async Task<CategoriaResponse> CrearAsync(
        HttpClient cliente, string nombre, string tipo = "gasto")
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/categorias", new { nombre, tipo });
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<CategoriaResponse>())!;
    }

    private static async Task<long> IdDeSistemaAsync(ApiFactory fabrica, string nombre)
    {
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        return await db.Categorias
            .Where(c => c.UsuarioId == null && c.Nombre == nombre).Select(c => c.Id).FirstAsync();
    }

    // ---------- T104: creación (AC-12) ----------

    [Fact]
    public async Task Una_categoria_propia_aparece_en_el_selector_de_su_tipo()
    {
        var creada = await CrearAsync(_cliente, "Mascotas");

        Assert.False(creada.EsDelSistema);
        Assert.True(creada.Activa);

        var gastos = await _cliente.GetFromJsonAsync<List<CategoriaResponse>>("/api/categorias?tipo=gasto");
        Assert.Contains(gastos!, c => c.Nombre == "Mascotas");

        var ingresos = await _cliente.GetFromJsonAsync<List<CategoriaResponse>>("/api/categorias?tipo=ingreso");
        Assert.DoesNotContain(ingresos!, c => c.Nombre == "Mascotas");
    }

    [Fact]
    public async Task La_categoria_propia_de_uno_no_la_ve_el_otro()
    {
        await CrearAsync(_cliente, "Mascotas");
        var otro = await CuentaAsync("beto@ejemplo.com");

        var deBeto = await otro.GetFromJsonAsync<List<CategoriaResponse>>("/api/categorias");
        Assert.DoesNotContain(deBeto!, c => c.Nombre == "Mascotas");
        Assert.Equal(10, deBeto!.Count);  // solo las predefinidas
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Rechaza_un_nombre_vacio(string nombre)
    {
        var respuesta = await _cliente.PostAsJsonAsync("/api/categorias", new { nombre, tipo = "gasto" });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Rechaza_un_tipo_invalido()
    {
        var respuesta = await _cliente.PostAsJsonAsync(
            "/api/categorias", new { nombre = "Algo", tipo = "inventado" });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- T109: nombre duplicado ----------

    [Fact]
    public async Task Rechaza_un_nombre_repetido_dentro_del_mismo_usuario_y_tipo()
    {
        await CrearAsync(_cliente, "Mascotas");

        var repetida = await _cliente.PostAsJsonAsync(
            "/api/categorias", new { nombre = "Mascotas", tipo = "gasto" });

        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
    }

    [Fact]
    public async Task El_mismo_nombre_en_otro_tipo_si_se_admite()
    {
        await CrearAsync(_cliente, "Extras", "gasto");
        var comoIngreso = await _cliente.PostAsJsonAsync(
            "/api/categorias", new { nombre = "Extras", tipo = "ingreso" });

        Assert.Equal(HttpStatusCode.Created, comoIngreso.StatusCode);
    }

    [Fact]
    public async Task Dos_usuarios_distintos_pueden_repetir_un_nombre()
    {
        await CrearAsync(_cliente, "Mascotas");
        var otro = await CuentaAsync("beto@ejemplo.com");

        var deBeto = await otro.PostAsJsonAsync("/api/categorias", new { nombre = "Mascotas", tipo = "gasto" });
        Assert.Equal(HttpStatusCode.Created, deBeto.StatusCode);
    }

    // ---------- T105: renombrar (AC-13) ----------

    [Fact]
    public async Task Renombrar_se_refleja_en_los_movimientos_ya_registrados()
    {
        var categoria = await CrearAsync(_cliente, "Mascotas");
        await _cliente.PostAsJsonAsync("/api/movimientos", new
        {
            tipo = "gasto", monto = "500", categoriaId = categoria.Id,
        });

        var renombrada = await _cliente.PutAsJsonAsync(
            $"/api/categorias/{categoria.Id}", new { nombre = "Veterinaria" });
        Assert.Equal(HttpStatusCode.OK, renombrada.StatusCode);

        // El listado y el dashboard la referencian por id, no por copia del nombre.
        var pagina = await _cliente.GetFromJsonAsync<PaginaDeMovimientos>("/api/movimientos");
        Assert.Equal("Veterinaria", Assert.Single(pagina!.Items).Categoria.Nombre);

        var dashboard = await _cliente.GetFromJsonAsync<DashboardResponse>("/api/dashboard");
        Assert.Equal("Veterinaria", Assert.Single(dashboard!.GastosPorCategoria).CategoriaNombre);
    }

    [Fact]
    public async Task Renombrar_a_un_nombre_ya_usado_se_rechaza()
    {
        await CrearAsync(_cliente, "Mascotas");
        var otra = await CrearAsync(_cliente, "Regalos");

        var respuesta = await _cliente.PutAsJsonAsync(
            $"/api/categorias/{otra.Id}", new { nombre = "Mascotas" });

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    // ---------- T106: baja lógica (AC-14) ----------

    [Fact]
    public async Task Dar_de_baja_deja_de_ofrecerla_pero_conserva_nombre_y_totales()
    {
        var categoria = await CrearAsync(_cliente, "Mascotas");
        await _cliente.PostAsJsonAsync("/api/movimientos", new
        {
            tipo = "gasto", monto = "640", categoriaId = categoria.Id,
        });

        var baja = await _cliente.DeleteAsync($"/api/categorias/{categoria.Id}");
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);

        // Deja de ofrecerse al cargar y al filtrar.
        var ofrecidas = await _cliente.GetFromJsonAsync<List<CategoriaResponse>>("/api/categorias");
        Assert.DoesNotContain(ofrecidas!, c => c.Nombre == "Mascotas");

        // Pero el movimiento conserva su nombre y sigue sumando en el dashboard.
        var pagina = await _cliente.GetFromJsonAsync<PaginaDeMovimientos>("/api/movimientos");
        Assert.Equal("Mascotas", Assert.Single(pagina!.Items).Categoria.Nombre);

        var dashboard = await _cliente.GetFromJsonAsync<DashboardResponse>("/api/dashboard");
        var total = Assert.Single(dashboard!.GastosPorCategoria);
        Assert.Equal("Mascotas", total.CategoriaNombre);
        Assert.Equal("640.00", total.Total);
    }

    [Fact]
    public async Task La_baja_es_logica_y_no_borra_la_fila()
    {
        var categoria = await CrearAsync(_cliente, "Mascotas");
        await _cliente.DeleteAsync($"/api/categorias/{categoria.Id}");

        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        var fila = await db.Categorias.IgnoreQueryFilters().SingleAsync(c => c.Id == categoria.Id);
        Assert.False(fila.Activa);
    }

    // ---------- T107: categorías del sistema (AC-11) ----------

    [Fact]
    public async Task No_se_puede_renombrar_una_categoria_predefinida()
    {
        var id = await IdDeSistemaAsync(fabrica, "Comida");

        var respuesta = await _cliente.PutAsJsonAsync($"/api/categorias/{id}", new { nombre = "Otra cosa" });

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        await AssertPredefinidaIntactaAsync(id, "Comida");
    }

    [Fact]
    public async Task No_se_puede_dar_de_baja_una_categoria_predefinida()
    {
        var id = await IdDeSistemaAsync(fabrica, "Comida");

        var respuesta = await _cliente.DeleteAsync($"/api/categorias/{id}");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        await AssertPredefinidaIntactaAsync(id, "Comida");
    }

    private async Task AssertPredefinidaIntactaAsync(long id, string nombre)
    {
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        var fila = await db.Categorias.IgnoreQueryFilters().SingleAsync(c => c.Id == id);

        Assert.Equal(nombre, fila.Nombre);
        Assert.True(fila.Activa);
        Assert.Null(fila.UsuarioId);
    }
}
