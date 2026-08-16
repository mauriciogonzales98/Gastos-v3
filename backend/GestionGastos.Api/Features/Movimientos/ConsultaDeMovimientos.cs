using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Features.Movimientos;

public record PaginaDeMovimientos(
    IReadOnlyList<MovimientoResponse> Items, int Pagina, int TamanoPagina, int Total);

/// <summary>
/// Listado paginado del usuario de la sesión (FR-038, FR-041, D-07).
///
/// Los filtros se aplican **antes** de paginar, sobre el total de movimientos, no sobre la
/// página visible. El aislamiento no se filtra acá: lo garantiza el global query filter del
/// DbContext (Principio I).
/// </summary>
public static class ConsultaDeMovimientos
{
    public const int TamanoPagina = 50;

    public static async Task<PaginaDeMovimientos> EjecutarAsync(
        GestionGastosDbContext db,
        DateOnly desde,
        DateOnly hasta,
        long? categoriaId,
        string? monedaCodigo,
        int pagina,
        CancellationToken ct)
    {
        var consulta = db.Movimientos
            .Where(m => m.Fecha >= desde && m.Fecha <= hasta);  // inclusivo en ambos extremos

        if (categoriaId is { } categoria)
        {
            consulta = consulta.Where(m => m.CategoriaId == categoria);
        }

        if (!string.IsNullOrWhiteSpace(monedaCodigo))
        {
            consulta = consulta.Where(m => m.MonedaCodigo == monedaCodigo);
        }

        // El total es del conjunto filtrado completo, no de la página (FR-038).
        var total = await consulta.CountAsync(ct);

        var items = await consulta
            // Fecha descendente con el id como desempate único y estable: sin él, dos
            // movimientos de la misma fecha pueden repetirse u omitirse al cambiar de
            // página (FR-041).
            .OrderByDescending(m => m.Fecha)
            .ThenByDescending(m => m.Id)
            .Skip((pagina - 1) * TamanoPagina)
            .Take(TamanoPagina)
            .Include(m => m.Moneda)
            .Include(m => m.Categoria)
            .ToListAsync(ct);

        return new PaginaDeMovimientos(
            items.Select(m => MovimientosEndpoints.AResponse(m, m.Moneda!, m.Categoria!)).ToList(),
            pagina,
            TamanoPagina,
            total);
    }

    /// <summary>
    /// Resuelve el rango efectivo. Sin fechas, el mes actual del usuario (FR-025, AC-25).
    /// Un rango invertido se rechaza con motivo, en vez de devolver una lista vacía muda.
    /// </summary>
    public static bool TryResolverRango(
        DateOnly? desde, DateOnly? hasta, (DateOnly Desde, DateOnly Hasta) mesActual,
        out DateOnly desdeEfectivo, out DateOnly hastaEfectivo)
    {
        desdeEfectivo = desde ?? mesActual.Desde;
        hastaEfectivo = hasta ?? mesActual.Hasta;
        return desdeEfectivo <= hastaEfectivo;
    }
}
