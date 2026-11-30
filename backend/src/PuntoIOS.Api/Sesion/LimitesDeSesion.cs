using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace PuntoIOS.Api.Sesion;

/// <summary>Límites de <c>GET /sesion</c> (sección <c>Sesion</c> de la configuración), por IP y ventana fija de 60 s.</summary>
public sealed class SesionOptions
{
    public const string Seccion = "Sesion";

    /// <summary>Consultas de sesión por IP en cada minuto.</summary>
    public int ConsultasPorMinutoPorIp { get; set; } = 30;
}

public static class LimitesDeSesion
{
    public const string Consultas = "sesion";

    public const string DemasiadasConsultas = "demasiadas_consultas";

    private const string IpDesconocida = "desconocida";

    public static IServiceCollection AddLimitesDeSesion(this IServiceCollection services)
    {
        services.AddOptions<SesionOptions>().BindConfiguration(SesionOptions.Seccion);
        // El cuerpo del 429 lo escribe el OnRejected que registra el catálogo público: es común a todas las
        // políticas de la API (mismo ProblemDetails, código y Retry-After).
        services.AddRateLimiter(options =>
            options.AddPolicy(Consultas, http => PorIp(http)));
        return services;
    }

    private static RateLimitPartition<string> PorIp(HttpContext http)
    {
        var direccion = http.Connection.RemoteIpAddress;
        var ip = direccion is null ? IpDesconocida : (direccion.IsIPv4MappedToIPv6 ? direccion.MapToIPv4() : direccion).ToString();
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(
                1,
                http.RequestServices.GetRequiredService<IOptions<SesionOptions>>().Value.ConsultasPorMinutoPorIp),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
    }
}
