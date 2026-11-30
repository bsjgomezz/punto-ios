using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PuntoIOS.Application.Features.Reparaciones.NotificarPlazosVencidos;

namespace PuntoIOS.Api.Plazos;

/// <summary>Configuración del vigilante de plazos vencidos (sección <c>PlazosDeRetiro</c>).</summary>
public sealed class PlazosDeRetiroOptions
{
    public const string Seccion = "PlazosDeRetiro";

    /// <summary>Registra el servicio en segundo plano. Las pruebas de integración lo desactivan.</summary>
    public bool Habilitado { get; set; } = true;

    /// <summary>Cada cuántos minutos revisa los plazos (por defecto, 60).</summary>
    public int IntervaloMinutos { get; set; } = 60;
}

/// <summary>
/// Servicio en segundo plano (S23.5): corre al arrancar y después cada <see cref="PlazosDeRetiroOptions.IntervaloMinutos"/>.
/// Solo llama al caso de uso en un scope nuevo; los errores se registran y no tiran el proceso.
/// </summary>
public sealed class VigilanteDePlazosDeRetiro(
    IServiceScopeFactory alcances,
    IOptions<PlazosDeRetiroOptions> opciones,
    ILogger<VigilanteDePlazosDeRetiro> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken detencion)
    {
        var configuracion = opciones.Value;
        if (!configuracion.Habilitado)
        {
            logger.LogInformation("Vigilante de plazos de retiro desactivado por configuración.");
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
            var casoDeUso = alcance.ServiceProvider.GetRequiredService<NotificarPlazosVencidosHandler>();
            var avisados = await casoDeUso.HandleAsync(detencion);
            if (avisados > 0)
            {
                logger.LogInformation("Avisé {Cantidad} plazos de retiro vencidos.", avisados);
            }
        }
        catch (OperationCanceledException) when (detencion.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falló una corrida del vigilante de plazos de retiro; se reintentará en el próximo intervalo.");
        }
    }
}
