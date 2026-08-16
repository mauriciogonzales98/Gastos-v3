using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Features.Categorias;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>FR-006, FR-010, AC-10, AC-12, AC-14.</summary>
[Collection(nameof(ColeccionDeApi))]
public class CategoriasConsultaTests(ApiFactory fabrica) : IAsyncLifetime
{
    public Task InitializeAsync() => fabrica.LimpiarDatosDeUsuarioAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(HttpClient Cliente, long UsuarioId)> CuentaAsync(string email)
    {
        var cliente = fabrica.CreateClient(new() { HandleCookies = true });
        var credenciales = new CredencialesDto(email, "abcdefgh");
        await cliente.PostAsJsonAsync("/api/auth/registro", credenciales);
        await cliente.PostAsJsonAsync("/api/auth/login", credenciales);

        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        var id = await db.Usuarios.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        return (cliente, id);
    }

    private static Task<List<CategoriaResponse>?> Pedir(HttpClient c, string ruta = "/api/categorias") =>
        c.GetFromJsonAsync<List<CategoriaResponse>>(ruta);

    [Fact]
    public async Task Un_usuario_nuevo_ve_las_10_predefinidas_del_sistema()
    {
        var (cliente, _) = await CuentaAsync("ana@ejemplo.com");
        var categorias = await Pedir(cliente);

        Assert.Equal(10, categorias!.Count);
        Assert.All(categorias, c => Assert.True(c.EsDelSistema));
    }

    [Fact]
    public async Task El_filtro_por_tipo_devuelve_solo_ese_tipo()
    {
        // AC-10: el selector de un gasto no ofrece categorías de ingreso.
        var (cliente, _) = await CuentaAsync("ana@ejemplo.com");

        var gastos = await Pedir(cliente, "/api/categorias?tipo=gasto");
        Assert.Equal(7, gastos!.Count);
        Assert.All(gastos, c => Assert.Equal("gasto", c.Tipo));

        var ingresos = await Pedir(cliente, "/api/categorias?tipo=ingreso");
        Assert.Equal(3, ingresos!.Count);
        Assert.All(ingresos, c => Assert.Equal("ingreso", c.Tipo));
    }

    [Fact]
    public async Task Un_tipo_invalido_se_rechaza_indicando_el_motivo()
    {
        var (cliente, _) = await CuentaAsync("ana@ejemplo.com");
        var respuesta = await cliente.GetAsync("/api/categorias?tipo=inventado");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Una_categoria_dada_de_baja_deja_de_ofrecerse()
    {
        // AC-14: no se ofrece al cargar ni al filtrar, aunque la fila siga existiendo.
        var (cliente, usuarioId) = await CuentaAsync("ana@ejemplo.com");

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            db.Categorias.Add(new Categoria
            {
                UsuarioId = usuarioId, Nombre = "De baja", Tipo = TipoMovimiento.Gasto, Activa = false,
            });
            await db.SaveChangesAsync();
        }

        var categorias = await Pedir(cliente);
        Assert.DoesNotContain(categorias!, c => c.Nombre == "De baja");
    }

    [Fact]
    public async Task Las_categorias_propias_de_otro_usuario_no_se_ven()
    {
        // Principio I: lo garantiza el filtro global, no este endpoint.
        var (clienteDeA, _) = await CuentaAsync("a@ejemplo.com");
        var (_, idDeB) = await CuentaAsync("b@ejemplo.com");

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            db.Categorias.Add(new Categoria
            {
                UsuarioId = idDeB, Nombre = "Privada de B", Tipo = TipoMovimiento.Gasto, Activa = true,
            });
            await db.SaveChangesAsync();
        }

        var categorias = await Pedir(clienteDeA);
        Assert.DoesNotContain(categorias!, c => c.Nombre == "Privada de B");
        Assert.Equal(10, categorias!.Count);
    }

    [Fact]
    public async Task Una_categoria_propia_activa_se_ve_junto_a_las_predefinidas()
    {
        var (cliente, usuarioId) = await CuentaAsync("ana@ejemplo.com");

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            db.Categorias.Add(new Categoria
            {
                UsuarioId = usuarioId, Nombre = "Mascotas", Tipo = TipoMovimiento.Gasto, Activa = true,
            });
            await db.SaveChangesAsync();
        }

        var categorias = await Pedir(cliente);
        var propia = Assert.Single(categorias!, c => c.Nombre == "Mascotas");
        Assert.False(propia.EsDelSistema);
        Assert.Equal(11, categorias!.Count);
    }

    [Fact]
    public async Task Sin_sesion_no_se_exponen_categorias()
    {
        var respuesta = await fabrica.CreateClient().GetAsync("/api/categorias");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }
}
