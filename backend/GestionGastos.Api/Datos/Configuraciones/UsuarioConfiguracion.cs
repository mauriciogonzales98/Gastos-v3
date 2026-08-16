using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestionGastos.Api.Datos.Configuraciones;

public class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> e)
    {
        e.ToTable("Usuarios");
        e.HasKey(u => u.Id);

        // La normalización a minúsculas (FR-040) garantiza que solo se almacenan minúsculas,
        // así que la columna usa colación sensible a mayúsculas: la insensibilidad la aporta
        // la normalización, no la base. `A@x.com` y `a@x.com` colisionan igual en el único
        // porque ambos se guardan como `a@x.com`.
        e.Property(u => u.Email)
            .HasMaxLength(254)
            .UseCollation("utf8mb4_0900_as_cs")
            .IsRequired();
        e.HasIndex(u => u.Email).IsUnique().HasDatabaseName("UQ_Usuarios_Email");

        e.Property(u => u.HashContrasena).HasMaxLength(255).IsRequired();
        e.Property(u => u.IntentosFallidos).HasDefaultValue(0);
        e.Property(u => u.CreadoEn).HasColumnType("datetime(6)");
        e.Property(u => u.BloqueadoHasta).HasColumnType("datetime(6)");
    }
}
