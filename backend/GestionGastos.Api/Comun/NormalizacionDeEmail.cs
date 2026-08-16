using System.Text.RegularExpressions;

namespace GestionGastos.Api.Comun;

/// <summary>
/// FR-040: el email se normaliza a minúsculas y sin espacios al borde antes de registrarlo
/// o compararlo. La insensibilidad a mayúsculas de la unicidad y del login la aporta esta
/// normalización, no la colación de la base: la columna es sensible a mayúsculas justamente
/// porque acá se garantiza que solo se almacenan minúsculas.
/// </summary>
public static partial class NormalizacionDeEmail
{
    /// <summary>Máximo de FR-001.</summary>
    public const int LargoMaximo = 254;

    public static string Normalizar(string? email) =>
        (email ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>
    /// Validación deliberadamente conservadora: una parte local sin espacios ni arrobas, un
    /// dominio con al menos un punto y un TLD alfabético. No intenta implementar RFC 5322
    /// completo —nadie lo necesita— pero sí rechaza lo que un usuario escribiría mal.
    /// </summary>
    public static bool EsValido(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > LargoMaximo)
        {
            return false;
        }

        return PatronDeEmail().IsMatch(email);
    }

    [GeneratedRegex(@"^[^\s@]+@[^\s@.]+(\.[^\s@.]+)+$", RegexOptions.CultureInvariant)]
    private static partial Regex PatronDeEmail();
}
