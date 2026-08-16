using GestionGastos.Api.Datos;

namespace GestionGastos.Api.Seguridad;

/// <summary>
/// Borra periódicamente las sesiones ya vencidas (FR-036, T120).
///
/// El almacén ya purga una sesión vencida cuando alguien intenta usarla, pero una sesión
/// que nadie vuelve a tocar quedaría en la tabla para siempre. Se apoya en el índice de
/// `ExpiraEn`, así que el barrido no recorre la tabla.
/// </summary>
public sealed class PurgaDeSesiones(
    IServiceScopeFactory fabricaDeAlcances,
    ILogger<PurgaDeSesiones> registro) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var reloj = new PeriodicTimer(Intervalo);

        // Una pasada al arrancar, para no esperar la primera hora tras un reinicio.
        do
        {
            try
            {
                using var alcance = fabricaDeAlcances.CreateScope();
                var db = alcance.ServiceProvider.GetRequiredService<GestionGastosDbContext>();
                var borradas = await AlmacenDeSesiones.PurgarVencidasAsync(db, DateTime.UtcNow);

                if (borradas > 0)
                {
                    registro.LogInformation("Purga de sesiones: {Borradas} vencidas.", borradas);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Una purga fallida no puede tumbar la aplicación: se reintenta en la
                // siguiente vuelta.
                registro.LogWarning(ex, "No se pudo purgar sesiones vencidas.");
            }
        }
        while (await reloj.WaitForNextTickAsync(ct));
    }
}
