namespace GestionGastos.Api.Seguridad;

/// <summary>
/// FR-037: entre 8 y 128 caracteres, sin reglas de composición.
///
/// La ausencia de reglas de composición es un requisito, no un descuido: obligar a
/// mayúsculas o símbolos empuja a contraseñas predecibles y no aumenta la entropía real.
/// El límite superior de 128 caracteres es lo que descartó bcrypt en D-02, porque trunca
/// la entrada a 72 bytes.
/// </summary>
public static class PoliticaDeContrasena
{
    public const int LargoMinimo = 8;
    public const int LargoMaximo = 128;

    /// <summary>
    /// La contraseña NO se recorta ni se normaliza (FR-040): se evalúa y se compara tal cual
    /// se ingresó. Se cuentan caracteres, no bytes.
    /// </summary>
    public static bool EsValida(string? contrasena) =>
        contrasena is not null
        && contrasena.Length >= LargoMinimo
        && contrasena.Length <= LargoMaximo;

    public const string MotivoDeRechazo =
        "La contraseña debe tener entre 8 y 128 caracteres.";
}
