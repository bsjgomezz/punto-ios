using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.PedidosWeb;
using PuntoIOS.Application.Features.Reparaciones.SolicitarReparacionWeb;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Datos del formulario público "Solicitá tu reparación". Los campos son nullable a propósito: un dato faltante lo
/// rechaza el caso de uso con 400 y códigos propios, antes de tocar la base. <c>SitioWeb</c> es el campo trampa invisible
/// y <c>AbiertoHaceMs</c> mide cuánto tardó la persona en completar el formulario.
/// </summary>
public sealed record SolicitarReparacionRequest(
    string? Nombre,
    string? Apellido,
    string? Telefono,
    string? Marca,
    string? Modelo,
    string? Problema,
    string? SitioWeb = null,
    long? AbiertoHaceMs = null);

/// <summary>
/// Pedido de reparación sin cuenta (S23.4). Anónimo, con límites por IP y anti-spam. Responde 202 con
/// <c>{ numeroOrden }</c> y NUNCA devuelve el código de seguimiento ni datos del cliente: el código se entrega en el local.
/// </summary>
[ApiController]
[Route("api/v1/publico")]
[AllowAnonymous]
[EncabezadosDelPortal]
public sealed class PedidosWebController(SolicitarReparacionWebHandler solicitar) : ControllerBase
{
    [HttpPost("solicitudes-reparacion")]
    [EnableRateLimiting(LimitesDePedidosWeb.Pedidos)]
    public async Task<ActionResult<PedidoWebDto>> Solicitar(SolicitarReparacionRequest? request, CancellationToken ct)
    {
        var direccion = HttpContext.Connection.RemoteIpAddress;
        var ip = direccion is null
            ? "desconocida"
            : (direccion.IsIPv4MappedToIPv6 ? direccion.MapToIPv4() : direccion).ToString();

        var resultado = await solicitar.HandleAsync(
            new SolicitarReparacionWebCommand(
                request?.Nombre,
                request?.Apellido,
                request?.Telefono,
                request?.Marca,
                request?.Modelo,
                request?.Problema,
                request?.SitioWeb,
                request?.AbiertoHaceMs,
                ip),
            ct);

        return resultado.EsExitoso ? Accepted(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
