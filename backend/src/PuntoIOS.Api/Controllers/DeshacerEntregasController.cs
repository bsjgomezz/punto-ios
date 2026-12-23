using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.Ventas;
using PuntoIOS.Application.Features.Entregas;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.DeshacerEntrega;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Application.Features.Reparaciones.DeshacerEntrega;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// <c>Motivo</c>: 5 a 300 caracteres, obligatorio. <c>Visto</c>: cuándo se entregó (o vendió) según la pantalla; si ya es otra
/// entrega, 409 <c>entrega_cambio</c>. <c>OperacionId</c>: id del envío, para no hacerlo dos veces (opcional).
/// </summary>
public sealed record DeshacerRequest(string? Motivo, DateTimeOffset? Visto = null, Guid? OperacionId = null);

/// <summary>
/// Deshacer entregas y ventas ya cobradas. Las tres piden <c>entregas.anular</c> (de fábrica, solo Administrador), además de poder
/// ver lo que se deshace. La plata vuelve con un movimiento contrario, de hoy; nada del libro se edita ni se borra. Queda registrado y
/// les avisa a los otros Administradores.
/// </summary>
[ApiController]
[Route("api/v1")]
[Authorize(Policy = Permisos.EntregasAnular)]
public sealed class DeshacerEntregasController(
    DeshacerEntregaDeOrdenHandler deshacerOrden,
    DeshacerEntregaDePedidoHandler deshacerPedido,
    DeshacerVentaHandler deshacerVenta) : ControllerBase
{
    /// <summary>
    /// La reparación vuelve a "listo para retirar" (o a la devolución sin reparar que era), sin cobro ni garantía. 404
    /// <c>orden_inexistente</c>; 409 <c>no_esta_entregado</c> o <c>entrega_cambio</c>.
    /// </summary>
    [HttpPost("reparaciones/{id:guid}/entrega/deshacer")]
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public async Task<ActionResult<OrdenReparacionDto>> Reparacion(Guid id, DeshacerRequest request, CancellationToken ct) =>
        Responder(await deshacerOrden.HandleAsync(Comando(id, request), ct));

    /// <summary>
    /// El pedido vuelve a "preparado", con todo apartado otra vez. 404 <c>pedido_inexistente</c>; 409 <c>no_esta_entregado</c>,
    /// <c>entrega_cambio</c>, <c>celular_no_vendido</c>, <c>celular_recomprado</c> o <c>stock_maximo</c>.
    /// </summary>
    [HttpPost("pedidos/{id:guid}/entrega/deshacer")]
    [Authorize(Policy = Permisos.PedidosVer)]
    public async Task<ActionResult<PedidoPanelDto>> Pedido(Guid id, DeshacerRequest request, CancellationToken ct) =>
        Responder(await deshacerPedido.HandleAsync(Comando(id, request), ct));

    /// <summary>
    /// Un celular vendido desde su ficha: queda para volver a publicar o, si venía de una reserva, reservado como antes. 404
    /// <c>celular_inexistente</c>; 409 <c>sin_venta</c>, <c>entrega_cambio</c>, <c>venta_de_pedido</c>, <c>venta_de_mostrador</c>
    /// o <c>celular_recomprado</c>.
    /// </summary>
    [HttpPost("celulares/{id:guid}/venta/deshacer")]
    [Authorize(Policy = Permisos.CelularesVer)]
    public async Task<ActionResult<CelularDto>> Venta(Guid id, DeshacerRequest request, CancellationToken ct) =>
        Responder(await deshacerVenta.HandleAsync(Comando(id, request), ct));

    private static DeshacerCommand Comando(Guid id, DeshacerRequest request) =>
        new(id, request.Motivo, request.Visto, request.OperacionId);

    private ActionResult<T> Responder<T>(Resultado<T> resultado) =>
        resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
}
