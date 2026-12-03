using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace PuntoIOS.Api.MiCuenta;

/// <summary>
/// Límites de las escrituras de <c>/mi-cuenta</c> (sección <c>MiCuenta</c> de la configuración), por IP y ventana fija de
/// 60 s. Todas las escrituras comparten el cupo. Un valor menor a 1 se trata como 1.
/// </summary>
public sealed class MiCuentaOptions
{
    public const string Seccion = "MiCuenta";

    /// <summary>Escrituras (perfil, foto, vínculo, respuesta al presupuesto) por IP en cada minuto.</summary>
    public int EscriturasPorMinutoPorIp { get; set; } = 30;
}

public static class LimitesDeMiCuenta
{
    public const string Escrituras = "mi-cuenta";

    /// <summary>Mismo código que el resto de los 429 por IP (lo escribe el OnRejected común del catálogo público).</summary>
    public const string DemasiadasConsultas = "demasiadas_consultas";

    private const string IpDesconocida = "desconocida";

    public static IServiceCollection AddLimitesDeMiCuenta(this IServiceCollection services)
    {
        services.AddOptions<MiCuentaOptions>().BindConfiguration(MiCuentaOptions.Seccion);
        // El cuerpo del 429 (ProblemDetails con "demasiadas_consultas" y Retry-After) lo escribe el OnRejected que
        // registra el catálogo público: es común a todas las políticas de la API.
        services.AddRateLimiter(options => options.AddPolicy(Escrituras, http => PorIp(http)));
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
                http.RequestServices.GetRequiredService<IOptions<MiCuentaOptions>>().Value.EscriturasPorMinutoPorIp),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
    }
}
