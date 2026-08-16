using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Tests.Rendimiento;

/// <summary>
/// Siembra volúmenes de movimientos para medir SC-001 y SC-002.
///
/// Los datos se reparten en dos monedas, varias categorías y un año de fechas: un volumen
/// concentrado en una sola fecha y una sola categoría mediría un caso que no existe y
/// escondería justo lo que los índices tienen que resolver.
/// </summary>
public static class SembradorDeDatos
{
    public static async Task<long> SembrarAsync(
        GestionGastosDbContext db, string email, int cantidad)
    {
        var usuario = new Usuario
        {
            Email = email,
            HashContrasena = "$argon2id$irrelevante-para-medir",
        };
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();

        var categorias = await db.Categorias.IgnoreQueryFilters()
            .Where(c => c.UsuarioId == null)
            .Select(c => new { c.Id, c.Tipo })
            .ToListAsync();

        var deGasto = categorias.Where(c => c.Tipo == TipoMovimiento.Gasto).Select(c => c.Id).ToArray();
        var deIngreso = categorias.Where(c => c.Tipo == TipoMovimiento.Ingreso).Select(c => c.Id).ToArray();
        var monedas = new[] { "ARS", "USD" };

        // Semilla fija: dos corridas de la medición ven exactamente los mismos datos.
        var azar = new Random(20260816);
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);

        var lote = new List<Movimiento>(cantidad);
        for (var i = 0; i < cantidad; i++)
        {
            // Un ingreso cada diez movimientos, que es la proporción realista.
            var esIngreso = i % 10 == 0;
            lote.Add(new Movimiento
            {
                UsuarioId = usuario.Id,
                Tipo = esIngreso ? TipoMovimiento.Ingreso : TipoMovimiento.Gasto,
                Monto = Math.Round((decimal)(azar.NextDouble() * 50_000) + 1m, 2),
                MonedaCodigo = monedas[azar.Next(monedas.Length)],
                CategoriaId = esIngreso
                    ? deIngreso[azar.Next(deIngreso.Length)]
                    : deGasto[azar.Next(deGasto.Length)],
                Fecha = hoy.AddDays(-azar.Next(365)),
                Nota = i % 3 == 0 ? $"movimiento {i}" : null,
            });
        }

        db.Movimientos.AddRange(lote);
        await db.SaveChangesAsync();

        return usuario.Id;
    }

    /// <summary>Percentil 95 sobre una muestra de tiempos, como piden SC-001 a SC-003.</summary>
    public static double Percentil95(IReadOnlyList<double> milisegundos)
    {
        var ordenados = milisegundos.OrderBy(m => m).ToArray();
        var indice = (int)Math.Ceiling(0.95 * ordenados.Length) - 1;
        return ordenados[Math.Clamp(indice, 0, ordenados.Length - 1)];
    }
}
