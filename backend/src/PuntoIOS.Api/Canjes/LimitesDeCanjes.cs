using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.Api.Canjes;

/// <summary>
/// Límites del plan canje (sección <c>Canjes</c> de la configuración, con valores por defecto en código): solicitudes de
/// cotización por IP en cada ventana de 10 minutos y en cada día. Un valor menor a 1 se trata como 1.
/// </summary>
public sealed class CanjesOptions
{
    public const string Seccion = "Canjes";

    /// <summary>Solicitudes de cotización por IP en cada ventana de 10 minutos.</summary>
    public int SolicitudesPor10MinutosPorIp { get; set; } = 10;

    /// <summary>Solicitudes de cotización por IP en cada día.</summary>
    public int SolicitudesPorDiaPorIp { get; set; } = 30;
}

/// <summary>
/// Plan canje: enlaza la sección <c>Canjes</c> (<see cref="CanjesOptions"/>) y la política por IP de
/// <c>POST /mi-cuenta/canjes</c>, que aplica a la vez el cupo de 10 minutos y el diario. El cuerpo del 429
/// (<c>demasiadas_consultas</c> con Retry-After) lo escribe el <c>OnRejected</c> común del catálogo público.
/// </summary>
public static class LimitesDeCanjes
{
    /// <summary>Política de rate limiting de <c>POST /mi-cuenta/canjes</c>.</summary>
    public const string Solicitudes = "canjes";

    /// <summary>
    /// Tope del formulario: 7 imágenes (la captura y 6 fotos) de hasta 10 MB cada una, más 1 MB para los campos de texto y
    /// el armado del multipart.
    /// </summary>
    public const long MaximoDelFormulario =
        (SolicitudDeCanje.MaximoFotos + 1) * SolicitudDeCanje.TamanoMaximoImagenBytes + 1024 * 1024;

    private const string IpDesconocida = "desconocida";

    public static IServiceCollection AddPlanCanje(this IServiceCollection services)
    {
        services.AddOptions<CanjesOptions>().BindConfiguration(CanjesOptions.Seccion);
        services.AddRateLimiter(options => options.AddPolicy(Solicitudes, http => PorIp(http)));
        return services;
    }

    private static RateLimitPartition<string> PorIp(HttpContext http)
    {
        var direccion = http.Connection.RemoteIpAddress;
        var ip = direccion is null
            ? IpDesconocida
            : (direccion.IsIPv4MappedToIPv6 ? direccion.MapToIPv4() : direccion).ToString();
        var opciones = http.RequestServices.GetRequiredService<IOptions<CanjesOptions>>().Value;
        return RateLimitPartition.Get(
            ip,
            // CreateChained toma cupo de las dos ventanas o de ninguna, y devuelve el lease fallido que trae el
            // Retry-After de la ventana que agotó el cupo.
            _ => RateLimiter.CreateChained(
                Ventana(opciones.SolicitudesPor10MinutosPorIp, TimeSpan.FromMinutes(10)),
                Ventana(opciones.SolicitudesPorDiaPorIp, TimeSpan.FromDays(1))));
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
