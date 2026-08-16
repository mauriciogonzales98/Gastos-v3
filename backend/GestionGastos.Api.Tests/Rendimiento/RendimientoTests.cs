using System.Diagnostics;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Features.Dashboard;
using GestionGastos.Api.Features.Movimientos;
using GestionGastos.Api.Tests.Integracion;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace GestionGastos.Api.Tests.Rendimiento;

/// <summary>
/// SC-001, SC-002 y SC-003. Cubre T117 y T118.
///
/// Mide contra MySQL real: es la única medición que significa algo, porque lo que puede
/// romper el presupuesto es el plan de consulta, no el código de C#.
///
/// Lo que se mide es el tiempo del servidor —desde que entra la petición hasta que sale la
/// respuesta—, no el de la pintura en el navegador. Los presupuestos del PRD son de punta a
/// punta, así que este número es una cota inferior: si acá ya se pasa, el total también.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class RendimientoTests(ApiFactory fabrica, ITestOutputHelper salida) : IAsyncLifetime
{
    private const int Ejecuciones = 100;

    public Task InitializeAsync() => fabrica.LimpiarDatosDeUsuarioAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<HttpClient> CuentaConMovimientosAsync(int cantidad)
    {
        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            await SembradorDeDatos.SembrarAsync(db, "carga@ejemplo.com", cantidad);
        }

        // Se autentica con una contraseña real: el usuario sembrado tiene un hash de
        // relleno, así que se registra uno aparte y se le mueven los movimientos.
        var cliente = fabrica.CreateClient(new() { HandleCookies = true });
        var credenciales = new CredencialesDto("medicion@ejemplo.com", "abcdefgh");
        await cliente.PostAsJsonAsync("/api/auth/registro", credenciales);
        await cliente.PostAsJsonAsync("/api/auth/login", credenciales);

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            var deMedicion = await db.Usuarios.Where(u => u.Email == "medicion@ejemplo.com")
                .Select(u => u.Id).SingleAsync();
            await db.Movimientos.IgnoreQueryFilters()
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.UsuarioId, deMedicion));
        }

        return cliente;
    }

    private async Task<double> MedirP95Async(HttpClient cliente, string ruta)
    {
        // Una llamada previa fuera de la muestra: la primera paga la compilación del modelo
        // de EF y el primer plan de la consulta, que no es lo que se quiere medir.
        (await cliente.GetAsync(ruta)).EnsureSuccessStatusCode();

        var tiempos = new List<double>(Ejecuciones);
        for (var i = 0; i < Ejecuciones; i++)
        {
            var reloj = Stopwatch.StartNew();
            var respuesta = await cliente.GetAsync(ruta);
            reloj.Stop();
            respuesta.EnsureSuccessStatusCode();
            tiempos.Add(reloj.Elapsed.TotalMilliseconds);
        }

        return SembradorDeDatos.Percentil95(tiempos);
    }

    [Fact]
    public async Task Dashboard_con_1000_movimientos_bajo_2_segundos()
    {
        var cliente = await CuentaConMovimientosAsync(1_000);

        // Rango amplio a propósito: el filtro por defecto es el mes actual y dejaría fuera
        // la mayor parte de los datos, midiendo un caso más fácil que el real.
        var p95 = await MedirP95Async(cliente, "/api/dashboard?desde=2000-01-01&hasta=2100-01-01");

        salida.WriteLine($"SC-001 · dashboard con 1000 movimientos · p95 = {p95:F1} ms");
        Assert.True(p95 < 2_000, $"SC-001 exige menos de 2000 ms; se midió {p95:F1} ms.");
    }

    [Fact]
    public async Task Dashboard_con_10000_movimientos_bajo_4_segundos()
    {
        var cliente = await CuentaConMovimientosAsync(10_000);

        var p95 = await MedirP95Async(cliente, "/api/dashboard?desde=2000-01-01&hasta=2100-01-01");

        salida.WriteLine($"SC-002 · dashboard con 10 000 movimientos · p95 = {p95:F1} ms");
        Assert.True(p95 < 4_000, $"SC-002 exige menos de 4000 ms; se midió {p95:F1} ms.");
    }

    [Fact]
    public async Task Listado_con_10000_movimientos_sigue_siendo_rapido()
    {
        // No es un SC del PRD, pero el listado es la pantalla más visitada y comparte los
        // índices con el dashboard: si el orden y la paginación se degradan, se ve acá.
        var cliente = await CuentaConMovimientosAsync(10_000);

        var p95 = await MedirP95Async(cliente, "/api/movimientos?desde=2000-01-01&hasta=2100-01-01&pagina=100");

        salida.WriteLine($"listado con 10 000 movimientos, última página · p95 = {p95:F1} ms");
        Assert.True(p95 < 4_000, $"El listado tardó {p95:F1} ms.");
    }

    [Fact]
    public async Task Guardar_un_movimiento_bajo_1_segundo()
    {
        var cliente = await CuentaConMovimientosAsync(1_000);

        long categoria;
        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            categoria = await db.Categorias.IgnoreQueryFilters()
                .Where(c => c.UsuarioId == null && c.Nombre == "Comida")
                .Select(c => c.Id).SingleAsync();
        }

        var cuerpo = new { tipo = "gasto", monto = "1234.56", categoriaId = categoria, monedaCodigo = "ARS" };
        (await cliente.PostAsJsonAsync("/api/movimientos", cuerpo)).EnsureSuccessStatusCode();

        var tiempos = new List<double>(Ejecuciones);
        for (var i = 0; i < Ejecuciones; i++)
        {
            var reloj = Stopwatch.StartNew();
            var respuesta = await cliente.PostAsJsonAsync("/api/movimientos", cuerpo);
            reloj.Stop();
            respuesta.EnsureSuccessStatusCode();
            tiempos.Add(reloj.Elapsed.TotalMilliseconds);
        }

        var p95 = SembradorDeDatos.Percentil95(tiempos);
        salida.WriteLine($"SC-003 · guardado de un movimiento · p95 = {p95:F1} ms");
        Assert.True(p95 < 1_000, $"SC-003 exige menos de 1000 ms; se midió {p95:F1} ms.");
    }

    /// <summary>
    /// FR-057 (T131): el agregado supera el límite de un movimiento individual y no se
    /// trunca. 10 000 movimientos de 13 dígitos enteros suman del orden de 10^17.
    /// </summary>
    [Fact]
    public async Task Los_totales_no_desbordan_en_el_extremo_superior()
    {
        var cliente = fabrica.CreateClient(new() { HandleCookies = true });
        var credenciales = new CredencialesDto("extremo@ejemplo.com", "abcdefgh");
        await cliente.PostAsJsonAsync("/api/auth/registro", credenciales);
        await cliente.PostAsJsonAsync("/api/auth/login", credenciales);

        const int cantidad = 10_000;
        const decimal montoMaximo = 9_999_999_999_999.99m;

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            var usuarioId = await db.Usuarios.Where(u => u.Email == "extremo@ejemplo.com")
                .Select(u => u.Id).SingleAsync();
            var categoria = await db.Categorias.IgnoreQueryFilters()
                .Where(c => c.UsuarioId == null && c.Nombre == "Comida").Select(c => c.Id).SingleAsync();

            var fecha = DateOnly.FromDateTime(DateTime.UtcNow);
            db.Movimientos.AddRange(Enumerable.Range(0, cantidad).Select(_ => new Dominio.Movimiento
            {
                UsuarioId = usuarioId,
                Tipo = Dominio.TipoMovimiento.Gasto,
                Monto = montoMaximo,
                MonedaCodigo = "ARS",
                CategoriaId = categoria,
                Fecha = fecha,
            }));
            await db.SaveChangesAsync();
        }

        var dashboard = await cliente.GetFromJsonAsync<DashboardResponse>(
            "/api/dashboard?desde=2000-01-01&hasta=2100-01-01");

        var esperado = montoMaximo * cantidad;   // 99.999.999.999.999.900,00
        var total = Assert.Single(dashboard!.GastosPorCategoria).Total;

        salida.WriteLine($"FR-057 · suma de {cantidad} × {montoMaximo} = {total}");
        Assert.Equal(esperado.ToString("F2", System.Globalization.CultureInfo.InvariantCulture), total);
    }
}
