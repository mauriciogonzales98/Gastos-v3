using GestionGastos.Api.Datos.Seed;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Seguridad;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Datos;

/// <summary>
/// Unidad de trabajo de la aplicación.
///
/// El aislamiento por usuario (Principio I, NO NEGOCIABLE) vive acá, en global query
/// filters, y no en cada consulta: así el default de toda consulta —incluidas las que se
/// escriban después— es seguro, y filtrar de menos exige escribir `IgnoreQueryFilters()`
/// a propósito (D-04).
/// </summary>
public class GestionGastosDbContext(
    DbContextOptions<GestionGastosDbContext> options,
    IContextoDeUsuario contexto) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Sesion> Sesiones => Set<Sesion>();
    public DbSet<Moneda> Monedas => Set<Moneda>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Movimiento> Movimientos => Set<Movimiento>();

    /// <summary>
    /// Expuesto para que los filtros globales lo lean por expresión. EF Core compila el
    /// filtro una vez, así que la lectura debe ser una propiedad del contexto y no una
    /// captura del valor al construirlo.
    /// </summary>
    public long? UsuarioActualId => contexto.UsuarioId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GestionGastosDbContext).Assembly);

        // Movimiento: estrictamente del usuario de la sesión. Sin sesión, ninguna fila.
        // Un GET/PUT/DELETE sobre un id ajeno no encuentra fila y termina en el mismo 404
        // que un id inexistente (FR-004, AC-07).
        modelBuilder.Entity<Movimiento>()
            .HasQueryFilter(m => m.UsuarioId == UsuarioActualId);

        // Categoria: las predefinidas (UsuarioId null) son visibles para todos; las propias,
        // solo para su dueño (FR-006, AC-11, D-10). Las mutaciones exigen además que sea
        // propia — eso lo verifica el endpoint, no este filtro.
        modelBuilder.Entity<Categoria>()
            .HasQueryFilter(c => c.UsuarioId == null || c.UsuarioId == UsuarioActualId);

        DatosIniciales.Aplicar(modelBuilder);

        base.OnModelCreating(modelBuilder);
    }

    public override int SaveChanges()
    {
        EstamparFechas();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        EstamparFechas();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void EstamparFechas()
    {
        var ahora = DateTime.UtcNow;
        foreach (var entrada in ChangeTracker.Entries<Movimiento>())
        {
            if (entrada.State == EntityState.Added)
            {
                entrada.Entity.CreadoEn = ahora;
                entrada.Entity.ActualizadoEn = ahora;
            }
            else if (entrada.State == EntityState.Modified)
            {
                entrada.Entity.ActualizadoEn = ahora;
            }
        }

        foreach (var entrada in ChangeTracker.Entries<Usuario>())
        {
            if (entrada.State == EntityState.Added)
            {
                entrada.Entity.CreadoEn = ahora;
            }
        }
    }
}
