using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestionGastos.Api.Datos.Configuraciones;

public class CategoriaConfiguracion : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> e)
    {
        e.ToTable("Categorias");
        e.HasKey(c => c.Id);

        e.Property(c => c.Nombre).HasMaxLength(60).IsRequired();
        e.Property(c => c.Tipo).HasConversion<byte>();
        e.Property(c => c.Activa).HasDefaultValue(true);

        e.HasOne(c => c.Usuario)
            .WithMany(u => u.Categorias)
            .HasForeignKey(c => c.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        // Único por usuario y tipo: dos usuarios distintos sí pueden repetir un nombre.
        // Con UsuarioId NULL (predefinidas) MySQL no aplica el único, que es lo correcto:
        // "Otros" existe como gasto y como ingreso, distinguidos por Tipo.
        e.HasIndex(c => new { c.UsuarioId, c.Tipo, c.Nombre })
            .IsUnique()
            .HasDatabaseName("UQ_Categorias_Usuario_Tipo_Nombre");

        e.HasIndex(c => new { c.UsuarioId, c.Tipo, c.Activa })
            .HasDatabaseName("IX_Categorias_Usuario_Tipo_Activa");
    }
}
