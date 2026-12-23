using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Metadata;

namespace PuntoIOS.Api.Seguridad;

/// <summary>
/// Cuánto puede pesar el cuerpo de un pedido: 64 KB en las rutas públicas (sin sesión) y 1 MB en el resto. Las que suben
/// archivos conservan el suyo (<c>[RequestSizeLimit]</c>). Uno más grande responde 413 <c>cuerpo_muy_grande</c> sin leerlo.
/// </summary>
public static class TopesDelCuerpo
{
    public const long Publicas = 64 * 1024;

    public const long Resto = 1024 * 1024;

    public static IApplicationBuilder UseTopesDelCuerpo(this IApplicationBuilder app) =>
        app.Use((http, seguir) =>
        {
            var tope = TopeDe(http.GetEndpoint());
            if (http.Request.ContentLength > tope)
            {
                return ErroresDeLaApi.MuyGrandeAsync(http);
            }

            // Para un cuerpo que no dice cuánto pesa: el servidor corta al llegar al tope.
            if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limite)
            {
                limite.MaxRequestBodySize = tope;
            }

            return seguir(http);
        });

    /// <summary>Null = sin tope (ninguna ruta lo pide hoy).</summary>
    private static long? TopeDe(Endpoint? ruta) =>
        ruta?.Metadata.GetMetadata<IRequestSizeLimitMetadata>() is { } propio
            ? propio.MaxRequestBodySize
            : ruta?.Metadata.GetMetadata<IAllowAnonymous>() is not null ? Publicas : Resto;
}
