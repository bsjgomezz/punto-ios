using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace PuntoIOS.Api.Seguridad;

/// <summary>
/// Detrás de un proxy inverso (Tailscale, nginx, el balanceador de una nube) toma la IP real del cliente de X-Forwarded-For.
/// Apagado por defecto para que nadie pueda falsear su IP mandando ese encabezado (los límites van por IP). Solo se confía en
/// proxies de la propia máquina, en las IP de <c>Proxy:ProxiesConfiables</c> y en las redes de <c>Proxy:RedesConfiables</c>
/// (CIDR, por ejemplo <c>10.0.0.0/8</c>), separadas por coma. Se usa solo la última IP del encabezado, la que agregó el proxy:
/// lo que el cliente haya escrito antes no cuenta.
/// </summary>
public static class ProxyDeConfianza
{
    public static WebApplication UseProxyDeConfianza(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Proxy:ConfiarEnEncabezadosReenviados"))
        {
            if (app.Environment.IsProduction())
            {
                app.Logger.LogWarning(
                    "Proxy:ConfiarEnEncabezadosReenviados está apagado. Si la API está detrás de un proxy o balanceador, todas las visitas "
                    + "comparten la misma IP y los límites se agotan entre todos: prendelo y cargá Proxy:RedesConfiables.");
            }

            return app;
        }

        var reenviados = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        };
        foreach (var proxy in Lista(app, "Proxy:ProxiesConfiables"))
        {
            if (IPAddress.TryParse(proxy, out var direccion))
            {
                reenviados.KnownProxies.Add(direccion);
            }
            else
            {
                app.Logger.LogWarning("Proxy:ProxiesConfiables tiene una IP inválida que se ignora: {Proxy}", proxy);
            }
        }

        foreach (var red in Lista(app, "Proxy:RedesConfiables"))
        {
            // "/0" es todo internet: confiar en cualquiera dejaría que cada uno elija su IP.
            if (System.Net.IPNetwork.TryParse(red, out var rango) && rango.PrefixLength > 0)
            {
                reenviados.KnownIPNetworks.Add(rango);
            }
            else
            {
                app.Logger.LogWarning("Proxy:RedesConfiables tiene una red inválida que se ignora: {Red}", red);
            }
        }

        app.UseForwardedHeaders(reenviados);
        return app;
    }

    private static string[] Lista(WebApplication app, string clave) =>
        (app.Configuration[clave] ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
