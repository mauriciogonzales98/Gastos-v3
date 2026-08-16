namespace GestionGastos.Api.Dominio;

/// <summary>
/// Tipo de un movimiento y de una categoría. La categoría de un movimiento MUST ser
/// siempre del mismo tipo que el movimiento (FR-044).
/// </summary>
public enum TipoMovimiento
{
    Gasto = 1,
    Ingreso = 2,
}
