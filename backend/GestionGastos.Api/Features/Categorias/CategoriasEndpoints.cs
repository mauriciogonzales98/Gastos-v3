using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Features.Categorias;

public record CategoriaResponse(long Id, string Nombre, string Tipo, bool EsDelSistema, bool Activa);

public static class CategoriasEndpoints
{
    public static IEndpointRouteBuilder MapCategoriasEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/categorias", Listar);
        return app;
    }

    /// <summary>
    /// Predefinidas del sistema más las propias **activas** del usuario de la sesión
    /// (FR-006, FR-010, AC-10, AC-12).
    ///
    /// Nunca devuelve las de otro usuario: eso no lo decide este método sino el global query
    /// filter del DbContext, que es lo que hace del aislamiento el default (Principio I).
    ///
    /// Una categoría dada de baja no se ofrece al cargar ni al filtrar (AC-14). Al editar un
    /// movimiento, su categoría vigente se toma del propio movimiento (FR-049).
    /// </summary>
    private static async Task<IResult> Listar(
        GestionGastosDbContext db, string? tipo, CancellationToken ct)
    {
        var consulta = db.Categorias.Where(c => c.Activa);

        if (!string.IsNullOrWhiteSpace(tipo))
        {
            if (!TryParsearTipo(tipo, out var tipoMovimiento))
            {
                return Comun.Problemas.Validacion("El tipo debe ser 'gasto' o 'ingreso'.");
            }
            consulta = consulta.Where(c => c.Tipo == tipoMovimiento);
        }

        var categorias = await consulta
            .OrderBy(c => c.Nombre)
            .Select(c => new CategoriaResponse(
                c.Id, c.Nombre, c.Tipo == TipoMovimiento.Gasto ? "gasto" : "ingreso",
                c.UsuarioId == null, c.Activa))
            .ToListAsync(ct);

        return TypedResults.Ok(categorias);
    }

    internal static bool TryParsearTipo(string valor, out TipoMovimiento tipo)
    {
        switch (valor.ToLowerInvariant())
        {
            case "gasto": tipo = TipoMovimiento.Gasto; return true;
            case "ingreso": tipo = TipoMovimiento.Ingreso; return true;
            default: tipo = default; return false;
        }
    }
}
