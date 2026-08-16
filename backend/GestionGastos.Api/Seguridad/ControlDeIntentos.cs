using GestionGastos.Api.Dominio;

namespace GestionGastos.Api.Seguridad;

/// <summary>
/// FR-047 y AC-54: tras 5 intentos fallidos consecutivos sobre un mismo email, se rechaza
/// todo intento nuevo durante al menos 15 minutos, incluso con la contraseña correcta.
///
/// El estado vive en la fila del usuario y no en memoria (D-03): un contador en
/// <c>IMemoryCache</c> se perdería al reiniciar el proceso, y el bloqueo de 15 minutos no
/// sobreviviría a un reinicio, que es justo lo que AC-54 exige.
/// </summary>
public static class ControlDeIntentos
{
    public const int IntentosAntesDeBloquear = 5;
    public static readonly TimeSpan DuracionDelBloqueo = TimeSpan.FromMinutes(15);

    /// <summary>Un usuario bloqueado se rechaza aunque la contraseña sea correcta (AC-54).</summary>
    public static bool EstaBloqueado(Usuario usuario, DateTime ahoraUtc) =>
        usuario.BloqueadoHasta is { } hasta && hasta > ahoraUtc;

    /// <summary>
    /// Registra un intento fallido. Al llegar al umbral fija el bloqueo; el contador no se
    /// resetea al bloquear, así que un intento posterior al vencimiento vuelve a bloquear
    /// de inmediato si sigue fallando.
    /// </summary>
    public static void RegistrarFallo(Usuario usuario, DateTime ahoraUtc)
    {
        usuario.IntentosFallidos++;

        if (usuario.IntentosFallidos >= IntentosAntesDeBloquear)
        {
            usuario.BloqueadoHasta = ahoraUtc + DuracionDelBloqueo;
        }
    }

    /// <summary>Un login exitoso limpia el contador y el bloqueo.</summary>
    public static void RegistrarExito(Usuario usuario)
    {
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
    }
}
