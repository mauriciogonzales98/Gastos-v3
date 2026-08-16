using GestionGastos.Api.Datos;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Features.Monedas;

public record MonedaResponse(string Codigo, string NombreParaMostrar, byte Decimales, bool EsPredeterminada);

/// <summary>
/// Catálogo de monedas (FR-011, FR-012).
///
/// Es de solo lectura a propósito: el alta, la edición y la baja de monedas están fuera de
/// alcance. Sumar una fila a la tabla alcanza para que la moneda aparezca acá y en el
/// formulario, sin recompilar (SC-008, AC-49).
/// </summary>
public static class MonedasEndpoints
{
    public static IEndpointRouteBuilder MapMonedasEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/monedas", async (GestionGastosDbContext db, CancellationToken ct) =>
            await db.Monedas
                .OrderByDescending(m => m.EsPredeterminada)  // la predeterminada primero
                .ThenBy(m => m.NombreParaMostrar)
                .Select(m => new MonedaResponse(m.Codigo, m.NombreParaMostrar, m.Decimales, m.EsPredeterminada))
                .ToListAsync(ct));

        return app;
    }
}
