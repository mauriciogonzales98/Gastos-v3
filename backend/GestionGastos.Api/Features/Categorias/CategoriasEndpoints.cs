using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Features.Categorias;

public record CategoriaResponse(long Id, string Nombre, string Tipo, bool EsDelSistema, bool Activa);

public record CategoriaRequest(string Nombre, string Tipo);
public record CategoriaRenombrarRequest(string Nombre);

public static class CategoriasEndpoints
{
    public static IEndpointRouteBuilder MapCategoriasEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/categorias");

        grupo.MapGet("/", Listar);
        grupo.MapPost("/", Crear);
        grupo.MapPut("/{id:long}", Renombrar);
        grupo.MapDelete("/{id:long}", DarDeBaja);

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

    /// <summary>FR-007, AC-12. La categoría queda asociada al usuario de la sesión.</summary>
    private static async Task<IResult> Crear(
        CategoriaRequest peticion,
        GestionGastosDbContext db,
        Seguridad.IContextoDeUsuario usuario,
        CancellationToken ct)
    {
        if (!TryParsearTipo(peticion.Tipo ?? string.Empty, out var tipo))
        {
            return Comun.Problemas.Validacion("El tipo debe ser 'gasto' o 'ingreso'.");
        }

        if (!TryNormalizarNombre(peticion.Nombre, out var nombre))
        {
            return Comun.Problemas.Validacion(
                $"El nombre no puede estar vacío ni superar los {LargoMaximoDeNombre} caracteres.");
        }

        var usuarioId = usuario.UsuarioIdRequerido;

        // Único por usuario y tipo: dos usuarios distintos sí pueden repetir un nombre.
        if (await db.Categorias.AnyAsync(
                c => c.UsuarioId == usuarioId && c.Tipo == tipo && c.Nombre == nombre, ct))
        {
            return Comun.Problemas.Conflicto("Ya tenés una categoría con ese nombre y tipo.");
        }

        var categoria = new Categoria
        {
            UsuarioId = usuarioId, Nombre = nombre, Tipo = tipo, Activa = true,
        };
        db.Categorias.Add(categoria);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/categorias/{categoria.Id}", AResponse(categoria));
    }

    /// <summary>
    /// FR-008, AC-13. El cambio se refleja en los movimientos ya registrados porque la
    /// referencian por identificador, no por copia del nombre.
    /// </summary>
    private static async Task<IResult> Renombrar(
        long id,
        CategoriaRenombrarRequest peticion,
        GestionGastosDbContext db,
        Seguridad.IContextoDeUsuario usuario,
        CancellationToken ct)
    {
        var categoria = await db.Categorias.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (categoria is null)
        {
            return Comun.Problemas.NoEncontrado();   // inexistente o de otro usuario
        }

        if (categoria.UsuarioId is null)
        {
            return Comun.Problemas.Prohibido(
                "Las categorías predefinidas no se modifican.");   // AC-11
        }

        if (!TryNormalizarNombre(peticion.Nombre, out var nombre))
        {
            return Comun.Problemas.Validacion(
                $"El nombre no puede estar vacío ni superar los {LargoMaximoDeNombre} caracteres.");
        }

        var usuarioId = usuario.UsuarioIdRequerido;
        if (await db.Categorias.AnyAsync(
                c => c.UsuarioId == usuarioId && c.Tipo == categoria.Tipo
                     && c.Nombre == nombre && c.Id != id, ct))
        {
            return Comun.Problemas.Conflicto("Ya tenés otra categoría con ese nombre y tipo.");
        }

        categoria.Nombre = nombre;
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(AResponse(categoria));
    }

    /// <summary>
    /// FR-009, AC-14. Baja lógica, nunca física: la fila persiste, así que los movimientos
    /// que la referencian siguen mostrando su nombre y sumando en el dashboard.
    /// </summary>
    private static async Task<IResult> DarDeBaja(
        long id, GestionGastosDbContext db, CancellationToken ct)
    {
        var categoria = await db.Categorias.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (categoria is null)
        {
            return Comun.Problemas.NoEncontrado();
        }

        if (categoria.UsuarioId is null)
        {
            return Comun.Problemas.Prohibido(
                "Las categorías predefinidas no se eliminan.");   // AC-11
        }

        categoria.Activa = false;
        await db.SaveChangesAsync(ct);

        return TypedResults.NoContent();
    }

    public const int LargoMaximoDeNombre = 60;

    private static bool TryNormalizarNombre(string? entrada, out string nombre)
    {
        nombre = (entrada ?? string.Empty).Trim();
        return nombre.Length > 0 && nombre.Length <= LargoMaximoDeNombre;
    }

    private static CategoriaResponse AResponse(Categoria c) =>
        new(c.Id, c.Nombre, c.Tipo == TipoMovimiento.Gasto ? "gasto" : "ingreso",
            c.UsuarioId == null, c.Activa);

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
