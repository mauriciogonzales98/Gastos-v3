using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestionGastos.Api.Datos.Configuraciones;

public class MonedaConfiguracion : IEntityTypeConfiguration<Moneda>
{
    public void Configure(EntityTypeBuilder<Moneda> e)
    {
        e.ToTable("Monedas");
        e.HasKey(m => m.Codigo);
        e.Property(m => m.Codigo).HasMaxLength(3);  // varchar(3): ver nota en SesionConfiguracion

        e.Property(m => m.NombreParaMostrar).HasMaxLength(60).IsRequired();
        e.HasIndex(m => m.NombreParaMostrar).IsUnique().HasDatabaseName("UQ_Monedas_Nombre");

        e.Property(m => m.Decimales).HasColumnType("tinyint unsigned");
        e.Property(m => m.EsPredeterminada).HasDefaultValue(false);

        // "Exactamente una predeterminada" (FR-011, AC-48). MySQL no soporta índices únicos
        // filtrados, así que se emula con una columna generada que vale 1 solo para la
        // predeterminada y NULL para el resto: los NULL no colisionan en un índice único.
        e.Property<int?>("PredeterminadaUnica")
            .HasComputedColumnSql("IF(`EsPredeterminada`, 1, NULL)", stored: true);
        e.HasIndex("PredeterminadaUnica").IsUnique().HasDatabaseName("UQ_Monedas_Predeterminada");
    }
}
