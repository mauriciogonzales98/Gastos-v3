using GestionGastos.Api.Datos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GestionGastos.Api.Tests.Integracion;

/// <summary>
/// Levanta la API contra el schema <c>gestiongastos_test</c> de un MySQL real (D-11).
///
/// No se usa el proveedor en memoria de EF Core a propósito: el diseño depende de
/// comportamientos que ese proveedor no reproduce —<c>DECIMAL</c> con escala, <c>GROUP BY</c>
/// traducido a SQL, índices únicos, colación del email—, que son justo las dos áreas que la
/// constitución marca como críticas (Principios I y V). Un test verde contra InMemory sobre
/// una consulta que falla en MySQL sería peor que no tener test.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string CadenaPorDefecto =
        "Server=127.0.0.1;Port=3306;Database=gestiongastos_test;User Id=gestiongastos_app;Password=";

    /// <summary>
    /// Cadena del schema de tests. Se toma de <c>ConnectionStrings:MySqlTest</c>
    /// (user-secrets del proyecto de tests o variable de entorno), nunca de un literal
    /// versionado (Principio IV).
    /// </summary>
    private static string Cadena =>
        Environment.GetEnvironmentVariable("ConnectionStrings__MySqlTest")
        ?? new ConfigurationBuilder().AddUserSecrets<ApiFactory>(optional: true).Build()
            .GetConnectionString("MySqlTest")
        ?? throw new InvalidOperationException(
            "Falta la cadena del schema de tests. Configurarla con:\n" +
            "  dotnet user-secrets set \"ConnectionStrings:MySqlTest\" \"Server=127.0.0.1;...;Database=gestiongastos_test;...\"\n" +
            "  (desde backend/GestionGastos.Api.Tests)\n" +
            "o exportando ConnectionStrings__MySqlTest.");

    static ApiFactory()
    {
        // Program.cs lee la cadena de conexión en el nivel superior, antes de que
        // WebApplicationFactory alcance a aplicar ConfigureAppConfiguration. La variable de
        // entorno sí la toma CreateBuilder, así que es el único punto de inyección que
        // llega a tiempo.
        Environment.SetEnvironmentVariable("ConnectionStrings__MySql", Cadena);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development y no "Testing": fuera de Development la cookie se emite con
        // Secure=Always (FR-055) y el servidor de pruebas habla HTTP, así que el cliente
        // nunca la devolvería y todos los tests de sesión fallarían por el motivo
        // equivocado.
        builder.UseEnvironment("Development");
    }

    public async Task InitializeAsync()
    {
        using var alcance = Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
        await db.Database.MigrateAsync();
    }

    /// <summary>
    /// Deja el schema como recién migrado: borra los datos de usuario y conserva el catálogo
    /// sembrado (monedas y categorías predefinidas). Se llama entre tests para que ninguno
    /// dependa del orden de ejecución.
    /// </summary>
    public async Task LimpiarDatosDeUsuarioAsync()
    {
        using var alcance = Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();

        // DELETE y no TRUNCATE: MySQL rechaza truncar una tabla referenciada por una clave
        // foránea aunque FOREIGN_KEY_CHECKS esté en 0. Como efecto lateral deseable, el
        // AUTO_INCREMENT no se reinicia, así que un test no puede pasar por casualidad
        // reusando el id que dejó otro.
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Movimientos");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Sesiones");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Categorias WHERE UsuarioId IS NOT NULL");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Usuarios");
    }

    async Task IAsyncLifetime.DisposeAsync() => await Task.CompletedTask;
}
