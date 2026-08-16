using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GestionGastos.Api.Datos.Configuraciones;

public class MovimientoConfiguracion : IEntityTypeConfiguration<Movimiento>
{
    public void Configure(EntityTypeBuilder<Movimiento> e)
    {
        e.ToTable("Movimientos");
        e.HasKey(m => m.Id);

        e.Property(m => m.Tipo).HasConversion<byte>();

        // 13 dígitos enteros + 4 decimales. La escala 4 cubre las monedas ISO 4217 de 3 y 4
        // decimales que podrían sumarse al catálogo sin migrar la tabla (FR-012, D-06).
        // Decimal exacto, nunca punto flotante (Principio V).
        e.Property(m => m.Monto).HasColumnType("decimal(17,4)");

        // Fecha de calendario, sin hora ni zona (FR-039).
        e.Property(m => m.Fecha).HasColumnType("date");

        e.Property(m => m.Nota).HasMaxLength(120);
        e.Property(m => m.CreadoEn).HasColumnType("datetime(6)");
        e.Property(m => m.ActualizadoEn).HasColumnType("datetime(6)");

        e.HasOne(m => m.Usuario)
            .WithMany(u => u.Movimientos)
            .HasForeignKey(m => m.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        e.Property(m => m.MonedaCodigo).HasMaxLength(3).IsRequired();  // varchar(3): ver nota en SesionConfiguracion
        e.HasOne(m => m.Moneda)
            .WithMany()
            .HasForeignKey(m => m.MonedaCodigo)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: dar de baja una categoría es lógico, nunca físico, así que la FK jamás
        // debe arrastrar movimientos (FR-009, AC-14).
        e.HasOne(m => m.Categoria)
            .WithMany(c => c.Movimientos)
            .HasForeignKey(m => m.CategoriaId)
            .OnDelete(DeleteBehavior.Restrict);

        // Orden y paginación del listado: fecha desc con el id como desempate estable
        // (FR-041, D-07).
        e.HasIndex(m => new { m.UsuarioId, m.Fecha, m.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("IX_Movimientos_Listado");

        // Agregaciones del dashboard (FR-028, FR-029, D-08).
        //
        // El orden importa y no es el intuitivo: `Tipo` va antes que `Fecha` porque se
        // compara por igualdad y `Fecha` por rango, y un rango corta el uso de las columnas
        // que vengan después. `CategoriaId`, `MonedaCodigo` y `Monto` están adentro para que
        // el índice cubra el GROUP BY y el SUM sin tocar la tabla.
        //
        // Verificado con EXPLAIN (T119): con el índice anterior —(UsuarioId, Fecha,
        // MonedaCodigo, Tipo)— MySQL elegía escaneo completo de tabla; con este usa `range`
        // e `index`, sin acceso a filas.
        e.HasIndex(m => new { m.UsuarioId, m.Tipo, m.Fecha, m.CategoriaId, m.MonedaCodigo, m.Monto })
            .HasDatabaseName("IX_Movimientos_Dashboard");

        e.HasIndex(m => m.CategoriaId).HasDatabaseName("IX_Movimientos_CategoriaId");
    }
}
