namespace GestionGastos.Api.Dominio;

/// <summary>
/// Sesión activa, respaldo del ITicketStore (D-01). Existe para que cerrar sesión invalide
/// del lado del servidor (FR-005) y para la expiración deslizante de 24 h (FR-036).
/// </summary>
public class Sesion
{
    /// <summary>Identificador opaco generado por el servidor; es lo único que viaja en la cookie.</summary>
    public required string Id { get; set; }

    public long UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    /// <summary>Ticket de autenticación serializado.</summary>
    public required byte[] Ticket { get; set; }

    /// <summary>UTC. Se renueva a ahora + 24 h en cada operación autenticada (FR-036).</summary>
    public DateTime ExpiraEn { get; set; }

    public DateTime UltimoAccesoEn { get; set; }
}
