using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using PuntoIOS.Api.PedidosWeb;
using PuntoIOS.Application.Common.Results;

namespace PuntoIOS.Api.CatalogoPublico;

/// <summary>
/// Límites del catálogo público (sección <c>CatalogoPublico</c> de la configuración), por IP y por ventana fija de 60
/// segundos. Las fotos tienen su propio cupo, más amplio, porque una sola visita al catálogo pide una portada por equipo.
/// Un valor menor a 1 se trata como 1.
/// <para>
/// Igual que el portal, el control es en memoria y por instancia, y detrás de un túnel o proxy sin
/// <c>Proxy:ConfiarEnEncabezadosReenviados</c> todas las visitas comparten la misma IP (el cupo pasa a ser global).
/// </para>
/// </summary>
public sealed class CatalogoPublicoOptions
{
    public const string Seccion = "CatalogoPublico";

    /// <summary>Pedidos del listado y de las fichas por IP en cada minuto.</summary>
    public int ConsultasPorMinutoPorIp { get; set; } = 60;

    /// <summary>Fotos por IP en cada minuto.</summary>
    public int FotosPorMinutoPorIp { get; set; } = 300;
}

public static class LimitesDelCatalogoPublico
{
    /// <summary>Política de rate limiting del listado y de la ficha.</summary>
    public const string Consultas = "catalogo-publico";

    /// <summary>Política de rate limiting de las fotos.</summary>
    public const string Fotos = "catalogo-publico-fotos";

    public const string DemasiadasConsultas = "demasiadas_consultas";

    /// <summary>Clave del cupo cuando no se conoce la IP (todas esas visitas lo comparten), igual que el portal.</summary>
    private const string IpDesconocida = "desconocida";

    public static IServiceCollection AddLimitesDelCatalogoPublico(this IServiceCollection services)
    {
        services.AddOptions<CatalogoPublicoOptions>().BindConfiguration(CatalogoPublicoOptions.Seccion);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Consultas, http => PorIp(http, o => o.ConsultasPorMinutoPorIp));
            options.AddPolicy(Fotos, http => PorIp(http, o => o.FotosPorMinutoPorIp));
            options.OnRejected = ResponderRechazoAsync;
        });
        return services;
    }

    /// <summary>
    /// Cupo de ventana fija por IP. La IPv4 escrita como IPv6 (::ffff:1.2.3.4) se pasa a IPv4, como en el portal, para que
    /// el mismo cliente tenga siempre la misma clave. Las opciones se leen al crear la partición de cada IP.
    /// </summary>
    private static RateLimitPartition<string> PorIp(HttpContext http, Func<CatalogoPublicoOptions, int> cupo)
    {
        var direccion = http.Connection.RemoteIpAddress;
        var ip = direccion is null ? IpDesconocida : Normalizar(direccion);
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, cupo(http.RequestServices.GetRequiredService<IOptions<CatalogoPublicoOptions>>().Value)),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
    }

    private static string Normalizar(IPAddress direccion) =>
        (direccion.IsIPv4MappedToIPv6 ? direccion.MapToIPv4() : direccion).ToString();

    /// <summary>
    /// 429 como ProblemDetails, con el mismo formato que el resto de la API (<c>codigo</c> y, si se conoce,
    /// <c>reintentarEnSegundos</c> y el encabezado Retry-After). No se cachea.
    /// </summary>
    private static async ValueTask ResponderRechazoAsync(OnRejectedContext context, CancellationToken ct)
    {
        var respuesta = context.HttpContext.Response;
        var esPedidoWeb = context.HttpContext.Request.Path.StartsWithSegments(
            "/api/v1/publico/solicitudes-reparacion");
        var problema = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = esPedidoWeb
                ? "Hiciste demasiados pedidos. Esperá un momento y volvé a intentar."
                : "Hiciste demasiadas consultas. Esperá un momento y volvé a intentar.",
        };
        problema.Extensions["codigo"] = esPedidoWeb ? LimitesDePedidosWeb.DemasiadosPedidos : DemasiadasConsultas;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
        {
            var segundos = Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds));
            respuesta.Headers.RetryAfter = segundos.ToString(CultureInfo.InvariantCulture);
            problema.Extensions[Error.ClaveReintentarEnSegundos] = segundos;
        }

        respuesta.StatusCode = StatusCodes.Status429TooManyRequests;
        respuesta.Headers.CacheControl = "no-store";
        await respuesta.WriteAsJsonAsync(problema, options: null, contentType: "application/problem+json", cancellationToken: ct);
    }
}
