using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Features.Dashboard;
using GestionGastos.Api.Features.Movimientos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>
/// Dashboard y resumen. Cubre T088 a T093.
/// FR-028 a FR-034, FR-042, FR-057; AC-27 a AC-31, AC-41 a AC-43, AC-46, AC-47.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class DashboardTests(ApiFactory fabrica) : IAsyncLifetime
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
        _comida = await Id(db, "Comida");
        _transporte = await Id(db, "Transporte");
        _sueldo = await Id(db, "Sueldo");
    }

    private static Task<long> Id(GestionGastosDbContext db, string nombre) =>
        db.Categorias.Where(c => c.UsuarioId == null && c.Nombre == nombre).Select(c => c.Id).SingleAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.UtcNow);
    private static DateOnly PrimeroDelMes => new(Hoy.Year, Hoy.Month, 1);

    private async Task SembrarAsync(params (TipoMovimiento Tipo, decimal Monto, long Cat, string Mon, DateOnly Fecha)[] datos)
    {
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        db.Movimientos.AddRange(datos.Select(d => new Movimiento
        {
            UsuarioId = _usuarioId, Tipo = d.Tipo, Monto = d.Monto,
            MonedaCodigo = d.Mon, CategoriaId = d.Cat, Fecha = d.Fecha,
        }));
        await db.SaveChangesAsync();
    }

    private Task<DashboardResponse?> Dashboard(string consulta = "") =>
        _cliente.GetFromJsonAsync<DashboardResponse>($"/api/dashboard{consulta}");

    // ---------- T088: dos monedas (Principio V), AC-27, AC-41, SC-007 ----------

    [Fact]
    public async Task Los_gastos_de_una_categoria_se_totalizan_por_moneda_sin_mezclarse()
    {
        // La misma categoría, montos en dos monedas: cada una tiene su propio total y
        // ninguno incluye montos de la otra.
        await SembrarAsync(
            (TipoMovimiento.Gasto, 100m, _comida, "ARS", PrimeroDelMes),
            (TipoMovimiento.Gasto, 200m, _comida, "ARS", PrimeroDelMes),
            (TipoMovimiento.Gasto, 50m, _comida, "USD", PrimeroDelMes));

        var d = await Dashboard();

        var enPesos = Assert.Single(d!.GastosPorCategoria, g => g.MonedaCodigo == "ARS");
        var enDolares = Assert.Single(d.GastosPorCategoria, g => g.MonedaCodigo == "USD");

        Assert.Equal("300.00", enPesos.Total);   // 100 + 200, sin los 50 dólares
        Assert.Equal("50.00", enDolares.Total);
        Assert.Equal("Comida", enPesos.CategoriaNombre);
    }

    [Fact]
    public async Task El_total_de_cada_categoria_es_la_suma_exacta_de_sus_gastos()
    {
        await SembrarAsync(
            (TipoMovimiento.Gasto, 1234.56m, _comida, "ARS", PrimeroDelMes),
            (TipoMovimiento.Gasto, 765.44m, _comida, "ARS", PrimeroDelMes),
            (TipoMovimiento.Gasto, 500m, _transporte, "ARS", PrimeroDelMes));

        var d = await Dashboard();

        Assert.Equal("2000.00", Assert.Single(d!.GastosPorCategoria, g => g.CategoriaNombre == "Comida").Total);
        Assert.Equal("500.00", Assert.Single(d.GastosPorCategoria, g => g.CategoriaNombre == "Transporte").Total);
    }

    [Fact]
    public async Task Los_ingresos_no_entran_en_el_desglose_por_categoria()
    {
        // FR-028: el desglose por categoría es de gastos.
        await SembrarAsync(
            (TipoMovimiento.Gasto, 100m, _comida, "ARS", PrimeroDelMes),
            (TipoMovimiento.Ingreso, 5000m, _sueldo, "ARS", PrimeroDelMes));

        var d = await Dashboard();

        Assert.Single(d!.GastosPorCategoria);
        Assert.DoesNotContain(d.GastosPorCategoria, g => g.CategoriaNombre == "Sueldo");
    }

    // ---------- T089: balance por moneda, AC-28, AC-42 ----------

    [Fact]
    public async Task El_balance_de_cada_moneda_es_sus_ingresos_menos_sus_gastos()
    {
        await SembrarAsync(
            (TipoMovimiento.Ingreso, 5000m, _sueldo, "ARS", PrimeroDelMes),
            (TipoMovimiento.Gasto, 2000m, _comida, "ARS", PrimeroDelMes),
            (TipoMovimiento.Ingreso, 100m, _sueldo, "USD", PrimeroDelMes),
            (TipoMovimiento.Gasto, 30m, _comida, "USD", PrimeroDelMes));

        var d = await Dashboard();

        var pesos = Assert.Single(d!.BalancePorMoneda, b => b.MonedaCodigo == "ARS");
        var dolares = Assert.Single(d.BalancePorMoneda, b => b.MonedaCodigo == "USD");

        Assert.Equal("3000.00", pesos.Balance);   // 5000 − 2000, sin tocar los dólares
        Assert.Equal("70.00", dolares.Balance);   // 100 − 30
        Assert.Equal(2, d.BalancePorMoneda.Count);  // ningún total consolidado
    }

    [Fact]
    public async Task Un_balance_negativo_se_devuelve_con_su_signo()
    {
        await SembrarAsync(
            (TipoMovimiento.Ingreso, 100m, _sueldo, "ARS", PrimeroDelMes),
            (TipoMovimiento.Gasto, 350m, _comida, "ARS", PrimeroDelMes));

        var d = await Dashboard();

        Assert.Equal("-250.00", Assert.Single(d!.BalancePorMoneda).Balance);
    }

    // ---------- T090: filtros, AC-29, AC-46 ----------

    [Fact]
    public async Task El_rango_de_fechas_recorta_los_totales_incluyendo_los_extremos()
    {
        await SembrarAsync(
            (TipoMovimiento.Gasto, 100m, _comida, "ARS", PrimeroDelMes),
            (TipoMovimiento.Gasto, 200m, _comida, "ARS", PrimeroDelMes.AddDays(2)),
            (TipoMovimiento.Gasto, 400m, _comida, "ARS", PrimeroDelMes.AddDays(5)));

        var d = await Dashboard(
            $"?desde={PrimeroDelMes:yyyy-MM-dd}&hasta={PrimeroDelMes.AddDays(2):yyyy-MM-dd}");

        Assert.Equal("300.00", Assert.Single(d!.GastosPorCategoria).Total);  // AC-29
    }

    [Fact]
    public async Task El_filtro_de_moneda_deja_solo_esa_moneda()
    {
        await SembrarAsync(
            (TipoMovimiento.Gasto, 100m, _comida, "ARS", PrimeroDelMes),
            (TipoMovimiento.Gasto, 50m, _comida, "USD", PrimeroDelMes));

        var soloPesos = await Dashboard("?monedaCodigo=ARS");
        Assert.Equal("100.00", Assert.Single(soloPesos!.GastosPorCategoria).Total);
        Assert.Equal("ARS", Assert.Single(soloPesos.BalancePorMoneda).MonedaCodigo);  // AC-46

        var todas = await Dashboard();
        Assert.Equal(2, todas!.GastosPorCategoria.Count);
    }

    [Fact]
    public async Task Un_rango_invertido_se_rechaza_con_motivo()
    {
        var respuesta = await _cliente.GetAsync(
            $"/api/dashboard?desde={PrimeroDelMes.AddDays(5):yyyy-MM-dd}&hasta={PrimeroDelMes:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- T091: sin datos, AC-31, FR-034, FR-042 ----------

    [Fact]
    public async Task Sin_movimientos_devuelve_todas_las_monedas_del_catalogo_en_cero()
    {
        var d = await Dashboard();

        Assert.Empty(d!.GastosPorCategoria);
        Assert.Equal(2, d.BalancePorMoneda.Count);  // ARS y USD, no una lista vacía
        Assert.All(d.BalancePorMoneda, b =>
        {
            Assert.Equal("0.00", b.Balance);
            Assert.Equal("0.00", b.TotalIngresos);
            Assert.Equal("0.00", b.TotalGastos);
        });
    }

    [Fact]
    public async Task Con_movimientos_en_una_sola_moneda_devuelve_solo_esa()
    {
        // FR-042: solo las monedas con al menos un movimiento entre las que cumplen el filtro.
        await SembrarAsync((TipoMovimiento.Gasto, 100m, _comida, "ARS", PrimeroDelMes));

        var d = await Dashboard();

        Assert.Equal("ARS", Assert.Single(d!.BalancePorMoneda).MonedaCodigo);
    }

    // ---------- T092: resumen del mes, AC-30, AC-43 ----------

    [Fact]
    public async Task El_resumen_coincide_con_el_dashboard_filtrado_por_el_mes_actual()
    {
        await SembrarAsync(
            (TipoMovimiento.Ingreso, 5000m, _sueldo, "ARS", Hoy),
            (TipoMovimiento.Gasto, 1200m, _comida, "ARS", Hoy),
            (TipoMovimiento.Ingreso, 100m, _sueldo, "USD", Hoy));

        var resumen = await _cliente.GetFromJsonAsync<ResumenResponse>("/api/resumen");
        var dashboard = await Dashboard($"?desde={resumen!.Desde:yyyy-MM-dd}&hasta={resumen.Hasta:yyyy-MM-dd}");

        Assert.Equal(dashboard!.BalancePorMoneda.Count, resumen.TotalesPorMoneda.Count);
        foreach (var esperado in dashboard.BalancePorMoneda)
        {
            var real = Assert.Single(resumen.TotalesPorMoneda, t => t.MonedaCodigo == esperado.MonedaCodigo);
            Assert.Equal(esperado.TotalIngresos, real.TotalIngresos);
            Assert.Equal(esperado.TotalGastos, real.TotalGastos);
        }
    }

    [Fact]
    public async Task El_resumen_discrimina_ingresos_y_gastos_por_moneda()
    {
        await SembrarAsync(
            (TipoMovimiento.Ingreso, 5000m, _sueldo, "ARS", Hoy),
            (TipoMovimiento.Gasto, 1200m, _comida, "ARS", Hoy),
            (TipoMovimiento.Ingreso, 100m, _sueldo, "USD", Hoy));

        var r = await _cliente.GetFromJsonAsync<ResumenResponse>("/api/resumen");

        var pesos = Assert.Single(r!.TotalesPorMoneda, t => t.MonedaCodigo == "ARS");
        Assert.Equal("5000.00", pesos.TotalIngresos);
        Assert.Equal("1200.00", pesos.TotalGastos);

        var dolares = Assert.Single(r.TotalesPorMoneda, t => t.MonedaCodigo == "USD");
        Assert.Equal("100.00", dolares.TotalIngresos);
        Assert.Equal("0.00", dolares.TotalGastos);  // AC-43
    }

    // ---------- T093: los cambios se reflejan, AC-19, AC-20, AC-21, AC-47 ----------

    [Fact]
    public async Task Cambiar_la_moneda_de_un_movimiento_mueve_su_monto_entre_totales()
    {
        // AC-47: deja de sumar en la moneda anterior y suma en la nueva.
        var creado = await _cliente.PostAsJsonAsync("/api/movimientos", new
        {
            tipo = "gasto", monto = "1000", categoriaId = _comida, monedaCodigo = "ARS",
        });
        var id = (await creado.Content.ReadFromJsonAsync<MovimientoResponse>())!.Id;

        Assert.Equal("1000.00", Assert.Single((await Dashboard())!.GastosPorCategoria).Total);

        await _cliente.PutAsJsonAsync($"/api/movimientos/{id}", new
        {
            monto = "1000", monedaCodigo = "USD", categoriaId = _comida, fecha = Hoy,
        });

        var d = await Dashboard();
        var unico = Assert.Single(d!.GastosPorCategoria);
        Assert.Equal("USD", unico.MonedaCodigo);
        Assert.DoesNotContain(d.GastosPorCategoria, g => g.MonedaCodigo == "ARS");
    }

    [Fact]
    public async Task Cambiar_la_categoria_mueve_el_monto_entre_categorias()
    {
        var creado = await _cliente.PostAsJsonAsync("/api/movimientos", new
        {
            tipo = "gasto", monto = "800", categoriaId = _comida,
        });
        var id = (await creado.Content.ReadFromJsonAsync<MovimientoResponse>())!.Id;

        await _cliente.PutAsJsonAsync($"/api/movimientos/{id}", new
        {
            monto = "800", monedaCodigo = "ARS", categoriaId = _transporte, fecha = Hoy,
        });

        var d = await Dashboard();
        Assert.Equal("Transporte", Assert.Single(d!.GastosPorCategoria).CategoriaNombre);  // AC-20
    }

    [Fact]
    public async Task Eliminar_un_movimiento_lo_saca_de_los_totales()
    {
        var creado = await _cliente.PostAsJsonAsync("/api/movimientos", new
        {
            tipo = "gasto", monto = "800", categoriaId = _comida,
        });
        var id = (await creado.Content.ReadFromJsonAsync<MovimientoResponse>())!.Id;

        await _cliente.DeleteAsync($"/api/movimientos/{id}");

        Assert.Empty((await Dashboard())!.GastosPorCategoria);  // AC-21
    }

    [Fact]
    public async Task Una_categoria_dada_de_baja_sigue_sumando_con_su_nombre()
    {
        // AC-14: la baja es lógica, así que sus montos siguen contando en el dashboard.
        long propia;
        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            var categoria = new Categoria
            {
                UsuarioId = _usuarioId, Nombre = "Mascotas", Tipo = TipoMovimiento.Gasto, Activa = true,
            };
            db.Categorias.Add(categoria);
            await db.SaveChangesAsync();
            propia = categoria.Id;
        }

        await SembrarAsync((TipoMovimiento.Gasto, 640m, propia, "ARS", PrimeroDelMes));

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            await db.Categorias.IgnoreQueryFilters().Where(c => c.Id == propia)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Activa, false));
        }

        var total = Assert.Single((await Dashboard())!.GastosPorCategoria);
        Assert.Equal("Mascotas", total.CategoriaNombre);
        Assert.Equal("640.00", total.Total);
    }
}
