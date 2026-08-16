using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>
/// FR-056 (D-12): una petición que crea, modifica o elimina y no viene de la propia
/// aplicación se rechaza con 403 antes de tocar dato alguno, aunque la cookie sea válida.
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class OrigenDeLaPeticionTests(ApiFactory fabrica) : IAsyncLifetime
{
    private const string OtroSitio = "http://sitio-atacante.example";

    public Task InitializeAsync() => fabrica.LimpiarDatosDeUsuarioAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private HttpClient Cliente() => fabrica.CreateClient(new() { HandleCookies = true });

    private static HttpRequestMessage DesdeOtroSitio(HttpMethod metodo, string ruta, object? cuerpo = null)
    {
        var peticion = new HttpRequestMessage(metodo, ruta);
        peticion.Headers.Add("Origin", OtroSitio);
        peticion.Headers.Add("Sec-Fetch-Site", "cross-site");
        if (cuerpo is not null)
        {
            peticion.Content = JsonContent.Create(cuerpo);
        }
        return peticion;
    }

    [Fact]
    public async Task Un_registro_desde_otro_sitio_se_rechaza_y_no_crea_la_cuenta()
    {
        var cliente = Cliente();

        var respuesta = await cliente.SendAsync(DesdeOtroSitio(
            HttpMethod.Post, "/api/auth/registro",
            new CredencialesDto("intruso@ejemplo.com", "abcdefgh")));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);

        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        Assert.Equal(0, await db.Usuarios.CountAsync());
    }

    [Fact]
    public async Task Un_login_desde_otro_sitio_se_rechaza()
    {
        // Cierra el login CSRF: un tercero no puede forzar a la víctima a iniciar sesión
        // con la cuenta del atacante para que sus movimientos queden ahí.
        var cliente = Cliente();
        await cliente.PostAsJsonAsync("/api/auth/registro",
            new CredencialesDto("ana@ejemplo.com", "abcdefgh"));

        var respuesta = await cliente.SendAsync(DesdeOtroSitio(
            HttpMethod.Post, "/api/auth/login",
            new CredencialesDto("ana@ejemplo.com", "abcdefgh")));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Con_sesion_valida_una_mutacion_desde_otro_sitio_se_rechaza()
    {
        var cliente = Cliente();
        await cliente.PostAsJsonAsync("/api/auth/registro", new CredencialesDto("ana@ejemplo.com", "abcdefgh"));
        await cliente.PostAsJsonAsync("/api/auth/login", new CredencialesDto("ana@ejemplo.com", "abcdefgh"));

        // La sesión está activa y la cookie viaja, pero el origen es ajeno.
        var respuesta = await cliente.SendAsync(DesdeOtroSitio(HttpMethod.Post, "/api/auth/logout"));
        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);

        // Y la sesión sigue viva: el rechazo ocurrió antes de tocar nada.
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Una_lectura_desde_otro_sitio_no_se_bloquea()
    {
        // FR-056 habla de crear, modificar y eliminar. Un GET no muta, y el aislamiento de
        // lectura ya lo garantiza el filtro global.
        var cliente = Cliente();
        var respuesta = await cliente.SendAsync(DesdeOtroSitio(HttpMethod.Get, "/api/auth/me"));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Una_mutacion_del_propio_origen_pasa()
    {
        var cliente = Cliente();
        var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/auth/registro")
        {
            Content = JsonContent.Create(new CredencialesDto("ana@ejemplo.com", "abcdefgh")),
        };
        peticion.Headers.Add("Sec-Fetch-Site", "same-origin");

        var respuesta = await cliente.SendAsync(peticion);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }
}
