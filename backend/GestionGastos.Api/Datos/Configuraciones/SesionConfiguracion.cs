using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestionGastos.Api.Datos.Configuraciones;

public class SesionConfiguracion : IEntityTypeConfiguration<Sesion>
{
    public void Configure(EntityTypeBuilder<Sesion> e)
    {
        e.ToTable("Sesiones");
        e.HasKey(s => s.Id);
        // varchar(36) y no char(36): EF Core 9.0.18 + Pomelo 9.0.0 revientan con un
        // NullReferenceException en FindCollectionMapping al construir el modelo desde un
        // char(n). La diferencia de almacenamiento es irrelevante acá.
        e.Property(s => s.Id).HasMaxLength(36);

        e.Property(s => s.Ticket).HasMaxLength(2048).IsRequired();
        e.Property(s => s.ExpiraEn).HasColumnType("datetime(6)");
        e.Property(s => s.UltimoAccesoEn).HasColumnType("datetime(6)");

        e.HasOne(s => s.Usuario)
            .WithMany()
            .HasForeignKey(s => s.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        e.HasIndex(s => s.UsuarioId).HasDatabaseName("IX_Sesiones_UsuarioId");
        // Soporta la purga de sesiones vencidas (FR-036).
        e.HasIndex(s => s.ExpiraEn).HasDatabaseName("IX_Sesiones_ExpiraEn");
    }
}
