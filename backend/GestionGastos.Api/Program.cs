using GestionGastos.Api.Datos;
using GestionGastos.Api.Features.Auth;
using GestionGastos.Api.Features.Categorias;
using GestionGastos.Api.Features.Dashboard;
using GestionGastos.Api.Features.Monedas;
using GestionGastos.Api.Features.Movimientos;
using GestionGastos.Api.Features.Salud;
using GestionGastos.Api.Seguridad;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// --- Configuración ---
// La cadena de conexión NUNCA vive en appsettings versionado: user-secrets en desarrollo,
// variable de entorno fuera de él (Principio IV).
var cadena = builder.Configuration.GetConnectionString("MySql")
    ?? throw new InvalidOperationException(
        "Falta ConnectionStrings:MySql. Configurarla con:\n" +
        "  dotnet user-secrets set \"ConnectionStrings:MySql\" \"Server=127.0.0.1;...\"\n" +
        "Ver appsettings.Development.example.json.");

var origenFrontend = builder.Configuration["Cors:OrigenFrontend"] ?? "http://localhost:5173";

// --- Servicios ---
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IContextoDeUsuario, ContextoDeUsuario>();
builder.Services.AddSingleton<IHasheadorContrasena, HasheadorContrasena>();

// Versión fija en vez de AutoDetect: AutoDetect abre una conexión en el arranque y en
// tiempo de diseño, lo que haría que `dotnet ef migrations add` exigiera una base viva.
builder.Services.AddDbContext<GestionGastosDbContext>(opciones =>
    opciones.UseMySql(cadena, VersionDelServidor.MySql));

// El almacén de sesiones es singleton y abre su propio alcance por operación: el
// DbContext es scoped y no puede inyectarse en un ITicketStore.
builder.Services.AddSingleton<AlmacenDeSesiones>();
builder.Services.AddHostedService<PurgaDeSesiones>();
builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
    .Configure<AlmacenDeSesiones>((opciones, almacen) => opciones.SessionStore = almacen);

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opciones =>
    {
        opciones.Cookie.Name = "gg_sesion";
        opciones.Cookie.HttpOnly = true;
        // Strict y no Lax: Lax adjunta la cookie en navegaciones de alto nivel y no protege
        // entre puertos del mismo sitio, que es exactamente el entorno de desarrollo
        // (localhost:5173 y localhost:5157 son same-site). FR-055, FR-056, D-12.
        opciones.Cookie.SameSite = SameSiteMode.Strict;
        opciones.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.None
            : CookieSecurePolicy.Always;

        // FR-036: vence a las 24 h de **inactividad**; cada operación corre el plazo.
        opciones.ExpireTimeSpan = TimeSpan.FromHours(24);
        opciones.SlidingExpiration = true;

        // Una API no redirige a una pantalla de login: responde 401 y 403.
        opciones.Events.OnRedirectToLogin = contexto =>
        {
            contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        opciones.Events.OnRedirectToAccessDenied = contexto =>
        {
            contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

// FR-003: toda ruta exige sesión salvo las que se marquen AllowAnonymous explícitamente.
// El default seguro evita que una ruta nueva quede abierta por olvido.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(origenFrontend)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

builder.Services.AddProblemDetails();

var app = builder.Build();

// --- Pipeline ---
app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseCors();

// Antes de autenticar: una petición de otro sitio se rechaza sin llegar a tocar datos.
app.UseOrigenDeLaPeticion(origenFrontend);

app.UseAuthentication();
app.UseAuthorization();

// --- Endpoints ---
// Cada archivo de Features/ expone su propio Map…Endpoints() y se registra acá.
app.MapSaludEndpoints();
app.MapAuthEndpoints();
app.MapMonedasEndpoints();
app.MapCategoriasEndpoints();
app.MapMovimientosEndpoints();
app.MapDashboardEndpoints();

app.Run();

/// <summary>Expuesto para que WebApplicationFactory pueda arrancar la API en los tests.</summary>
public partial class Program;
