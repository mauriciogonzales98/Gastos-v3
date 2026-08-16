using Microsoft.EntityFrameworkCore;

namespace GestionGastos.Api.Datos;

/// <summary>
/// Versión de MySQL contra la que se genera el SQL. Fija a propósito: `ServerVersion.AutoDetect`
/// abre una conexión en el arranque y en tiempo de diseño, lo que obligaría a tener la base
/// levantada para generar una migración.
/// </summary>
public static class VersionDelServidor
{
    public static readonly ServerVersion MySql = new MySqlServerVersion(new Version(8, 4, 5));
}
