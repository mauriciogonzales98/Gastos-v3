using Microsoft.AspNetCore.Http.HttpResults;

namespace GestionGastos.Api.Comun;

/// <summary>
/// Respuestas de error uniformes en application/problem+json (RFC 9457). Todo rechazo
/// indica su motivo (FR-022).
/// </summary>
public static class Problemas
{
    /// <summary>
    /// Recurso inexistente **o** de otro usuario: la respuesta es exactamente la misma en
    /// ambos casos, para no revelar si el recurso existe (FR-004, AC-07, Principio I).
    ///
    /// Es deliberado que no haya una variante "prohibido" para recurso ajeno: tenerla
    /// reabriría por la vía del código el canal que este método cierra.
    /// </summary>
    public static NotFound<ProblemDetailsSimple> NoEncontrado() =>
        TypedResults.NotFound(new ProblemDetailsSimple(
            "No encontrado", 404, "El recurso no existe."));

    /// <summary>
    /// Prohibido por lo que el recurso **es**, no por de quién es. Se usa solo para las
    /// categorías del sistema (AC-11): un recurso ajeno nunca llega acá, porque el filtro
    /// global lo vuelve invisible y termina en NoEncontrado().
    /// </summary>
    public static JsonHttpResult<ProblemDetailsSimple> Prohibido(string detalle) =>
        TypedResults.Json(
            new ProblemDetailsSimple("Operación no permitida", 403, detalle),
            statusCode: 403,
            contentType: "application/problem+json");

    public static BadRequest<ProblemDetailsSimple> Validacion(string detalle) =>
        TypedResults.BadRequest(new ProblemDetailsSimple(
            "Datos inválidos", 400, detalle));

    public static Conflict<ProblemDetailsSimple> Conflicto(string detalle) =>
        TypedResults.Conflict(new ProblemDetailsSimple(
            "Conflicto", 409, detalle));

    /// <summary>
    /// Rechazo de autenticación con motivo único (FR-043, FR-047). Cubre por igual email
    /// no registrado, contraseña incorrecta y cuenta bloqueada: distinguirlos permitiría
    /// enumerar qué emails tienen cuenta.
    /// </summary>
    public static JsonHttpResult<ProblemDetailsSimple> NoAutorizado() =>
        TypedResults.Json(
            new ProblemDetailsSimple("Credenciales inválidas", 401, CredencialesInvalidas),
            statusCode: 401,
            contentType: "application/problem+json");

    public const string CredencialesInvalidas = "El email o la contraseña no son correctos.";
}

/// <summary>Cuerpo de error mínimo compatible con RFC 9457.</summary>
public record ProblemDetailsSimple(string Title, int Status, string Detail)
{
    public string Type => "about:blank";
}
