using GestionGastos.Api.Dominio;

namespace GestionGastos.Api.Comun;

/// <summary>
/// FR-017: el monto debe ser mayor a cero, con a lo sumo la cantidad de decimales que admite
/// **su moneda** y no más de 13 dígitos enteros.
///
/// La cantidad de decimales se lee de la fila de la moneda, nunca de una constante: es lo
/// que hace cierto que sumar una moneda al catálogo no requiera cambios de código (FR-012,
/// SC-008). Una moneda sin centavos valida con cero decimales, no con dos.
/// </summary>
public static class ValidacionDeMonto
{
    public const int DigitosEnterosMaximos = 13;

    public static bool EsValido(decimal monto, Moneda moneda, out string motivo)
    {
        if (monto <= 0m)
        {
            motivo = "El monto debe ser mayor a cero.";
            return false;
        }

        if (DecimalesDe(monto) > moneda.Decimales)
        {
            motivo = moneda.Decimales == 0
                ? $"{moneda.NombreParaMostrar} no admite decimales."
                : $"{moneda.NombreParaMostrar} admite como máximo {moneda.Decimales} decimales.";
            return false;
        }

        if (DigitosEnterosDe(monto) > DigitosEnterosMaximos)
        {
            motivo = $"El monto no puede tener más de {DigitosEnterosMaximos} dígitos enteros.";
            return false;
        }

        motivo = string.Empty;
        return true;
    }

    /// <summary>
    /// Decimales significativos. `decimal` conserva la escala con la que se construyó, así
    /// que 10.50m declara escala 2 aunque el último dígito sea cero; se normaliza para no
    /// rechazar "10.50" en una moneda de un solo decimal cuando el valor real es 10.5.
    /// </summary>
    private static int DecimalesDe(decimal monto)
    {
        var normalizado = monto / 1.000000000000000000000000000000000m;
        return (decimal.GetBits(normalizado)[3] >> 16) & 0xFF;
    }

    private static int DigitosEnterosDe(decimal monto)
    {
        var entero = decimal.Truncate(Math.Abs(monto));
        return entero == 0m ? 1 : (int)Math.Floor(Math.Log10((double)entero)) + 1;
    }
}
