namespace GestionGastos.Api.Dominio;

/// <summary>
/// Etiqueta de clasificación. Una sola tabla para predefinidas y propias (D-10).
/// </summary>
public class Categoria
{
    public long Id { get; set; }

    /// <summary>
    /// Null = predefinida del sistema: común a todos los usuarios y no modificable
    /// (FR-006, AC-11). Con valor = categoría propia de ese usuario (FR-007).
    /// </summary>
    public long? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    public required string Nombre { get; set; }

    public TipoMovimiento Tipo { get; set; }

    /// <summary>
    /// Baja lógica: false conserva la fila, así que los movimientos que la referencian
    /// siguen mostrando su nombre y sumando en el dashboard (FR-009, AC-14).
    /// </summary>
    public bool Activa { get; set; } = true;

    public ICollection<Movimiento> Movimientos { get; set; } = [];
}
