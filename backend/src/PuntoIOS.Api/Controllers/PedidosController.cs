using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Panel;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Cambio de estado del pedido desde el panel. <c>Estado</c>: preparado, entregado o cancelado. <c>Motivo</c>: obligatorio
/// al cancelar (3 a 200 caracteres). Al entregar, <c>MontoCobrado</c> y <c>MetodoPago</c> son obligatorios.
/// </summary>
public sealed record CambiarEstadoPedidoRequest(string? Estado, string? Motivo = null, decimal? MontoCobrado = null, string? MetodoPago = null);

/// <summary>
/// Pedidos de la tienda en el panel (S23.10). Ver: <c>pedidos.ver</c>; preparar, entregar y cancelar:
/// <c>pedidos.gestionar</c>. Todo queda auditado en la entidad <c>pedido</c>.
/// </summary>
[ApiController]
[Route("api/v1/pedidos")]
public sealed class PedidosController(
    ListarPedidosHandler listar,
    ObtenerPedidoHandler obtener,
    CambiarEstadoPedidoHandler cambiarEstado) : ControllerBase
{
    /// <summary>
    /// Pedidos: pendientes primero (el que vence antes), después preparados y después el resto, del más nuevo al más viejo.
    /// <c>estado</c>: vacío = todos, <c>activos</c> (pendiente y preparado) o un estado (400 <c>estado_invalido</c> si no
    /// existe). <c>q</c>: número, nombre o teléfono del cliente, sin distinguir tildes.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.PedidosVer)]
    public async Task<ActionResult<PagedResult<PedidoPanelResumenDto>>> Listar(
        [FromQuery] string? estado,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listar.HandleAsync(new ListarPedidosQuery(estado, q, new PageRequest(page, pageSize)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Ficha del pedido con los datos del cliente. 404 <c>pedido_inexistente</c>.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permisos.PedidosVer)]
    public async Task<ActionResult<PedidoPanelDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Prepara, entrega (registra las ventas y descuenta el stock) o cancela (libera la reserva). 400
    /// <c>estado_invalido</c> / <c>motivo_requerido</c> / <c>motivo_invalido</c>; 404 <c>pedido_inexistente</c>; 409
    /// <c>transicion_invalida</c> o <c>stock_insuficiente</c>.
    /// </summary>
    [HttpPost("{id:guid}/estado")]
    [Authorize(Policy = Permisos.PedidosGestionar)]
    public async Task<ActionResult<PedidoPanelDto>> CambiarEstado(
        Guid id, CambiarEstadoPedidoRequest? request, CancellationToken ct)
    {
        var resultado = await cambiarEstado.HandleAsync(
            new CambiarEstadoPedidoCommand(id, request?.Estado, request?.Motivo, request?.MontoCobrado, request?.MetodoPago), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
