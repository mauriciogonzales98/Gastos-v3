using GestionGastos.Api.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GestionGastos.Api.Datos;

/// <summary>
/// Usada solo por las herramientas de EF Core (`dotnet ef migrations`, `dotnet ef database
/// update`). Evita levantar el host web completo para generar una migración, y permite
/// hacerlo sin la base corriendo.
/// </summary>
public class FabricaDeContextoEnDiseno : IDesignTimeDbContextFactory<GestionGastosDbContext>
{
    public GestionGastosDbContext CreateDbContext(string[] args)
    {
        var configuracion = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: true)
            .AddUserSecrets<FabricaDeContextoEnDiseno>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        // Para generar el SQL de una migración no hace falta conectarse: alcanza con una
        // cadena sintácticamente válida. Para `database update` sí hay que tener la real
        // en user-secrets.
        var cadena = configuracion.GetConnectionString("MySql")
            ?? "Server=127.0.0.1;Port=3306;Database=gestiongastos;User Id=sin-credencial;Password=";

        var opciones = new DbContextOptionsBuilder<GestionGastosDbContext>()
            .UseMySql(cadena, VersionDelServidor.MySql)
            .Options;

        return new GestionGastosDbContext(opciones, new ContextoDeUsuarioEnDiseno());
    }

    /// <summary>En tiempo de diseño no hay sesión: los filtros globales quedan sin usuario.</summary>
    private sealed class ContextoDeUsuarioEnDiseno : IContextoDeUsuario
    {
        public long? UsuarioId => null;
        public long UsuarioIdRequerido => throw new NotSupportedException("Sin sesión en tiempo de diseño.");
    }
}
