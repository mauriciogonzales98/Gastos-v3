namespace GestionGastos.Api.Comun;

/// <summary>
/// Resuelve "hoy" y los límites del mes actual en la zona local del usuario, no en la del
/// servidor (FR-039, D-05).
///
/// El navegador manda su zona IANA en el header `X-Client-Timezone`. Se eligió mandar la
/// zona y no el "hoy" ya calculado porque un cliente podría declarar una fecha futura y
/// saltear FR-045; una zona horaria, en cambio, solo puede correr el límite un día y sigue
/// siendo una fecha real en algún lugar del mundo.
/// </summary>
public static class ZonaHorariaDelCliente
{
    public const string Header = "X-Client-Timezone";

    /// <summary>Zona del cliente, o UTC si el header falta o no resuelve.</summary>
    public static TimeZoneInfo Resolver(HttpContext contexto)
    {
        var id = contexto.Request.Headers[Header].ToString();
        if (string.IsNullOrWhiteSpace(id))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            // .NET 8+ acepta identificadores IANA también en Windows, así que el mismo
            // código sirve en las dos plataformas de desarrollo del proyecto.
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    /// <summary>Fecha de hoy en la zona del cliente (FR-016, FR-045).</summary>
    public static DateOnly Hoy(HttpContext contexto) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Resolver(contexto)).DateTime);

    /// <summary>Primer y último día del mes actual del cliente (FR-025, FR-032, FR-039).</summary>
    public static (DateOnly Desde, DateOnly Hasta) MesActual(HttpContext contexto)
    {
        var hoy = Hoy(contexto);
        var desde = new DateOnly(hoy.Year, hoy.Month, 1);
        return (desde, desde.AddMonths(1).AddDays(-1));
    }
}
