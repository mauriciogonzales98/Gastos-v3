using System.Net;
using System.Net.Http.Json;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>
/// Registro, login, logout y sesión. Cubre T031 a T038 y T135.
/// Corre contra MySQL real en <c>gestiongastos_test</c> (D-11).
/// </summary>
[Collection(nameof(ColeccionDeApi))]
public class AuthTests(ApiFactory fabrica) : IAsyncLifetime
{
    private HttpClient Cliente() => fabrica.CreateClient(new()
    {
        HandleCookies = true,
        AllowAutoRedirect = false,
    });

    public Task InitializeAsync() => fabrica.LimpiarDatosDeUsuarioAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static CredencialesDto Credenciales(string email = "ana@ejemplo.com", string clave = "abcdefgh")
        => new(email, clave);

    // ---------- T031: registro (AC-01, AC-02) ----------

    [Fact]
    public async Task Registro_crea_la_cuenta_y_permite_iniciar_sesion()
    {
        var cliente = Cliente();

        var alta = await cliente.PostAsJsonAsync("/api/auth/registro", Credenciales());
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);

        var login = await cliente.PostAsJsonAsync("/api/auth/login", Credenciales());
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Theory]
    [InlineData("ANA@EJEMPLO.COM")]
    [InlineData("  ana@ejemplo.com  ")]
    [InlineData("Ana@Ejemplo.Com")]
    public async Task Registro_rechaza_el_mismo_email_escrito_distinto(string variante)
    {
        var cliente = Cliente();
        await cliente.PostAsJsonAsync("/api/auth/registro", Credenciales());

        var segundo = await cliente.PostAsJsonAsync("/api/auth/registro", Credenciales(variante));
        Assert.Equal(HttpStatusCode.Conflict, segundo.StatusCode);

        // AC-02: la cantidad de cuentas con ese email sigue siendo una.
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        Assert.Equal(1, await db.Usuarios.CountAsync(u => u.Email == "ana@ejemplo.com"));
    }

    [Theory]
    [InlineData("sin-arroba", "abcdefgh")]
    [InlineData("ana@ejemplo.com", "abcdefg")]      // 7 caracteres
    public async Task Registro_rechaza_datos_invalidos_sin_crear_cuenta(string email, string clave)
    {
        var cliente = Cliente();
        var respuesta = await cliente.PostAsJsonAsync("/api/auth/registro", new CredencialesDto(email, clave));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);

        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        Assert.Equal(0, await db.Usuarios.CountAsync());
    }

    [Fact]
    public async Task Registro_acepta_128_caracteres_y_rechaza_129()
    {
        var cliente = Cliente();

        var ok = await cliente.PostAsJsonAsync("/api/auth/registro",
            new CredencialesDto("a@ejemplo.com", new string('x', 128)));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var largo = await cliente.PostAsJsonAsync("/api/auth/registro",
            new CredencialesDto("b@ejemplo.com", new string('x', 129)));
        Assert.Equal(HttpStatusCode.BadRequest, largo.StatusCode);
    }

    // ---------- T032: login con motivo único (AC-03, AC-04, FR-043) ----------

    [Fact]
    public async Task Email_inexistente_y_contrasena_incorrecta_dan_la_misma_respuesta()
    {
        var cliente = Cliente();
        await cliente.PostAsJsonAsync("/api/auth/registro", Credenciales());

        var inexistente = await cliente.PostAsJsonAsync("/api/auth/login",
            Credenciales("nadie@ejemplo.com"));
        var incorrecta = await cliente.PostAsJsonAsync("/api/auth/login",
            Credenciales(clave: "otraClave123"));

        Assert.Equal(HttpStatusCode.Unauthorized, inexistente.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, incorrecta.StatusCode);

        // FR-043: el cuerpo tiene que ser indistinguible entre ambos casos.
        Assert.Equal(
            await inexistente.Content.ReadAsStringAsync(),
            await incorrecta.Content.ReadAsStringAsync());
    }

    // ---------- T033: bloqueo por intentos (AC-54, FR-047) ----------

    [Fact]
    public async Task Tras_5_fallos_se_rechaza_incluso_la_contrasena_correcta()
    {
        var cliente = Cliente();
        await cliente.PostAsJsonAsync("/api/auth/registro", Credenciales());

        for (var i = 0; i < 5; i++)
        {
            var fallo = await cliente.PostAsJsonAsync("/api/auth/login", Credenciales(clave: "malaClave1"));
            Assert.Equal(HttpStatusCode.Unauthorized, fallo.StatusCode);
        }

        var conLaCorrecta = await cliente.PostAsJsonAsync("/api/auth/login", Credenciales());
        Assert.Equal(HttpStatusCode.Unauthorized, conLaCorrecta.StatusCode);

        // El bloqueo dura al menos 15 minutos y está persistido, no en memoria.
        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        var usuario = await db.Usuarios.SingleAsync();
        Assert.NotNull(usuario.BloqueadoHasta);
        Assert.True(usuario.BloqueadoHasta > DateTime.UtcNow.AddMinutes(14));
    }

    // ---------- T034: logout invalida en el servidor (AC-09, FR-005) ----------

    [Fact]
    public async Task Logout_invalida_la_sesion_en_el_servidor()
    {
        var cliente = Cliente();
        await cliente.PostAsJsonAsync("/api/auth/registro", Credenciales());
        await cliente.PostAsJsonAsync("/api/auth/login", Credenciales());

        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/auth/me")).StatusCode);

        var salida = await cliente.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, salida.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/auth/me")).StatusCode);

        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        Assert.Equal(0, await db.Sesiones.CountAsync());
    }

    // ---------- T037: ruta protegida sin sesión (AC-05) ----------

    [Fact]
    public async Task Sin_sesion_una_ruta_protegida_devuelve_401()
    {
        var respuesta = await Cliente().GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ---------- T038: la contraseña no se guarda recuperable (AC-35, SC-006) ----------

    [Fact]
    public async Task La_contrasena_almacenada_no_es_recuperable()
    {
        var cliente = Cliente();
        await cliente.PostAsJsonAsync("/api/auth/registro", Credenciales(clave: "miClaveSecreta"));

        using var alcance = fabrica.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        var usuario = await db.Usuarios.SingleAsync();

        Assert.DoesNotContain("miClaveSecreta", usuario.HashContrasena);
        Assert.StartsWith("$argon2id$", usuario.HashContrasena);
    }

    // ---------- T135: sesiones simultáneas (FR-066) ----------

    [Fact]
    public async Task Dos_sesiones_simultaneas_y_cerrar_una_no_afecta_a_la_otra()
    {
        var registro = Cliente();
        await registro.PostAsJsonAsync("/api/auth/registro", Credenciales());

        var primera = Cliente();
        var segunda = Cliente();
        await primera.PostAsJsonAsync("/api/auth/login", Credenciales());
        await segunda.PostAsJsonAsync("/api/auth/login", Credenciales());

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            Assert.Equal(2, await db.Sesiones.CountAsync());
        }

        await primera.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await primera.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await segunda.GetAsync("/api/auth/me")).StatusCode);
    }

    // ---------- T035: expiración por inactividad (AC-36, SC-010) ----------

    [Fact]
    public async Task Una_sesion_vencida_exige_autenticarse_de_nuevo()
    {
        var cliente = Cliente();
        await cliente.PostAsJsonAsync("/api/auth/registro", Credenciales());
        await cliente.PostAsJsonAsync("/api/auth/login", Credenciales());

        using (var alcance = fabrica.Services.CreateScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
            await db.Sesiones.ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.ExpiraEn, DateTime.UtcNow.AddHours(-1)));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/auth/me")).StatusCode);
    }
}

public record CredencialesDto(string Email, string Contrasena);
