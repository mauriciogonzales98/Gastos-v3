using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Features.Movimientos;
using GestionGastos.Api.Tests.Integracion;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Aislamiento;

/// <summary>
/// Principio I (NO NEGOCIABLE), FR-004, AC-07, SC-005.
///
/// A intenta llegar al movimiento de B por identificador directo, en las tres operaciones.
/// Cada caso comprueba tres cosas: que la respuesta sea 404, que sea **idéntica** a la de un
/// id inexistente, y que el recurso de B haya quedado sin cambios. Un test que solo mirara
/// el 404 pasaría con una implementación que borrara el dato ajeno y después dijera "no
/// encontrado".
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class MovimientoAjenoTests(ApiFactory fabrica) : IAsyncLifetime
{
    private const long IdInexistente = 999_999;

    private HttpClient _clienteDeA = null!;
    private HttpClient _clienteDeB = null!;
    private long _movimientoDeB;
    private long _categoriaComida;

    public async Task InitializeAsync()
    {
        await fabrica.LimpiarDatosDeUsuarioAsync();

        _clienteDeA = await CuentaAsync("a@ejemplo.com");
        _clienteDeB = await CuentaAsync("b@ejemplo.com");

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            _categoriaComida = await db.Categorias
                .Where(c => c.UsuarioId == null && c.Nombre == "Comida").Select(c => c.Id).SingleAsync();
        }

        var creado = await _clienteDeB.PostAsJsonAsync("/api/movimientos", new
        {
            tipo = "gasto", monto = "1000", categoriaId = _categoriaComida, nota = "de B",
        });
        creado.EnsureSuccessStatusCode();
        _movimientoDeB = (await creado.Content.ReadFromJsonAsync<MovimientoResponse>())!.Id;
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

    [Fact]
    public async Task A_no_puede_consultar_el_movimiento_de_B()
    {
        var ajeno = await _clienteDeA.GetAsync($"/api/movimientos/{_movimientoDeB}");
        var inexistente = await _clienteDeA.GetAsync($"/api/movimientos/{IdInexistente}");

        Assert.Equal(HttpStatusCode.NotFound, ajeno.StatusCode);
        // Indistinguible de un recurso inexistente: si difirieran, la respuesta revelaría
        // que el movimiento existe (FR-004).
        Assert.Equal(inexistente.StatusCode, ajeno.StatusCode);
        Assert.Equal(
            await inexistente.Content.ReadAsStringAsync(),
            await ajeno.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_no_puede_modificar_el_movimiento_de_B_y_queda_intacto()
    {
        var respuesta = await _clienteDeA.PutAsJsonAsync($"/api/movimientos/{_movimientoDeB}", new
        {
            monto = "1", monedaCodigo = "USD", categoriaId = _categoriaComida,
            fecha = DateOnly.FromDateTime(DateTime.UtcNow),
        });

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        await AssertMovimientoDeBIntactoAsync();
    }

    [Fact]
    public async Task A_no_puede_eliminar_el_movimiento_de_B_y_queda_intacto()
    {
        var respuesta = await _clienteDeA.DeleteAsync($"/api/movimientos/{_movimientoDeB}");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        await AssertMovimientoDeBIntactoAsync();
    }

    [Fact]
    public async Task El_listado_de_A_no_incluye_movimientos_de_B()
    {
        var pagina = await _clienteDeA.GetFromJsonAsync<PaginaDeMovimientos>("/api/movimientos");

        Assert.Equal(0, pagina!.Total);
        Assert.Empty(pagina.Items);
    }

    [Fact]
    public async Task B_si_ve_y_puede_operar_su_propio_movimiento()
    {
        // Contraprueba imprescindible: sin ella, una implementación que devolviera 404 a
        // todo el mundo pasaría los cuatro tests anteriores sin aislar nada.
        var propio = await _clienteDeB.GetAsync($"/api/movimientos/{_movimientoDeB}");
        Assert.Equal(HttpStatusCode.OK, propio.StatusCode);

        var pagina = await _clienteDeB.GetFromJsonAsync<PaginaDeMovimientos>("/api/movimientos");
        Assert.Equal(1, pagina!.Total);

        var editado = await _clienteDeB.PutAsJsonAsync($"/api/movimientos/{_movimientoDeB}", new
        {
            monto = "2000", monedaCodigo = "ARS", categoriaId = _categoriaComida,
            fecha = DateOnly.FromDateTime(DateTime.UtcNow),
        });
        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);
    }

    private async Task AssertMovimientoDeBIntactoAsync()
    {
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        var deB = await db.Movimientos.IgnoreQueryFilters()
            .SingleAsync(m => m.Id == _movimientoDeB);

        Assert.Equal(1000m, deB.Monto);
        Assert.Equal("ARS", deB.MonedaCodigo);
        Assert.Equal("de B", deB.Nota);
    }
}
