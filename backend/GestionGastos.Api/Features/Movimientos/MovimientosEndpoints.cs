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

public record MovimientoResponse(
    long Id, string Tipo, string Monto, MonedaDto Moneda, CategoriaDto Categoria,
    DateOnly Fecha, string? Nota);

public static class MovimientosEndpoints
{
    public const int LargoMaximoDeNota = 120;

    public static IEndpointRouteBuilder MapMovimientosEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/movimientos", Crear);
        return app;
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
