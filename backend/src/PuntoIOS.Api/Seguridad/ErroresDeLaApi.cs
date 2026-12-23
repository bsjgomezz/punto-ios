using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace PuntoIOS.Api.Seguridad;

/// <summary>Respuestas de error que no salen de un caso de uso, con el mismo formato que las demás (<c>codigo</c>).</summary>
public static class ErroresDeLaApi
{
    public const string ErrorInterno = "error_interno";
    public const string TextoInvalido = "texto_invalido";
    public const string CuerpoMuyGrande = "cuerpo_muy_grande";
    public const string PedidoInvalido = "pedido_invalido";

    /// <summary>
    /// Un error inesperado responde lo mismo en todos los entornos, también en Development: un ProblemDetails sin el detalle,
    /// que queda solo en el registro. En la PC del local la API corre en Development y está publicada en internet. Lleva
    /// <c>traceId</c> para encontrarlo en el registro. Un pedido mal armado que rechaza el servidor conserva su 400 o 413.
    /// </summary>
    public static IApplicationBuilder UseErroresSinDetalle(this IApplicationBuilder app) =>
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            StatusCodeSelector = excepcion =>
                excepcion is BadHttpRequestException mal ? mal.StatusCode : StatusCodes.Status500InternalServerError,
            // Un pedido mal armado no es una falla nuestra: anotarlo como error dejaría que cualquiera llene el registro.
            SuppressDiagnosticsCallback = contexto => contexto.Exception is BadHttpRequestException,
            ExceptionHandler = http => http.Response.StatusCode switch
            {
                StatusCodes.Status413PayloadTooLarge => MuyGrandeAsync(http),
                >= 400 and < 500 => ResponderAsync(http, http.Response.StatusCode, PedidoInvalido, "El pedido está mal armado."),
                _ => ResponderAsync(
                    http,
                    StatusCodes.Status500InternalServerError,
                    ErrorInterno,
                    "Algo falló de nuestro lado. Probá de nuevo en un momento."),
            },
        });

    public static Task MuyGrandeAsync(HttpContext http) =>
        ResponderAsync(http, StatusCodes.Status413PayloadTooLarge, CuerpoMuyGrande, "Lo que mandaste es demasiado grande.");

    public static Task TextoInvalidoAsync(HttpContext http) =>
        ResponderAsync(http, StatusCodes.Status400BadRequest, TextoInvalido, MensajeDeTextoInvalido);

    public static ProblemDetails ProblemaDeTextoInvalido() => Problema(StatusCodes.Status400BadRequest, TextoInvalido, MensajeDeTextoInvalido);

    private const string MensajeDeTextoInvalido = "El texto tiene caracteres que no se pueden usar.";

    private static Task ResponderAsync(HttpContext http, int estado, string codigo, string mensaje)
    {
        var problema = Problema(estado, codigo, mensaje);
        problema.Extensions["traceId"] = Activity.Current?.Id ?? http.TraceIdentifier;
        http.Response.StatusCode = estado;
        http.Response.Headers.CacheControl = "no-store";
        return http.Response.WriteAsJsonAsync(
            problema, options: null, contentType: "application/problem+json", cancellationToken: http.RequestAborted);
    }

    private static ProblemDetails Problema(int estado, string codigo, string mensaje)
    {
        var problema = new ProblemDetails { Status = estado, Title = mensaje };
        problema.Extensions["codigo"] = codigo;
        return problema;
    }
}
