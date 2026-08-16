namespace GestionGastos.Api.Seguridad;

/// <summary>
/// FR-056 (D-12): toda operación que crea, modifica o elimina exige que la petición venga de
/// la propia aplicación. Si no, se rechaza con 403 antes de tocar dato alguno.
///
/// La cookie ya va con <c>SameSite=Strict</c>, que impide al navegador adjuntarla en una
/// petición originada por otro sitio. Pero esa es una garantía del **cliente**: esta
/// verificación es la del servidor, y es la única que podemos testear. El Principio I no
/// admite apoyarse en una promesa que no verificamos.
///
/// Se aplica también a <c>registro</c> y <c>login</c>, no solo a las rutas autenticadas:
/// incluir login cierra el *login CSRF*, donde un tercero fuerza a la víctima a iniciar
/// sesión con la cuenta del atacante y así atribuirle sus movimientos.
/// </summary>
public sealed class OrigenDeLaPeticion(RequestDelegate siguiente, string origenPermitido)
{
    private static readonly string[] MetodosQueMutan = ["POST", "PUT", "PATCH", "DELETE"];

    public async Task InvokeAsync(HttpContext contexto)
    {
        if (MetodosQueMutan.Contains(contexto.Request.Method) && !EsDeLaPropiaAplicacion(contexto))
        {
            contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
            contexto.Response.ContentType = "application/problem+json";
            await contexto.Response.WriteAsJsonAsync(new
            {
                type = "about:blank",
                title = "Origen no permitido",
                status = 403,
                detail = "La petición no proviene de la aplicación.",
            });
            return;
        }

        await siguiente(contexto);
    }

    private bool EsDeLaPropiaAplicacion(HttpContext contexto)
    {
        // Sec-Fetch-Site es la señal más directa y la mandan los navegadores actuales.
        var sitio = contexto.Request.Headers["Sec-Fetch-Site"].ToString();
        if (!string.IsNullOrEmpty(sitio))
        {
            return sitio is "same-origin" or "same-site" or "none";
        }

        var origen = contexto.Request.Headers.Origin.ToString();
        if (!string.IsNullOrEmpty(origen))
        {
            return string.Equals(origen, origenPermitido, StringComparison.OrdinalIgnoreCase)
                || string.Equals(origen, ObtenerOrigenPropio(contexto), StringComparison.OrdinalIgnoreCase);
        }

        // Sin ninguno de los dos headers no hay navegador de por medio (curl, un test, un
        // cliente de escritorio). Un ataque CSRF necesita justamente un navegador con la
        // cookie de la víctima, y ese navegador siempre manda al menos uno de los dos.
        return true;
    }

    private static string ObtenerOrigenPropio(HttpContext contexto) =>
        $"{contexto.Request.Scheme}://{contexto.Request.Host}";
}

public static class OrigenDeLaPeticionExtensiones
{
    public static IApplicationBuilder UseOrigenDeLaPeticion(
        this IApplicationBuilder app, string origenPermitido) =>
        app.UseMiddleware<OrigenDeLaPeticion>(origenPermitido);
}
