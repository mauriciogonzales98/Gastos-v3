using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Seguridad;
using GestionGastos.Api.Tests.Integracion;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Aislamiento;

/// <summary>
/// Principio I (NO NEGOCIABLE), FR-004, AC-06, AC-07, SC-005.
///
/// Verifica el aislamiento en la capa donde vive: el global query filter del DbContext.
/// Es la garantía estructural — un endpoint nuevo que olvide filtrar sigue sin ver datos
/// ajenos, porque tendría que escribir IgnoreQueryFilters() a propósito.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class FiltroGlobalTests(ApiFactory fabrica) : IAsyncLifetime
{
    private long _idDeA;
    private long _idDeB;
    private long _movimientoDeB;
    private long _categoriaDeB;

    public async Task InitializeAsync()
    {
        await fabrica.LimpiarDatosDeUsuarioAsync();

        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();

        var a = new Usuario { Email = "a@ejemplo.com", HashContrasena = "x" };
        var b = new Usuario { Email = "b@ejemplo.com", HashContrasena = "x" };
        db.Usuarios.AddRange(a, b);
        await db.SaveChangesAsync();
        _idDeA = a.Id;
        _idDeB = b.Id;

        var categoriaDeB = new Categoria
        {
            UsuarioId = b.Id, Nombre = "Privada de B", Tipo = TipoMovimiento.Gasto, Activa = true,
        };
        db.Categorias.Add(categoriaDeB);
        await db.SaveChangesAsync();
        _categoriaDeB = categoriaDeB.Id;

        var movimientoDeB = new Movimiento
        {
            UsuarioId = b.Id,
            Tipo = TipoMovimiento.Gasto,
            Monto = 1000m,
            MonedaCodigo = "ARS",
            CategoriaId = categoriaDeB.Id,
            Fecha = new DateOnly(2026, 8, 1),
        };
        db.Movimientos.Add(movimientoDeB);
        await db.SaveChangesAsync();
        _movimientoDeB = movimientoDeB.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Crea un contexto que actúa como el usuario indicado.</summary>
    private (IServiceScope Alcance, GestionGastosDbContext Db) ComoUsuario(long? usuarioId)
    {
        var alcance = fabrica.Services.CreateScope();
        var opciones = alcance.ServiceProvider
            .GetRequiredService<DbContextOptions<GestionGastosDbContext>>();
        return (alcance, new GestionGastosDbContext(opciones, new ContextoFijo(usuarioId)));
    }

    [Fact]
    public async Task El_usuario_A_no_ve_ningun_movimiento_de_B()
    {
        var (alcance, db) = ComoUsuario(_idDeA);
        using var _ = alcance;

        Assert.Empty(await db.Movimientos.ToListAsync());
        Assert.Null(await db.Movimientos.FirstOrDefaultAsync(m => m.Id == _movimientoDeB));
    }

    [Fact]
    public async Task El_usuario_B_si_ve_su_propio_movimiento()
    {
        // Contraprueba: sin esto, un filtro que devolviera siempre vacío pasaría el test
        // anterior sin aislar nada.
        var (alcance, db) = ComoUsuario(_idDeB);
        using var _ = alcance;

        Assert.NotNull(await db.Movimientos.FirstOrDefaultAsync(m => m.Id == _movimientoDeB));
    }

    [Fact]
    public async Task El_usuario_A_no_puede_modificar_ni_eliminar_el_movimiento_de_B()
    {
        var (alcance, db) = ComoUsuario(_idDeA);
        using var _ = alcance;

        // El filtro hace que no exista para A: no hay nada que actualizar ni borrar.
        Assert.Equal(0, await db.Movimientos.Where(m => m.Id == _movimientoDeB)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Monto, 1m)));
        Assert.Equal(0, await db.Movimientos.Where(m => m.Id == _movimientoDeB)
            .ExecuteDeleteAsync());

        // AC-07: el movimiento de B queda sin cambios.
        var (alcanceB, dbB) = ComoUsuario(_idDeB);
        using var __ = alcanceB;
        var deB = await dbB.Movimientos.SingleAsync(m => m.Id == _movimientoDeB);
        Assert.Equal(1000m, deB.Monto);
    }

    [Fact]
    public async Task El_usuario_A_no_ve_la_categoria_propia_de_B()
    {
        var (alcance, db) = ComoUsuario(_idDeA);
        using var _ = alcance;

        Assert.Null(await db.Categorias.FirstOrDefaultAsync(c => c.Id == _categoriaDeB));
    }

    [Fact]
    public async Task Las_categorias_predefinidas_son_visibles_para_todos()
    {
        // FR-006: las predefinidas son comunes y NO son una excepción al aislamiento,
        // porque no pertenecen a nadie.
        foreach (var usuario in new[] { _idDeA, _idDeB })
        {
            var (alcance, db) = ComoUsuario(usuario);
            using var _ = alcance;
            Assert.Equal(10, await db.Categorias.CountAsync(c => c.UsuarioId == null));
        }
    }

    [Fact]
    public async Task Sin_sesion_no_se_ve_ningun_movimiento()
    {
        var (alcance, db) = ComoUsuario(null);
        using var _ = alcance;

        Assert.Empty(await db.Movimientos.ToListAsync());
    }

    private sealed class ContextoFijo(long? id) : IContextoDeUsuario
    {
        public long? UsuarioId => id;
        public long UsuarioIdRequerido => id ?? throw new InvalidOperationException("Sin sesión.");
    }
}
