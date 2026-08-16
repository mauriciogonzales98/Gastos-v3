using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Seguridad;

/// <summary>
/// Respaldo en base del ticket de autenticación (D-01).
///
/// Existe por FR-005: cerrar sesión debe invalidar la sesión **en el servidor**, de modo
/// que no pueda reutilizarse aunque el cliente conserve su cookie. Un ticket autocontenido
/// —cifrado dentro de la propia cookie— no permite eso, porque el servidor no lleva
/// registro de qué sesiones existen.
///
/// La cookie transporta únicamente el identificador opaco; todo el estado vive acá.
/// </summary>
public sealed class AlmacenDeSesiones(IServiceScopeFactory fabricaDeAlcances) : ITicketStore
{
    private static readonly TimeSpan Inactividad = TimeSpan.FromHours(24);

    /// <summary>
    /// Crea una sesión nueva. FR-066: varias sesiones simultáneas de la misma cuenta son
    /// válidas, así que acá nunca se borran las anteriores.
    /// </summary>
    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var id = Guid.NewGuid().ToString();
        var ahora = DateTime.UtcNow;

        using var alcance = fabricaDeAlcances.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();

        db.Sesiones.Add(new Sesion
        {
            Id = id,
            UsuarioId = LeerUsuarioId(ticket),
            Ticket = TicketSerializer.Default.Serialize(ticket),
            ExpiraEn = ahora + Inactividad,
            UltimoAccesoEn = ahora,
        });
        await db.SaveChangesAsync();

        return id;
    }

    /// <summary>
    /// Recupera la sesión y renueva su plazo. FR-036: la expiración es por **inactividad**,
    /// así que cualquier operación autenticada corre el vencimiento 24 h hacia adelante.
    /// </summary>
    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var ahora = DateTime.UtcNow;

        using var alcance = fabricaDeAlcances.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();

        var sesion = await db.Sesiones.FirstOrDefaultAsync(s => s.Id == key);
        if (sesion is null)
        {
            return null;
        }

        // Una sesión vencida se trata como inexistente y se purga en el acto.
        if (sesion.ExpiraEn <= ahora)
        {
            db.Sesiones.Remove(sesion);
            await db.SaveChangesAsync();
            return null;
        }

        sesion.ExpiraEn = ahora + Inactividad;
        sesion.UltimoAccesoEn = ahora;
        await db.SaveChangesAsync();

        return TicketSerializer.Default.Deserialize(sesion.Ticket);
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        var ahora = DateTime.UtcNow;

        using var alcance = fabricaDeAlcances.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();

        var sesion = await db.Sesiones.FirstOrDefaultAsync(s => s.Id == key);
        if (sesion is null)
        {
            return;
        }

        sesion.Ticket = TicketSerializer.Default.Serialize(ticket);
        sesion.ExpiraEn = ahora + Inactividad;
        sesion.UltimoAccesoEn = ahora;
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Elimina la fila: la cookie del cliente deja de resolver aunque se conserve (FR-005,
    /// AC-09). Solo afecta a esta sesión, no a las demás del mismo usuario (FR-066).
    /// </summary>
    public async Task RemoveAsync(string key)
    {
        using var alcance = fabricaDeAlcances.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();

        await db.Sesiones.Where(s => s.Id == key).ExecuteDeleteAsync();
    }

    /// <summary>Purga las sesiones ya vencidas, apoyada en el índice de <c>ExpiraEn</c>.</summary>
    public static Task<int> PurgarVencidasAsync(GestionGastosDbContext db, DateTime ahoraUtc) =>
        db.Sesiones.Where(s => s.ExpiraEn <= ahoraUtc).ExecuteDeleteAsync();

    private static long LeerUsuarioId(AuthenticationTicket ticket)
    {
        var valor = ticket.Principal.FindFirst(ContextoDeUsuario.ClaimUsuarioId)?.Value;
        return long.TryParse(valor, out var id)
            ? id
            : throw new InvalidOperationException(
                "El ticket de sesión no trae el identificador del usuario.");
    }
}
