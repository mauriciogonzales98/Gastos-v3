namespace GestionGastos.Api.Dominio;

/// <summary>
/// Dueño de una cuenta y frontera de visibilidad de todos los datos (Principio I).
/// </summary>
public class Usuario
{
    public long Id { get; set; }

    /// <summary>Normalizado a minúsculas y sin espacios al borde antes de guardar (FR-040).</summary>
    public required string Email { get; set; }

    /// <summary>Argon2id codificado con sus parámetros. Nunca texto plano (FR-035).</summary>
    public required string HashContrasena { get; set; }

    /// <summary>Intentos fallidos consecutivos; se resetea con un login exitoso (FR-047).</summary>
    public int IntentosFallidos { get; set; }

    /// <summary>UTC. Null = sin bloqueo (FR-047).</summary>
    public DateTime? BloqueadoHasta { get; set; }

    public DateTime CreadoEn { get; set; }

    public ICollection<Categoria> Categorias { get; set; } = [];
    public ICollection<Movimiento> Movimientos { get; set; } = [];
}
