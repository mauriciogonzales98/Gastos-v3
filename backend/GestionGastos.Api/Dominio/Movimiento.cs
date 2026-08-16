namespace GestionGastos.Api.Dominio;

/// <summary>
/// Un gasto o un ingreso registrado. Pertenece a un usuario y se expresa en una única
/// moneda; solo agrega con movimientos de esa misma moneda (FR-033, Principio V).
/// </summary>
public class Movimiento
{
    /// <summary>También es el desempate estable del orden del listado (FR-041).</summary>
    public long Id { get; set; }

    /// <summary>Se asigna desde la sesión activa, nunca desde el cliente (FR-004, AC-08).</summary>
    public long UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    /// <summary>Inmutable una vez registrado (FR-044).</summary>
    public TipoMovimiento Tipo { get; set; }

    /// <summary>Decimal exacto, nunca punto flotante (Principio V). Mayor a cero (FR-017).</summary>
    public decimal Monto { get; set; }

    public required string MonedaCodigo { get; set; }
    public Moneda? Moneda { get; set; }

    public long CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }

    /// <summary>Fecha de calendario, sin hora ni zona (FR-039).</summary>
    public DateOnly Fecha { get; set; }

    /// <summary>Opcional, hasta 120 caracteres. Vacía o de solo espacios se guarda null (FR-019, AC-51).</summary>
    public string? Nota { get; set; }

    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }
}
