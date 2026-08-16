using GestionGastos.Api.Comun;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Features.Movimientos;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Features.Dashboard;

public static class DashboardEndpoints
{
    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", Dashboard);
        app.MapGet("/api/resumen", Resumen);
        return app;
    }

    /// <summary>FR-028 a FR-031, FR-033, FR-034, FR-042. AC-27 a AC-29, AC-31, AC-41, AC-42, AC-46.</summary>
    private static async Task<IResult> Dashboard(
        HttpContext contexto,
        GestionGastosDbContext db,
        DateOnly? desde,
        DateOnly? hasta,
        string? monedaCodigo,
        CancellationToken ct)
    {
        if (!ConsultaDeMovimientos.TryResolverRango(
                desde, hasta, ZonaHorariaDelCliente.MesActual(contexto),
                out var desdeEfectivo, out var hastaEfectivo))
        {
            return Problemas.Validacion("La fecha inicial no puede ser posterior a la final.");
        }

        var decimales = await ConsultaDeTotales.DecimalesPorMonedaAsync(db, ct);

        if (!string.IsNullOrWhiteSpace(monedaCodigo) && !decimales.ContainsKey(monedaCodigo))
        {
            return Problemas.Validacion("La moneda indicada no está en el catálogo.");
        }

        // Los filtros del dashboard son independientes de los del listado, y los totales se
        // calculan sobre todo el conjunto filtrado, sin relación con la paginación (FR-033).
        var porCategoria = await ConsultaDeTotales.GastosPorCategoriaAsync(
            db, desdeEfectivo, hastaEfectivo, monedaCodigo, decimales, ct);
        var balance = await ConsultaDeTotales.BalancePorMonedaAsync(
            db, desdeEfectivo, hastaEfectivo, monedaCodigo, decimales, ct);

        return TypedResults.Ok(
            new DashboardResponse(desdeEfectivo, hastaEfectivo, porCategoria, balance));
    }

    /// <summary>
    /// FR-032, AC-30, AC-43: total ingresado y gastado del mes actual, discriminado por
    /// moneda. El mes se resuelve en la zona local del usuario, no en la del servidor
    /// (FR-039), y coincide con el dashboard filtrado por ese mismo mes.
    /// </summary>
    private static async Task<IResult> Resumen(
        HttpContext contexto, GestionGastosDbContext db, CancellationToken ct)
    {
        var (desde, hasta) = ZonaHorariaDelCliente.MesActual(contexto);
        var decimales = await ConsultaDeTotales.DecimalesPorMonedaAsync(db, ct);

        var totales = await ConsultaDeTotales.BalancePorMonedaAsync(
            db, desde, hasta, null, decimales, ct);

        return TypedResults.Ok(new ResumenResponse(desde, hasta, totales));
    }
}
