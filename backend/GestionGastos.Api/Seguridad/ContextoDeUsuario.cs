using System.Security.Claims;

namespace GestionGastos.Api.Seguridad;

/// <summary>
/// Resuelve el usuario de la sesión activa. Es la única fuente admitida del propietario de
/// un recurso: nunca se toma de un dato enviado por el cliente (FR-004, AC-08, Principio I).
/// </summary>
public interface IContextoDeUsuario
{
    /// <summary>Null cuando no hay sesión autenticada.</summary>
    long? UsuarioId { get; }

    /// <summary>Lanza si no hay sesión. Para uso en endpoints ya protegidos por autorización.</summary>
    long UsuarioIdRequerido { get; }
}

public sealed class ContextoDeUsuario(IHttpContextAccessor accessor) : IContextoDeUsuario
{
    /// <summary>Claim donde se guarda el identificador del usuario al iniciar sesión.</summary>
    public const string ClaimUsuarioId = ClaimTypes.NameIdentifier;

    public long? UsuarioId
    {
        get
        {
            var valor = accessor.HttpContext?.User?.FindFirstValue(ClaimUsuarioId);
            return long.TryParse(valor, out var id) ? id : null;
        }
    }

    public long UsuarioIdRequerido =>
        UsuarioId ?? throw new InvalidOperationException(
            "Se pidió el usuario de la sesión sin sesión autenticada. " +
            "Todo endpoint que toca datos de usuario debe exigir autenticación (FR-003).");
}
