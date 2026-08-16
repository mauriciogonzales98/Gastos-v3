using System.Globalization;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Features.Dashboard;

public record TotalPorCategoria(long CategoriaId, string CategoriaNombre, string MonedaCodigo, string Total);
public record BalancePorMoneda(string MonedaCodigo, string TotalIngresos, string TotalGastos, string Balance);

public record DashboardResponse(
    DateOnly Desde, DateOnly Hasta,
    IReadOnlyList<TotalPorCategoria> GastosPorCategoria,
    IReadOnlyList<BalancePorMoneda> BalancePorMoneda);

public record ResumenResponse(
    DateOnly Desde, DateOnly Hasta, IReadOnlyList<BalancePorMoneda> TotalesPorMoneda);

/// <summary>
/// Agregaciones del dashboard (FR-028, FR-029, FR-033, FR-042; D-08).
///
/// Todo se agrupa en la base con GROUP BY, nunca en el cliente: lo exige el Principio V y
/// es lo que hace alcanzables SC-001 y SC-002 con 10 000 movimientos.
///
/// La moneda es **parte de la clave de agrupación**, no un adorno del resultado. Por eso no
/// existe una suma que mezcle monedas: no es que se evite, es que no se puede expresar
/// (FR-033, SC-007).
/// </summary>
public static class ConsultaDeTotales
{
    /// <summary>Gastos por categoría y moneda (FR-028, AC-27, AC-41).</summary>
    public static async Task<List<TotalPorCategoria>> GastosPorCategoriaAsync(
        GestionGastosDbContext db, DateOnly desde, DateOnly hasta, string? monedaCodigo,
        IReadOnlyDictionary<string, byte> decimalesPorMoneda, CancellationToken ct)
    {
        var consulta = db.Movimientos
            .Where(m => m.Tipo == TipoMovimiento.Gasto && m.Fecha >= desde && m.Fecha <= hasta);

        if (!string.IsNullOrWhiteSpace(monedaCodigo))
        {
            consulta = consulta.Where(m => m.MonedaCodigo == monedaCodigo);
        }

        var agrupado = await consulta
            .GroupBy(m => new { m.CategoriaId, m.MonedaCodigo })
            .Select(g => new
            {
                g.Key.CategoriaId,
                g.Key.MonedaCodigo,
                Total = g.Sum(m => m.Monto),
                // El nombre se resuelve aunque la categoría esté dada de baja: la fila sigue
                // existiendo y sus montos siguen sumando (AC-14).
                Nombre = g.Select(m => m.Categoria!.Nombre).First(),
            })
            .ToListAsync(ct);

        return agrupado
            .OrderByDescending(x => x.Total)  // FR-059: por total descendente
            .ThenBy(x => x.Nombre)
            .Select(x => new TotalPorCategoria(
                x.CategoriaId, x.Nombre, x.MonedaCodigo,
                Formatear(x.Total, decimalesPorMoneda, x.MonedaCodigo)))
            .ToList();
    }

    /// <summary>Balance por moneda: ingresos menos gastos de esa misma moneda (FR-029, AC-28, AC-42).</summary>
    public static async Task<List<BalancePorMoneda>> BalancePorMonedaAsync(
        GestionGastosDbContext db, DateOnly desde, DateOnly hasta, string? monedaCodigo,
        IReadOnlyDictionary<string, byte> decimalesPorMoneda, CancellationToken ct)
    {
        var consulta = db.Movimientos.Where(m => m.Fecha >= desde && m.Fecha <= hasta);

        if (!string.IsNullOrWhiteSpace(monedaCodigo))
        {
            consulta = consulta.Where(m => m.MonedaCodigo == monedaCodigo);
        }

        var agrupado = await consulta
            .GroupBy(m => new { m.MonedaCodigo, m.Tipo })
            .Select(g => new { g.Key.MonedaCodigo, g.Key.Tipo, Total = g.Sum(m => m.Monto) })
            .ToListAsync(ct);

        var conMovimientos = agrupado
            .GroupBy(x => x.MonedaCodigo)
            .Select(g =>
            {
                var ingresos = g.Where(x => x.Tipo == TipoMovimiento.Ingreso).Sum(x => x.Total);
                var gastos = g.Where(x => x.Tipo == TipoMovimiento.Gasto).Sum(x => x.Total);
                return Armar(g.Key, ingresos, gastos, decimalesPorMoneda);
            })
            .OrderBy(b => b.MonedaCodigo)   // FR-059: orden estable entre cargas
            .ToList();

        // FR-042: solo las monedas con al menos un movimiento. Si ninguna tiene, todas las
        // del catálogo en cero, para que la pantalla muestre ceros y no un vacío (AC-31).
        if (conMovimientos.Count > 0)
        {
            return conMovimientos;
        }

        var delCatalogo = string.IsNullOrWhiteSpace(monedaCodigo)
            ? decimalesPorMoneda.Keys
            : decimalesPorMoneda.Keys.Where(c => c == monedaCodigo);

        return delCatalogo
            .OrderBy(c => c)
            .Select(c => Armar(c, 0m, 0m, decimalesPorMoneda))
            .ToList();
    }

    public static async Task<Dictionary<string, byte>> DecimalesPorMonedaAsync(
        GestionGastosDbContext db, CancellationToken ct) =>
        await db.Monedas.ToDictionaryAsync(m => m.Codigo, m => m.Decimales, ct);

    private static BalancePorMoneda Armar(
        string codigo, decimal ingresos, decimal gastos, IReadOnlyDictionary<string, byte> decimales) =>
        new(codigo,
            Formatear(ingresos, decimales, codigo),
            Formatear(gastos, decimales, codigo),
            // Puede ser negativo cuando los gastos superan a los ingresos: se devuelve con
            // su signo, y la interfaz lo distingue por algo más que el color (FR-059).
            Formatear(ingresos - gastos, decimales, codigo));

    /// <summary>
    /// Con los decimales de su moneda. El agregado puede superar el límite de un movimiento
    /// individual —13 dígitos enteros— y no se trunca: `decimal` admite 28-29 dígitos
    /// significativos y ningún total se materializa en una columna DECIMAL(17,4) (FR-057).
    /// </summary>
    private static string Formatear(
        decimal valor, IReadOnlyDictionary<string, byte> decimales, string codigo) =>
        valor.ToString($"F{(decimales.TryGetValue(codigo, out var d) ? d : 2)}", CultureInfo.InvariantCulture);
}
