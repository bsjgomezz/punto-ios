using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace PuntoIOS.Api.PedidosWeb;

/// <summary>Límites del formulario público de pedidos de reparación (sección <c>PedidosWeb</c>).</summary>
public sealed class PedidosWebOptions
{
    public const string Seccion = "PedidosWeb";

    /// <summary>Pedidos por IP en cada ventana de 10 minutos.</summary>
    public int PedidosPor10MinutosPorIp { get; set; } = 3;

    /// <summary>Pedidos por IP en cada día.</summary>
    public int PedidosPorDiaPorIp { get; set; } = 10;
}

/// <summary>Política única del endpoint: aplica a la vez el cupo de 10 minutos y el diario.</summary>
public static class LimitesDePedidosWeb
{
    public const string Pedidos = "pedidos-web";

    public const string DemasiadosPedidos = "demasiados_pedidos";

    private const string IpDesconocida = "desconocida";

    public static IServiceCollection AddLimitesDePedidosWeb(this IServiceCollection services)
    {
        services.AddOptions<PedidosWebOptions>().BindConfiguration(PedidosWebOptions.Seccion);
        // El cuerpo del 429 lo escribe el OnRejected común del catálogo público; acá solo se agrega la política.
        services.AddRateLimiter(options => options.AddPolicy(Pedidos, http => PorIp(http)));
        return services;
    }

    private static RateLimitPartition<string> PorIp(HttpContext http)
    {
        var direccion = http.Connection.RemoteIpAddress;
        var ip = direccion is null
            ? IpDesconocida
            : (direccion.IsIPv4MappedToIPv6 ? direccion.MapToIPv4() : direccion).ToString();
        var opciones = http.RequestServices.GetRequiredService<IOptions<PedidosWebOptions>>().Value;
        return RateLimitPartition.Get(
            ip,
            // CreateChained toma cupo de las dos ventanas o de ninguna, y devuelve el lease fallido que trae el
            // Retry-After de la ventana que agotó el cupo.
            _ => RateLimiter.CreateChained(
                Ventana(opciones.PedidosPor10MinutosPorIp, TimeSpan.FromMinutes(10)),
                Ventana(opciones.PedidosPorDiaPorIp, TimeSpan.FromDays(1))));
    }

    private static FixedWindowRateLimiter Ventana(int cupo, TimeSpan ventana) =>
        new(new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, cupo),
            Window = ventana,
            QueueLimit = 0,
            AutoReplenishment = true,
        });
}
