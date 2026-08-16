using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Features.Monedas;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>FR-011, FR-012, AC-48, AC-49, SC-008.</summary>
[Collection(nameof(ColeccionDeApi))]
public class MonedasTests(ApiFactory fabrica) : IAsyncLifetime
{
    public Task InitializeAsync() => fabrica.LimpiarDatosDeUsuarioAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<HttpClient> ClienteAutenticadoAsync()
    {
        var cliente = fabrica.CreateClient(new() { HandleCookies = true });
        var credenciales = new CredencialesDto("ana@ejemplo.com", "abcdefgh");
        await cliente.PostAsJsonAsync("/api/auth/registro", credenciales);
        await cliente.PostAsJsonAsync("/api/auth/login", credenciales);
        return cliente;
    }

    [Fact]
    public async Task Sin_sesion_el_catalogo_no_se_expone()
    {
        var respuesta = await fabrica.CreateClient().GetAsync("/api/monedas");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Devuelve_el_catalogo_con_exactamente_una_predeterminada()
    {
        var cliente = await ClienteAutenticadoAsync();
        var monedas = await cliente.GetFromJsonAsync<List<MonedaResponse>>("/api/monedas");

        Assert.NotNull(monedas);
        Assert.Equal(2, monedas.Count);
        Assert.Single(monedas, m => m.EsPredeterminada);      // AC-48
        Assert.Equal("ARS", monedas.Single(m => m.EsPredeterminada).Codigo);
    }

    [Fact]
    public async Task Cada_moneda_trae_nombre_para_mostrar_y_sus_decimales()
    {
        var cliente = await ClienteAutenticadoAsync();
        var monedas = await cliente.GetFromJsonAsync<List<MonedaResponse>>("/api/monedas");

        var peso = monedas!.Single(m => m.Codigo == "ARS");
        Assert.Equal("Peso argentino", peso.NombreParaMostrar);   // FR-011, FR-026
        Assert.Equal(2, peso.Decimales);
    }

    [Fact]
    public async Task La_predeterminada_viene_primera()
    {
        // El formulario propone la primera como valor por defecto (FR-014, AC-38).
        var cliente = await ClienteAutenticadoAsync();
        var monedas = await cliente.GetFromJsonAsync<List<MonedaResponse>>("/api/monedas");

        Assert.True(monedas![0].EsPredeterminada);
    }

    [Fact]
    public async Task Una_moneda_agregada_como_dato_aparece_sin_tocar_codigo()
    {
        // AC-49 y SC-008: el criterio de éxito verificado de punta a punta.
        var cliente = await ClienteAutenticadoAsync();

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            db.Monedas.Add(new Moneda
            {
                Codigo = "JPY", NombreParaMostrar = "Yen japonés", Decimales = 0, EsPredeterminada = false,
            });
            await db.SaveChangesAsync();
        }

        try
        {
            var monedas = await cliente.GetFromJsonAsync<List<MonedaResponse>>("/api/monedas");
            var yen = Assert.Single(monedas!, m => m.Codigo == "JPY");
            Assert.Equal(0, yen.Decimales);
            Assert.Single(monedas!, m => m.EsPredeterminada);  // sigue habiendo una sola
        }
        finally
        {
            using var alcance = fabrica.Services.CreateScope();
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            await db.Monedas.Where(m => m.Codigo == "JPY").ExecuteDeleteAsync();
        }
    }
}
