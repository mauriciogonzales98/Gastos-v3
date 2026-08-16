using GestionGastos.Api.Datos;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Features.Salud;

/// <summary>
/// Smoke checks exigidos por la constitución: <c>/health</c> no toca la base y
/// <c>/health/db</c> verifica MySQL. Sirven para distinguir "la API no levanta" de
/// "la API levanta pero no llega a la base".
/// </summary>
public static class SaludEndpoints
{
    public static IEndpointRouteBuilder MapSaludEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", () => Results.Ok(new { estado = "ok" }))
            .AllowAnonymous()
            .WithName("Salud");

        app.MapGet("/health/db", async (GestionGastosDbContext db, CancellationToken ct) =>
            {
                try
                {
                    return await db.Database.CanConnectAsync(ct)
                        ? Results.Ok(new { estado = "ok" })
                        : Results.Problem(
                            title: "Base de datos no disponible",
                            detail: "La API no pudo conectarse a MySQL.",
                            statusCode: StatusCodes.Status503ServiceUnavailable);
                }
                catch (Exception ex)
                {
                    return Results.Problem(
                        title: "Base de datos no disponible",
                        detail: ex.Message,
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }
            })
            .AllowAnonymous()
            .WithName("SaludBase");

        return app;
    }
}
