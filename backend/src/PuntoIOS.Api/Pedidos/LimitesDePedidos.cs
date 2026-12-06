using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using PuntoIOS.Application.Features.Pedidos;

namespace PuntoIOS.Api.Pedidos;

/// <summary>
/// Pedidos de la tienda (S23.10): enlaza la sección <c>Pedidos</c> (<see cref="PedidosOptions"/>, que también reciben los
/// casos de uso), el límite por IP para crear pedidos y el vigilante de pedidos vencidos.
/// </summary>
public static class LimitesDePedidos
{
    /// <summary>Política de <c>POST /mi-cuenta/pedidos</c>: 10 por minuto por IP (ventana fija), 429 <c>demasiadas_consultas</c>.</summary>
    public const string Creacion = "pedidos-tienda";

    private const string IpDesconocida = "desconocida";

    public static IServiceCollection AddPedidosDeLaTienda(this IServiceCollection services)
    {
        services.AddOptions<PedidosOptions>().BindConfiguration(PedidosOptions.Seccion);
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<PedidosOptions>>().Value);

        // El cuerpo del 429 (ProblemDetails con "demasiadas_consultas" y Retry-After) lo escribe el OnRejected común que
        // registra el catálogo público.
        services.AddRateLimiter(options => options.AddPolicy(Creacion, http => PorIp(http)));
        services.AddHostedService<VigilanteDePedidosVencidos>();
        return services;
    }

    private static RateLimitPartition<string> PorIp(HttpContext http)
    {
        var direccion = http.Connection.RemoteIpAddress;
        var ip = direccion is null
            ? IpDesconocida
            : (direccion.IsIPv4MappedToIPv6 ? direccion.MapToIPv4() : direccion).ToString();
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(
                1,
                http.RequestServices.GetRequiredService<IOptions<PedidosOptions>>().Value.PedidosPorMinutoPorIp),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
    }
}
