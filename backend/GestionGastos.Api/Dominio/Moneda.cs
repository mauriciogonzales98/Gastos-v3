namespace GestionGastos.Api.Dominio;

/// <summary>
/// Catálogo administrado como dato, sin pantalla de gestión. Sumar una fila alcanza para
/// que la moneda se pueda usar, sin tocar código (FR-012, SC-008).
/// </summary>
public class Moneda
{
    /// <summary>Código ISO 4217 de tres letras.</summary>
    public required string Codigo { get; set; }

    /// <summary>Único y no ambiguo dentro del catálogo: "Peso argentino", no "Peso" (FR-011).</summary>
    public required string NombreParaMostrar { get; set; }

    /// <summary>
    /// Único origen de la precisión admitida de un monto. Es dato, no constante del código
    /// (FR-011, FR-017, Principio V).
    /// </summary>
    public byte Decimales { get; set; }

    /// <summary>Exactamente una fila del catálogo la tiene en true (FR-011, AC-48).</summary>
    public bool EsPredeterminada { get; set; }
}
