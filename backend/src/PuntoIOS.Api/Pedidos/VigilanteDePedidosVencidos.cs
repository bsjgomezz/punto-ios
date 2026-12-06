using Microsoft.Extensions.Options;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;

namespace PuntoIOS.Api.Pedidos;

/// <summary>
/// Servicio en segundo plano (S23.10), como <see cref="Plazos.VigilanteDePlazosDeRetiro"/>: corre al arrancar y después
/// cada <see cref="PedidosOptions.IntervaloMinutos"/> (5 por defecto) y cancela los pedidos pendientes con la reserva
/// vencida. Solo llama al caso de uso en un scope nuevo; los errores se registran y no tiran el proceso.
/// </summary>
public sealed class VigilanteDePedidosVencidos(
    IServiceScopeFactory alcances,
    IOptions<PedidosOptions> opciones,
    ILogger<VigilanteDePedidosVencidos> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken detencion)
    {
        var configuracion = opciones.Value;
        if (!configuracion.VigilanteHabilitado)
        {
            logger.LogInformation("Vigilante de pedidos vencidos desactivado por configuración.");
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
            var casoDeUso = alcance.ServiceProvider.GetRequiredService<VencerPedidosHandler>();
            var vencidos = await casoDeUso.HandleAsync(detencion);
            if (vencidos > 0)
            {
                logger.LogInformation("Vencieron {Cantidad} pedidos de la tienda; se liberó su reserva.", vencidos);
            }
        }
        catch (OperationCanceledException) when (detencion.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falló una corrida del vigilante de pedidos vencidos; se reintentará en el próximo intervalo.");
        }
    }
}
