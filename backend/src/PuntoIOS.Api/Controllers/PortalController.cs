using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;

namespace PuntoIOS.Api.Controllers;

/// <summary>Consulta del portal. El código viaja en el cuerpo (no en la URL) para que no quede en logs de acceso ni en el historial.</summary>
public sealed record ConsultaPortalRequest(string? Codigo);

/// <summary>
/// Portal público de seguimiento (SDD §7): el cliente consulta con su código, sin cuenta. Es el único controlador
/// anónimo; los límites y el bloqueo los aplica el caso de uso (ver <see cref="ConsultarPortalHandler"/>).
/// </summary>
[ApiController]
[Route("api/v1/portal")]
[AllowAnonymous]
[EncabezadosDelPortal]
public sealed class PortalController(ConsultarPortalHandler consultar) : ControllerBase
{
    /// <summary>
    /// Equipos y reparaciones del cliente dueño del código. Formato inválido, código inexistente y código viejo
    /// responden lo mismo: 404 con <c>codigo_invalido</c>. Demasiadas consultas o IP bloqueada: 429 con Retry-After.
    /// </summary>
    [HttpPost("consulta")]
    public async Task<ActionResult<PortalDto>> Consultar(ConsultaPortalRequest? request, CancellationToken ct)
    {
        var resultado = await consultar.HandleAsync(new ConsultarPortalCommand(request?.Codigo, IpDelCliente()), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// IP de la conexión (detrás de un proxy, la que deja UseForwardedHeaders si está habilitado). Una IPv4 escrita como
    /// IPv6 (::ffff:1.2.3.4) se pasa a IPv4 para que el mismo cliente tenga siempre la misma clave. Sin IP (por ejemplo
    /// en el servidor de pruebas) se usa "desconocida", que funciona como una IP más.
    /// </summary>
    private string IpDelCliente()
    {
        var direccion = HttpContext.Connection.RemoteIpAddress;
        if (direccion is null)
        {
            return ConsultarPortalHandler.IpDesconocida;
        }

        return (direccion.IsIPv4MappedToIPv6 ? direccion.MapToIPv4() : direccion).ToString();
    }
}

/// <summary>
/// Agrega <c>Cache-Control: no-store</c> y <c>Referrer-Policy: no-referrer</c> a todas las respuestas del portal, también
/// a los errores (404, 429 y las de validación automática): son datos personales que no deben quedar en cachés ni
/// filtrarse en el encabezado Referer. Es un filtro "always run" para que se aplique aunque otro filtro corte la ejecución.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class EncabezadosDelPortalAttribute : Attribute, IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        var encabezados = context.HttpContext.Response.Headers;
        encabezados.CacheControl = "no-store";
        encabezados["Referrer-Policy"] = "no-referrer";
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}
