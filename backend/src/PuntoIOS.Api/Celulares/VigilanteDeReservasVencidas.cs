using Microsoft.Extensions.Options;
using PuntoIOS.Application.Features.Celulares.Reservas;

namespace PuntoIOS.Api.Celulares;

/// <summary>
/// Servicio en segundo plano (Fase 9, S25), como <see cref="Pedidos.VigilanteDePedidosVencidos"/>: corre al arrancar y
/// después cada <see cref="ReservasDeCelularesOptions.IntervaloMinutos"/> (5 por defecto) y vence las reservas de
/// celulares activas con el vencimiento pasado. Solo llama al caso de uso en un scope nuevo; los errores se registran y no
/// tiran el proceso.
/// </summary>
public sealed class VigilanteDeReservasVencidas(
    IServiceScopeFactory alcances,
    IOptions<ReservasDeCelularesOptions> opciones,
    ILogger<VigilanteDeReservasVencidas> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken detencion)
    {
        var configuracion = opciones.Value;
        if (!configuracion.VigilanteHabilitado)
        {
            logger.LogInformation("Vigilante de reservas de celulares vencidas desactivado por configuración.");
            return;
        }

        var intervalo = TimeSpan.FromMinutes(Math.Max(1, configuracion.IntervaloMinutos));
        await CorridaAsync(detencion);

        using var temporizador = new PeriodicTimer(intervalo);
        while (await temporizador.WaitForNextTickAsync(detencion))
        {
            await CorridaAsync(detencion);
        }
    }

    private async Task CorridaAsync(CancellationToken detencion)
    {
        try
        {
            using var alcance = alcances.CreateScope();
            var casoDeUso = alcance.ServiceProvider.GetRequiredService<VencerReservasHandler>();
            var vencidas = await casoDeUso.HandleAsync(detencion);
            if (vencidas > 0)
            {
                logger.LogInformation("Vencieron {Cantidad} reservas de celulares; la seña quedó por decidir.", vencidas);
            }
        }
        catch (OperationCanceledException) when (detencion.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falló una corrida del vigilante de reservas de celulares; se reintentará en el próximo intervalo.");
        }
    }
}
