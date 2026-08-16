using System.Security.Claims;
using GestionGastos.Api.Comun;
using GestionGastos.Api.Datos;
using GestionGastos.Api.Dominio;
using GestionGastos.Api.Seguridad;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Features.Auth;

public record CredencialesRequest(string Email, string Contrasena);
public record UsuarioResponse(long Id, string Email);

public static class AuthEndpoints
{
    /// <summary>
    /// Hash señuelo contra el que se verifica cuando el email no existe (D-03).
    ///
    /// Sin esto, un email inexistente respondería mucho más rápido que uno registrado con
    /// contraseña incorrecta, y ese tiempo reabriría por canal lateral exactamente lo que
    /// FR-043 cierra en el mensaje: si el email está registrado o no.
    /// </summary>
    private static readonly Lazy<string> HashSenuelo = new(() =>
        new HasheadorContrasena().Hashear("señuelo-para-igualar-el-tiempo-de-respuesta"));

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/auth");

        grupo.MapPost("/registro", Registrar).AllowAnonymous();
        grupo.MapPost("/login", IniciarSesion).AllowAnonymous();
        grupo.MapPost("/logout", CerrarSesion);
        grupo.MapGet("/me", Yo);

        return app;
    }

    /// <summary>FR-001, FR-037, FR-040. AC-01, AC-02.</summary>
    private static async Task<IResult> Registrar(
        CredencialesRequest peticion,
        GestionGastosDbContext db,
        IHasheadorContrasena hasheador,
        CancellationToken ct)
    {
        var email = NormalizacionDeEmail.Normalizar(peticion.Email);

        if (!NormalizacionDeEmail.EsValido(email))
        {
            return Problemas.Validacion(
                "El email no tiene un formato válido o supera los 254 caracteres.");
        }

        if (!PoliticaDeContrasena.EsValida(peticion.Contrasena))
        {
            return Problemas.Validacion(PoliticaDeContrasena.MotivoDeRechazo);
        }

        // La comparación es sobre el email ya normalizado, así que "ANA@x.com " y
        // "ana@x.com" colisionan (AC-02, FR-040).
        if (await db.Usuarios.AnyAsync(u => u.Email == email, ct))
        {
            return Problemas.Conflicto("Ya existe una cuenta con ese email.");
        }

        var usuario = new Usuario
        {
            Email = email,
            HashContrasena = hasheador.Hashear(peticion.Contrasena),
        };

        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/usuarios/{usuario.Id}",
            new UsuarioResponse(usuario.Id, usuario.Email));
    }

    /// <summary>FR-002, FR-043, FR-047. AC-03, AC-04, AC-54.</summary>
    private static async Task<IResult> IniciarSesion(
        CredencialesRequest peticion,
        HttpContext contexto,
        GestionGastosDbContext db,
        IHasheadorContrasena hasheador,
        CancellationToken ct)
    {
        var email = NormalizacionDeEmail.Normalizar(peticion.Email);
        var ahora = DateTime.UtcNow;

        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == email, ct);

        // Email inexistente: se verifica igual contra el señuelo para no delatar por tiempo,
        // y se devuelve el mismo motivo único (FR-043).
        if (usuario is null)
        {
            hasheador.Verificar(peticion.Contrasena, HashSenuelo.Value);
            return Problemas.NoAutorizado();
        }

        // Bloqueado: se rechaza aunque la contraseña sea correcta, con el mismo motivo
        // (AC-54, FR-047). No se dice que está bloqueado: eso también revelaría que el
        // email existe.
        if (ControlDeIntentos.EstaBloqueado(usuario, ahora))
        {
            return Problemas.NoAutorizado();
        }

        if (!hasheador.Verificar(peticion.Contrasena, usuario.HashContrasena))
        {
            ControlDeIntentos.RegistrarFallo(usuario, ahora);
            await db.SaveChangesAsync(ct);
            return Problemas.NoAutorizado();
        }

        ControlDeIntentos.RegistrarExito(usuario);
        await db.SaveChangesAsync(ct);

        var identidad = new ClaimsIdentity(
            [new Claim(ContextoDeUsuario.ClaimUsuarioId, usuario.Id.ToString())],
            CookieAuthenticationDefaults.AuthenticationScheme);

        await contexto.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identidad));

        return TypedResults.Ok(new UsuarioResponse(usuario.Id, usuario.Email));
    }

    /// <summary>
    /// FR-005, AC-09. SignOutAsync dispara RemoveAsync del almacén, que borra la fila: la
    /// cookie deja de resolver aunque el cliente la conserve. No toca las demás sesiones
    /// del mismo usuario (FR-066).
    /// </summary>
    private static async Task<IResult> CerrarSesion(HttpContext contexto)
    {
        // El estado se fija ANTES de SignOutAsync: el handler de cookie escribe sus headers
        // de expiración y compromete la respuesta, con lo que un TypedResults.NoContent()
        // posterior llegaría tarde y el cliente vería un 200.
        contexto.Response.StatusCode = StatusCodes.Status204NoContent;
        await contexto.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Empty;
    }

    /// <summary>FR-003. Recuperar la sesión ya renueva su plazo de inactividad (FR-036).</summary>
    private static async Task<IResult> Yo(
        IContextoDeUsuario contexto, GestionGastosDbContext db, CancellationToken ct)
    {
        var usuario = await db.Usuarios
            .Where(u => u.Id == contexto.UsuarioIdRequerido)
            .Select(u => new UsuarioResponse(u.Id, u.Email))
            .FirstOrDefaultAsync(ct);

        return usuario is null ? Problemas.NoEncontrado() : TypedResults.Ok(usuario);
    }
}
