using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Datos.Seed;

/// <summary>
/// Catálogo de monedas y categorías predefinidas del sistema.
///
/// Las monedas son dato puro: sumar una fila acá —o directamente en la tabla— alcanza para
/// que aparezca en el formulario y se pueda usar, sin tocar código (FR-012, SC-008, AC-49).
/// Las categorías predefinidas van con UsuarioId null: comunes a todos los usuarios y no
/// modificables (FR-006, AC-11).
/// </summary>
public static class DatosIniciales
{
    public static void Aplicar(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Moneda>().HasData(
            new Moneda { Codigo = "ARS", NombreParaMostrar = "Peso argentino", Decimales = 2, EsPredeterminada = true },
            new Moneda { Codigo = "USD", NombreParaMostrar = "Dólar estadounidense", Decimales = 2, EsPredeterminada = false });

        // Ids negativos y fijos: distinguen a simple vista una fila del sistema de una
        // creada por un usuario, y no compiten con el autoincremental.
        modelBuilder.Entity<Categoria>().HasData(
            Sistema(-1, "Comida", TipoMovimiento.Gasto),
            Sistema(-2, "Transporte", TipoMovimiento.Gasto),
            Sistema(-3, "Vivienda", TipoMovimiento.Gasto),
            Sistema(-4, "Servicios", TipoMovimiento.Gasto),
            Sistema(-5, "Salud", TipoMovimiento.Gasto),
            Sistema(-6, "Ocio", TipoMovimiento.Gasto),
            Sistema(-7, "Otros", TipoMovimiento.Gasto),
            Sistema(-8, "Sueldo", TipoMovimiento.Ingreso),
            Sistema(-9, "Ingreso extra", TipoMovimiento.Ingreso),
            Sistema(-10, "Otros", TipoMovimiento.Ingreso));
    }

    private static Categoria Sistema(long id, string nombre, TipoMovimiento tipo) => new()
    {
        Id = id,
        UsuarioId = null,
        Nombre = nombre,
        Tipo = tipo,
        Activa = true,
    };
}
