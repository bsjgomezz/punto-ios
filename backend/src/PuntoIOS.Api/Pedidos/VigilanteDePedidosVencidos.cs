using Microsoft.Extensions.Options;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;

namespace PuntoIOS.Api.Pedidos;

/// <summary>
/// Servicio en segundo plano (S23.10), como <see cref="Plazos.VigilanteDePlazosDeRetiro"/>: corre al arrancar y después
/// cada <see cref="PedidosOptions.IntervaloMinutos"/> (5 por defecto). Cancela los pedidos pendientes con la reserva
/// vencida, recuerda los comprobantes sin revisar y vuelve a poner en venta los iPhones de los que siguen sin revisarse. Solo llama
/// a cada caso de uso en un scope nuevo; si uno falla se registra, los demás corren igual y el proceso sigue.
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
        await TareaAsync(
            "vencer pedidos", s => s.GetRequiredService<VencerPedidosHandler>().HandleAsync(detencion), detencion);
        await TareaAsync(
            "recordar comprobantes sin revisar",
            s => s.GetRequiredService<RecordarComprobantesHandler>().HandleAsync(detencion),
            detencion);
        await TareaAsync(
            "volver a poner en venta los iPhones sin revisar",
            s => s.GetRequiredService<LiberarCelularesSinRevisarHandler>().HandleAsync(detencion),
            detencion);
    }

    private async Task TareaAsync(string tarea, Func<IServiceProvider, Task<int>> correr, CancellationToken detencion)
    {
        try
        {
            using var alcance = alcances.CreateScope();
            var cantidad = await correr(alcance.ServiceProvider);
            if (cantidad > 0)
            {
                logger.LogInformation("Vigilante de pedidos de la tienda ({Tarea}): {Cantidad} pedidos.", tarea, cantidad);
            }
        }
        catch (OperationCanceledException) when (detencion.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex, "Falló el vigilante de pedidos de la tienda ({Tarea}); se reintentará en el próximo intervalo.", tarea);
        }
    }
}
