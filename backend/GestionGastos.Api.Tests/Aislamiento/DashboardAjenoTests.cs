using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Features.Dashboard;
using GestionGastos.Api.Tests.Integracion;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Aislamiento;

/// <summary>
/// Principio I (NO NEGOCIABLE), FR-004, AC-06, SC-005.
///
/// Los totales agregados son la vía menos obvia de filtrar datos ajenos: no muestran un
/// movimiento de otra cuenta, pero un total que los incluya revela cuánto gastó. Por eso el
/// filtro global tiene que alcanzar también a las agregaciones.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class DashboardAjenoTests(ApiFactory fabrica) : IAsyncLifetime
{
    private HttpClient _clienteDeA = null!;
    private HttpClient _clienteDeB = null!;

    public async Task InitializeAsync()
    {
        await fabrica.LimpiarDatosDeUsuarioAsync();
        _clienteDeA = await CuentaAsync("a@ejemplo.com");
        _clienteDeB = await CuentaAsync("b@ejemplo.com");

        long comida;
        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            comida = await db.Categorias
                .Where(c => c.UsuarioId == null && c.Nombre == "Comida").Select(c => c.Id).SingleAsync();
        }

        // Solo B carga movimientos. A no tiene ninguno.
        await _clienteDeB.PostAsJsonAsync("/api/movimientos", new
        {
            tipo = "gasto", monto = "5000", categoriaId = comida, monedaCodigo = "ARS",
        });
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
    public async Task Los_totales_de_A_no_incluyen_los_gastos_de_B()
    {
        var d = await _clienteDeA.GetFromJsonAsync<DashboardResponse>("/api/dashboard");

        Assert.Empty(d!.GastosPorCategoria);
        // Sin movimientos propios, todas las monedas del catálogo en cero: ningún total
        // arrastra el gasto de B.
        Assert.All(d.BalancePorMoneda, b => Assert.Equal("0.00", b.TotalGastos));
    }

    [Fact]
    public async Task El_resumen_de_A_no_incluye_los_gastos_de_B()
    {
        var r = await _clienteDeA.GetFromJsonAsync<ResumenResponse>("/api/resumen");

        Assert.All(r!.TotalesPorMoneda, t =>
        {
            Assert.Equal("0.00", t.TotalGastos);
            Assert.Equal("0.00", t.TotalIngresos);
        });
    }

    [Fact]
    public async Task B_si_ve_su_propio_gasto_en_los_totales()
    {
        // Contraprueba: sin ella, una implementación que devolviera siempre cero pasaría los
        // dos tests anteriores sin aislar nada.
        var d = await _clienteDeB.GetFromJsonAsync<DashboardResponse>("/api/dashboard");

        Assert.Equal("5000.00", Assert.Single(d!.GastosPorCategoria).Total);
        Assert.Equal("5000.00", Assert.Single(d.BalancePorMoneda).TotalGastos);

        var r = await _clienteDeB.GetFromJsonAsync<ResumenResponse>("/api/resumen");
        Assert.Equal("5000.00", Assert.Single(r!.TotalesPorMoneda).TotalGastos);
    }
}
