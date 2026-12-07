using PuntoIOS.Application.Features.Celulares.Reservas;

namespace PuntoIOS.Api.Celulares;

/// <summary>
/// Reservas de celulares (Fase 9): enlaza la sección <c>ReservasDeCelulares</c> (<see cref="ReservasDeCelularesOptions"/>)
/// y registra el vigilante de reservas vencidas.
/// </summary>
public static class ReservasDeCelulares
{
    public static IServiceCollection AddReservasDeCelulares(this IServiceCollection services)
    {
        services.AddOptions<ReservasDeCelularesOptions>().BindConfiguration(ReservasDeCelularesOptions.Seccion);
        services.AddHostedService<VigilanteDeReservasVencidas>();
        return services;
    }
}
