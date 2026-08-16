using System.Globalization;
using GestionGastos.Api.Comun;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Features.Categorias;
using GestionGastos.Api.Seguridad;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Features.Movimientos;

/// <summary>
/// No admite `usuarioId`: el propietario sale de la sesión, nunca del cuerpo del request
/// (FR-004, AC-08). `fecha` y `monedaCodigo` son opcionales para que el camino de carga
/// rápida sean dos campos: monto y categoría (Principio II, SC-004).
/// </summary>
public record MovimientoCrearRequest(
    string Tipo,
    string Monto,
    long CategoriaId,
    string? MonedaCodigo = null,
    DateOnly? Fecha = null,
    string? Nota = null);

public record MonedaDto(string Codigo, string NombreParaMostrar, byte Decimales, bool EsPredeterminada);
public record CategoriaDto(long Id, string Nombre, string Tipo, bool EsDelSistema, bool Activa);

/// <summary>El tipo no figura: no es modificable una vez registrado (FR-020, FR-044).</summary>
public record MovimientoActualizarRequest(
    string Monto, string MonedaCodigo, long CategoriaId, DateOnly Fecha, string? Nota = null);

public record MovimientoResponse(
    long Id, string Tipo, string Monto, MonedaDto Moneda, CategoriaDto Categoria,
    DateOnly Fecha, string? Nota);

public static class MovimientosEndpoints
{
    public const int LargoMaximoDeNota = 120;

    public static IEndpointRouteBuilder MapMovimientosEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/movimientos");

        grupo.MapGet("/", Listar);
        grupo.MapGet("/{id:long}", Obtener);
        grupo.MapPost("/", Crear);
        grupo.MapPut("/{id:long}", Actualizar);
        grupo.MapDelete("/{id:long}", Eliminar);

        return app;
    }

    /// <summary>FR-023 a FR-027, FR-038, FR-041. AC-22 a AC-26, AC-45.</summary>
    private static async Task<IResult> Listar(
        HttpContext contexto,
        GestionGastosDbContext db,
        DateOnly? desde,
        DateOnly? hasta,
        long? categoriaId,
        string? monedaCodigo,
        int? pagina,
        CancellationToken ct)
    {
        if (!ConsultaDeMovimientos.TryResolverRango(
                desde, hasta, ZonaHorariaDelCliente.MesActual(contexto),
                out var desdeEfectivo, out var hastaEfectivo))
        {
            return Problemas.Validacion(
                "La fecha inicial no puede ser posterior a la final.");
        }

        if (!string.IsNullOrWhiteSpace(monedaCodigo)
            && !await db.Monedas.AnyAsync(m => m.Codigo == monedaCodigo, ct))
        {
            return Problemas.Validacion("La moneda indicada no está en el catálogo.");
        }

        var resultado = await ConsultaDeMovimientos.EjecutarAsync(
            db, desdeEfectivo, hastaEfectivo, categoriaId, monedaCodigo, Math.Max(pagina ?? 1, 1), ct);

        return TypedResults.Ok(resultado);
    }

    /// <summary>
    /// Un id ajeno no aparece por efecto del filtro global, así que termina en el mismo 404
    /// que un id inexistente (FR-004, AC-07).
    /// </summary>
    private static async Task<IResult> Obtener(long id, GestionGastosDbContext db, CancellationToken ct)
    {
        var movimiento = await db.Movimientos
            .Include(m => m.Moneda).Include(m => m.Categoria)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        return movimiento is null
            ? Problemas.NoEncontrado()
            : TypedResults.Ok(AResponse(movimiento, movimiento.Moneda!, movimiento.Categoria!));
    }

    /// <summary>FR-020, FR-044, FR-049. AC-19, AC-20, AC-47, AC-53.</summary>
    private static async Task<IResult> Actualizar(
        long id,
        MovimientoActualizarRequest peticion,
        HttpContext contexto,
        GestionGastosDbContext db,
        CancellationToken ct)
    {
        var movimiento = await db.Movimientos.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (movimiento is null)
        {
            return Problemas.NoEncontrado();
        }

        if (!decimal.TryParse(peticion.Monto, NumberStyles.Number, CultureInfo.InvariantCulture, out var monto))
        {
            return Problemas.Validacion("El monto no es un número válido.");
        }

        var moneda = await db.Monedas.FirstOrDefaultAsync(m => m.Codigo == peticion.MonedaCodigo, ct);
        if (moneda is null)
        {
            return Problemas.Validacion("La moneda indicada no está en el catálogo.");
        }

        if (!ValidacionDeMonto.EsValido(monto, moneda, out var motivo))
        {
            return Problemas.Validacion(motivo);
        }

        var categoria = await db.Categorias.FirstOrDefaultAsync(c => c.Id == peticion.CategoriaId, ct);
        if (categoria is null)
        {
            return Problemas.Validacion("La categoría no existe o no está disponible.");
        }

        // FR-049: conservar la categoría actual se admite aunque esté dada de baja; solo
        // **cambiarla** exige que la nueva esté activa. Sin esto, un movimiento cuya
        // categoría se dio de baja quedaría inmodificable, en contra de FR-020.
        var cambiaLaCategoria = categoria.Id != movimiento.CategoriaId;
        if (cambiaLaCategoria && !categoria.Activa)
        {
            return Problemas.Validacion("La categoría no existe o no está disponible.");
        }

        if (categoria.Tipo != movimiento.Tipo)
        {
            return Problemas.Validacion("La categoría no corresponde al tipo del movimiento.");
        }

        var hoy = ZonaHorariaDelCliente.Hoy(contexto);
        if (peticion.Fecha > hoy)
        {
            return Problemas.Validacion("La fecha no puede ser posterior al día de hoy.");
        }

        if (!TryNormalizarNota(peticion.Nota, out var nota))
        {
            return Problemas.Validacion(
                $"La nota no puede superar los {LargoMaximoDeNota} caracteres.");
        }

        movimiento.Monto = monto;
        movimiento.MonedaCodigo = moneda.Codigo;
        movimiento.CategoriaId = categoria.Id;
        movimiento.Fecha = peticion.Fecha;
        movimiento.Nota = nota;
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(AResponse(movimiento, moneda, categoria));
    }

    /// <summary>FR-021, AC-21. La confirmación previa es responsabilidad del cliente (FR-046).</summary>
    private static async Task<IResult> Eliminar(long id, GestionGastosDbContext db, CancellationToken ct)
    {
        // El filtro global hace que un id ajeno no coincida con ninguna fila: borra 0 y
        // responde el mismo 404 que un id inexistente.
        var borradas = await db.Movimientos.Where(m => m.Id == id).ExecuteDeleteAsync(ct);
        return borradas == 0 ? Problemas.NoEncontrado() : TypedResults.NoContent();
    }

    /// <summary>FR-013 a FR-019, FR-044, FR-045. AC-15 a AC-18, AC-38 a AC-40, AC-50 a AC-52.</summary>
    private static async Task<IResult> Crear(
        MovimientoCrearRequest peticion,
        HttpContext contexto,
        GestionGastosDbContext db,
        IContextoDeUsuario usuario,
        CancellationToken ct)
    {
        if (!CategoriasEndpoints.TryParsearTipo(peticion.Tipo ?? string.Empty, out var tipo))
        {
            return Problemas.Validacion("El tipo debe ser 'gasto' o 'ingreso'.");
        }

        // El monto viaja como string decimal para no pasar por punto flotante (Principio V).
        if (!decimal.TryParse(peticion.Monto, NumberStyles.Number, CultureInfo.InvariantCulture, out var monto))
        {
            return Problemas.Validacion("El monto no es un número válido.");
        }

        // Sin monedaCodigo se usa la predeterminada del catálogo (FR-014, AC-38).
        var moneda = peticion.MonedaCodigo is { Length: > 0 } codigo
            ? await db.Monedas.FirstOrDefaultAsync(m => m.Codigo == codigo, ct)
            : await db.Monedas.FirstOrDefaultAsync(m => m.EsPredeterminada, ct);

        if (moneda is null)
        {
            return Problemas.Validacion("La moneda indicada no está en el catálogo.");  // AC-39
        }

        if (!ValidacionDeMonto.EsValido(monto, moneda, out var motivo))
        {
            return Problemas.Validacion(motivo);  // AC-18
        }

        // El filtro global ya excluye las categorías de otros usuarios: si no aparece acá,
        // o no existe o es ajena, y en ambos casos el motivo es el mismo (FR-004).
        var categoria = await db.Categorias.FirstOrDefaultAsync(c => c.Id == peticion.CategoriaId, ct);
        if (categoria is null || !categoria.Activa)
        {
            return Problemas.Validacion("La categoría no existe o no está disponible.");  // AC-40
        }

        if (categoria.Tipo != tipo)
        {
            return Problemas.Validacion(
                "La categoría no corresponde al tipo del movimiento.");  // FR-044, AC-10
        }

        // Sin fecha se usa hoy en la zona local del usuario, no la del servidor (FR-016, FR-039).
        var hoy = ZonaHorariaDelCliente.Hoy(contexto);
        var fecha = peticion.Fecha ?? hoy;
        if (fecha > hoy)
        {
            return Problemas.Validacion("La fecha no puede ser posterior al día de hoy.");  // FR-045
        }

        if (!TryNormalizarNota(peticion.Nota, out var nota))
        {
            return Problemas.Validacion(
                $"La nota no puede superar los {LargoMaximoDeNota} caracteres.");  // AC-52
        }

        var movimiento = new Movimiento
        {
            // El propietario sale de la sesión: un usuarioId en el cuerpo se ignora (AC-08).
            UsuarioId = usuario.UsuarioIdRequerido,
            Tipo = tipo,
            Monto = monto,
            MonedaCodigo = moneda.Codigo,
            CategoriaId = categoria.Id,
            Fecha = fecha,
            Nota = nota,
        };

        db.Movimientos.Add(movimiento);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created(
            $"/api/movimientos/{movimiento.Id}", AResponse(movimiento, moneda, categoria));
    }

    /// <summary>Una nota vacía o de solo espacios se guarda como null (AC-51).</summary>
    internal static bool TryNormalizarNota(string? entrada, out string? nota)
    {
        var recortada = entrada?.Trim();
        nota = string.IsNullOrEmpty(recortada) ? null : recortada;
        return nota is null || nota.Length <= LargoMaximoDeNota;
    }

    internal static MovimientoResponse AResponse(Movimiento m, Moneda moneda, Categoria categoria) =>
        new(m.Id,
            m.Tipo == TipoMovimiento.Gasto ? "gasto" : "ingreso",
            // Con los decimales de su moneda y punto decimal, como fija el contrato.
            m.Monto.ToString($"F{moneda.Decimales}", CultureInfo.InvariantCulture),
            new MonedaDto(moneda.Codigo, moneda.NombreParaMostrar, moneda.Decimales, moneda.EsPredeterminada),
            new CategoriaDto(categoria.Id, categoria.Nombre,
                categoria.Tipo == TipoMovimiento.Gasto ? "gasto" : "ingreso",
                categoria.UsuarioId == null, categoria.Activa),
            m.Fecha,
            m.Nota);
}
