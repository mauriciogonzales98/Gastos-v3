using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Features.Movimientos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>
/// Listado, filtros y paginación. Cubre T071 a T073.
/// FR-023 a FR-027, FR-038, FR-041; AC-22 a AC-26, AC-44, AC-45.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class ListadoDeMovimientosTests(ApiFactory fabrica) : IAsyncLifetime
{
    private HttpClient _cliente = null!;
    private long _usuarioId;
    private long _comida;
    private long _transporte;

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
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task SembrarAsync(params (DateOnly Fecha, decimal Monto, long Categoria, string Moneda)[] datos)
    {
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        db.Movimientos.AddRange(datos.Select(d => new Movimiento
        {
            UsuarioId = _usuarioId, Tipo = TipoMovimiento.Gasto, Monto = d.Monto,
            MonedaCodigo = d.Moneda, CategoriaId = d.Categoria, Fecha = d.Fecha,
        }));
        await db.SaveChangesAsync();
    }

    private Task<PaginaDeMovimientos?> Listar(string consulta = "") =>
        _cliente.GetFromJsonAsync<PaginaDeMovimientos>($"/api/movimientos{consulta}");

    private static DateOnly HoyUtc => DateOnly.FromDateTime(DateTime.UtcNow);
    private static DateOnly PrimeroDelMes => new(HoyUtc.Year, HoyUtc.Month, 1);

    // ---------- T071: rango por defecto (AC-25) ----------

    [Fact]
    public async Task Sin_filtros_devuelve_solo_el_mes_actual()
    {
        var mesPasado = PrimeroDelMes.AddDays(-5);
        await SembrarAsync(
            (PrimeroDelMes, 100m, _comida, "ARS"),
            (HoyUtc, 200m, _comida, "ARS"),
            (mesPasado, 300m, _comida, "ARS"));

        var pagina = await Listar();

        Assert.Equal(2, pagina!.Total);
        Assert.DoesNotContain(pagina.Items, m => m.Monto.StartsWith("300"));
    }

    // ---------- T072: filtros (AC-23, AC-24, AC-26, AC-45) ----------

    [Fact]
    public async Task El_rango_de_fechas_incluye_ambos_extremos()
    {
        var a = PrimeroDelMes;
        var b = PrimeroDelMes.AddDays(2);
        await SembrarAsync(
            (a, 100m, _comida, "ARS"),
            (b, 200m, _comida, "ARS"),
            (PrimeroDelMes.AddDays(5), 300m, _comida, "ARS"));

        var pagina = await Listar($"?desde={a:yyyy-MM-dd}&hasta={b:yyyy-MM-dd}");

        Assert.Equal(2, pagina!.Total);  // AC-26: los extremos entran
    }

    [Fact]
    public async Task Un_rango_de_un_solo_dia_incluye_los_de_ese_dia()
    {
        await SembrarAsync(
            (PrimeroDelMes, 100m, _comida, "ARS"),
            (PrimeroDelMes.AddDays(1), 200m, _comida, "ARS"));

        var pagina = await Listar($"?desde={PrimeroDelMes:yyyy-MM-dd}&hasta={PrimeroDelMes:yyyy-MM-dd}");

        Assert.Equal(1, pagina!.Total);
    }

    [Fact]
    public async Task Filtra_por_categoria_y_sin_filtro_devuelve_todas()
    {
        await SembrarAsync(
            (PrimeroDelMes, 100m, _comida, "ARS"),
            (PrimeroDelMes, 200m, _transporte, "ARS"));

        Assert.Equal(1, (await Listar($"?categoriaId={_comida}"))!.Total);   // AC-23
        Assert.Equal(2, (await Listar())!.Total);                            // AC-24
    }

    [Fact]
    public async Task Filtra_por_moneda_y_sin_filtro_devuelve_todas()
    {
        // AC-44 y AC-45: dos movimientos del mismo monto, uno en cada moneda.
        await SembrarAsync(
            (PrimeroDelMes, 100m, _comida, "ARS"),
            (PrimeroDelMes, 100m, _comida, "USD"));

        var soloPesos = await Listar("?monedaCodigo=ARS");
        Assert.Equal(1, soloPesos!.Total);
        Assert.Equal("ARS", soloPesos.Items[0].Moneda.Codigo);
        Assert.Equal("Peso argentino", soloPesos.Items[0].Moneda.NombreParaMostrar);

        Assert.Equal(2, (await Listar())!.Total);
    }

    [Fact]
    public async Task Un_rango_invertido_se_rechaza_con_motivo()
    {
        // No una lista vacía muda: el usuario tiene que saber qué pasó.
        var respuesta = await _cliente.GetAsync(
            $"/api/movimientos?desde={PrimeroDelMes.AddDays(5):yyyy-MM-dd}&hasta={PrimeroDelMes:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Una_moneda_inexistente_se_rechaza_con_motivo()
    {
        var respuesta = await _cliente.GetAsync("/api/movimientos?monedaCodigo=XYZ");
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- T073: paginación estable (FR-038, FR-041) ----------

    [Fact]
    public async Task Con_120_movimientos_recorre_3_paginas_sin_repetidos_ni_faltantes()
    {
        // Todos en la MISMA fecha a propósito: es el caso donde un orden sin desempate
        // estable repite u omite filas al cambiar de página (FR-041).
        var mismaFecha = PrimeroDelMes;
        await SembrarAsync(Enumerable.Range(1, 120)
            .Select(i => (mismaFecha, (decimal)i, _comida, "ARS")).ToArray());

        var vistos = new List<long>();
        for (var pagina = 1; pagina <= 3; pagina++)
        {
            var p = await Listar($"?desde={mismaFecha:yyyy-MM-dd}&hasta={mismaFecha:yyyy-MM-dd}&pagina={pagina}");
            Assert.Equal(120, p!.Total);          // el total es del filtro, no de la página
            Assert.Equal(50, p.TamanoPagina);
            vistos.AddRange(p.Items.Select(m => m.Id));
        }

        Assert.Equal(120, vistos.Count);
        Assert.Equal(120, vistos.Distinct().Count());  // sin repetidos ni faltantes
    }

    [Fact]
    public async Task La_primera_pagina_trae_los_mas_recientes_por_fecha()
    {
        await SembrarAsync(
            (PrimeroDelMes, 100m, _comida, "ARS"),
            (PrimeroDelMes.AddDays(3), 200m, _comida, "ARS"),
            (PrimeroDelMes.AddDays(1), 300m, _comida, "ARS"));

        var pagina = await Listar();

        var fechas = pagina!.Items.Select(m => m.Fecha).ToList();
        Assert.Equal(fechas.OrderByDescending(f => f).ToList(), fechas);
    }

    [Fact]
    public async Task Cada_fila_indica_su_moneda_y_su_nota()
    {
        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            db.Movimientos.Add(new Movimiento
            {
                UsuarioId = _usuarioId, Tipo = TipoMovimiento.Gasto, Monto = 250m,
                MonedaCodigo = "USD", CategoriaId = _comida, Fecha = PrimeroDelMes, Nota = "almuerzo",
            });
            await db.SaveChangesAsync();
        }

        var pagina = await Listar();
        var fila = Assert.Single(pagina!.Items);

        Assert.Equal("Dólar estadounidense", fila.Moneda.NombreParaMostrar);  // AC-44
        Assert.Equal("almuerzo", fila.Nota);                                  // AC-50
        Assert.Equal("Comida", fila.Categoria.Nombre);
    }
}
