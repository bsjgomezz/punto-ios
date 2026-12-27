using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using PuntoIOS.Api.Seguridad;

namespace PuntoIOS.Api.Testeos;

/// <summary>Límites de los testeos (sección <c>Testeos</c> de la configuración). Un valor menor a 1 se trata como 1.</summary>
public sealed class TesteosOptions
{
    public const string Seccion = "Testeos";

    /// <summary>
    /// Pedidos con código por IP en cada minuto (abrir y guardar comparten el cupo). Todos los equipos del local salen con
    /// la misma IP; igual es muy poco para adivinar un código de 50 bits que dura 2 horas.
    /// </summary>
    public int PedidosPorMinutoPorIp { get; set; } = 30;
}

/// <summary>Límite por IP de <c>/publico/testeos</c>. El 429 lo escribe el <c>OnRejected</c> común del catálogo público.</summary>
public static class LimitesDeTesteos
{
    public const string Pedidos = "testeos";

    public static IServiceCollection AddLimitesDeTesteos(this IServiceCollection services)
    {
        services.AddOptions<TesteosOptions>().BindConfiguration(TesteosOptions.Seccion);
        services.AddRateLimiter(options => options.AddPolicy(Pedidos, http =>
            RateLimitPartition.GetFixedWindowLimiter(DireccionDelCliente.Clave(http), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(
                    1, http.RequestServices.GetRequiredService<IOptions<TesteosOptions>>().Value.PedidosPorMinutoPorIp),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            })));
        return services;
    }
}
