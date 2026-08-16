using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Features.Categorias;
using GestionGastos.Api.Tests.Integracion;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Aislamiento;

/// <summary>
/// Principio I (NO NEGOCIABLE), FR-004, SC-005; escenario 8 de US1.
///
/// Distingue dos rechazos que se parecen pero significan cosas distintas: una categoría del
/// sistema devuelve 403 —existe, es visible, y aun así no se toca (AC-11)— mientras que una
/// categoría de otro usuario devuelve 404, porque para esta sesión no existe. Confundirlos
/// filtraría la existencia del recurso ajeno.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class CategoriaAjenaTests(ApiFactory fabrica) : IAsyncLifetime
{
    private const long IdInexistente = 999_999;

    private HttpClient _clienteDeA = null!;
    private HttpClient _clienteDeB = null!;
    private long _categoriaDeB;

    public async Task InitializeAsync()
    {
        await fabrica.LimpiarDatosDeUsuarioAsync();
        _clienteDeA = await CuentaAsync("a@ejemplo.com");
        _clienteDeB = await CuentaAsync("b@ejemplo.com");

        var creada = await _clienteDeB.PostAsJsonAsync(
            "/api/categorias", new { nombre = "Privada de B", tipo = "gasto" });
        creada.EnsureSuccessStatusCode();
        _categoriaDeB = (await creada.Content.ReadFromJsonAsync<CategoriaResponse>())!.Id;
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
    public async Task A_no_puede_renombrar_la_categoria_de_B_y_queda_intacta()
    {
        var ajena = await _clienteDeA.PutAsJsonAsync(
            $"/api/categorias/{_categoriaDeB}", new { nombre = "Secuestrada" });
        var inexistente = await _clienteDeA.PutAsJsonAsync(
            $"/api/categorias/{IdInexistente}", new { nombre = "Secuestrada" });

        Assert.Equal(HttpStatusCode.NotFound, ajena.StatusCode);
        // Indistinguible de un id inexistente: si difiriera, revelaría que la categoría
        // existe y pertenece a alguien.
        Assert.Equal(
            await inexistente.Content.ReadAsStringAsync(),
            await ajena.Content.ReadAsStringAsync());

        await AssertCategoriaDeBIntactaAsync();
    }

    [Fact]
    public async Task A_no_puede_dar_de_baja_la_categoria_de_B_y_queda_intacta()
    {
        var respuesta = await _clienteDeA.DeleteAsync($"/api/categorias/{_categoriaDeB}");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        await AssertCategoriaDeBIntactaAsync();
    }

    [Fact]
    public async Task A_no_ve_la_categoria_de_B_en_su_listado()
    {
        var deA = await _clienteDeA.GetFromJsonAsync<List<CategoriaResponse>>("/api/categorias");

        Assert.DoesNotContain(deA!, c => c.Nombre == "Privada de B");
    }

    [Fact]
    public async Task B_si_puede_operar_su_propia_categoria()
    {
        // Contraprueba: sin ella, devolver 404 a todo el mundo pasaría los tres tests
        // anteriores sin aislar nada.
        var renombrada = await _clienteDeB.PutAsJsonAsync(
            $"/api/categorias/{_categoriaDeB}", new { nombre = "Renombrada por B" });
        Assert.Equal(HttpStatusCode.OK, renombrada.StatusCode);

        var baja = await _clienteDeB.DeleteAsync($"/api/categorias/{_categoriaDeB}");
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
    }

    [Fact]
    public async Task Una_categoria_del_sistema_da_403_y_no_404()
    {
        // La distinción importa: 403 dice "existe y no se toca" (AC-11); 404 diría "no
        // existe", que es lo que corresponde a un recurso ajeno y no a uno compartido.
        long delSistema;
        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            delSistema = await db.Categorias
                .Where(c => c.UsuarioId == null).Select(c => c.Id).FirstAsync();
        }

        var respuesta = await _clienteDeA.DeleteAsync($"/api/categorias/{delSistema}");
        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    private async Task AssertCategoriaDeBIntactaAsync()
    {
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        var deB = await db.Categorias.IgnoreQueryFilters().SingleAsync(c => c.Id == _categoriaDeB);

        Assert.Equal("Privada de B", deB.Nombre);
        Assert.True(deB.Activa);
    }
}
