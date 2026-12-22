using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Panel;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Garantía de un celular del pedido. <c>Garantia</c>: sin_garantia, 15_dias, 30_dias, 45_dias o 60_dias.
/// </summary>
public sealed record GarantiaDeCelularRequest(Guid? CelularId, string? Garantia);

/// <summary>
/// Cambio de estado del pedido desde el panel. <c>Estado</c>: preparado, entregado o cancelado. <c>Motivo</c>: obligatorio
/// al cancelar (3 a 200 caracteres). Al entregar, <c>MontoCobrado</c> y <c>MetodoPago</c> son obligatorios, y
/// <c>Garantias</c> lleva la de cada celular del pedido (se ignora si no tiene).
/// </summary>
public sealed record CambiarEstadoPedidoRequest(
    string? Estado,
    string? Motivo = null,
    decimal? MontoCobrado = null,
    string? MetodoPago = null,
    List<GarantiaDeCelularRequest>? Garantias = null);

/// <summary>
/// Pago que se confirma. <c>ComprobanteId</c>: el id del comprobante que revisó el empleado (se lee crudo para que uno mal
/// formado responda <c>comprobante_requerido</c>).
/// </summary>
public sealed record ConfirmarPagoRequest(JsonElement? ComprobanteId);

/// <summary>
/// Rechazo de un comprobante. <c>ComprobanteId</c>: el que revisó el empleado, como al confirmar. <c>Motivo</c>: obligatorio
/// (3 a 200 caracteres); lo ve el cliente.
/// </summary>
public sealed record RechazarComprobanteRequest(JsonElement? ComprobanteId, string? Motivo);

/// <summary>Pago registrado a mano. <c>Medio</c>: transferencia, efectivo u otro.</summary>
public sealed record RegistrarPagoRequest(string? Medio);

/// <summary>
/// Pedidos de la tienda en el panel (S23.10). Ver (también los comprobantes y las fotos de los celulares):
/// <c>pedidos.ver</c>; preparar, entregar, cancelar y todo lo del pago: <c>pedidos.gestionar</c>. Todo queda auditado en la
/// entidad <c>pedido</c>.
/// </summary>
[ApiController]
[Route("api/v1/pedidos")]
public sealed class PedidosController(
    ListarPedidosHandler listar,
    ObtenerPedidoHandler obtener,
    CambiarEstadoPedidoHandler cambiarEstado,
    ConfirmarPagoHandler confirmarPago,
    RechazarComprobanteHandler rechazarComprobante,
    RegistrarPagoHandler registrarPago,
    RegistrarDevolucionHandler registrarDevolucion,
    ObtenerComprobanteDePedidoHandler obtenerComprobante,
    ObtenerFotoDeCelularDePedidoHandler obtenerFotoDeCelular) : ControllerBase
{
    /// <summary>
    /// Pedidos: pendientes primero (el que vence antes), después preparados y después el resto, del más nuevo al más viejo.
    /// <c>estado</c>: vacío = todos, <c>activos</c> (pendiente y preparado) o un estado (400 <c>estado_invalido</c> si no
    /// existe). <c>pago</c>: vacío = todos o un estado de pago (400 <c>pago_invalido</c>); <c>sin_pagar</c> no trae
    /// entregados ni cancelados. <c>pendiente=entregar</c>: solo los pagados que faltan entregar (otro valor, 400
    /// <c>pendiente_invalido</c>). <c>q</c>: número, nombre o teléfono del cliente, sin distinguir tildes.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.PedidosVer)]
    public async Task<ActionResult<PagedResult<PedidoPanelResumenDto>>> Listar(
        [FromQuery] string? estado,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        [FromQuery] string? pago = null,
        [FromQuery] string? pendiente = null,
        CancellationToken ct = default)
    {
        var resultado = await listar.HandleAsync(
            new ListarPedidosQuery(estado, q, new PageRequest(page, pageSize), pago, pendiente), ct);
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
    /// Prepara, entrega (vende los celulares, descuenta el stock y anota un solo ingreso) o cancela (libera la reserva). 400
    /// <c>estado_invalido</c> / <c>motivo_requerido</c> / <c>motivo_invalido</c> / <c>garantia_invalida</c>; 404
    /// <c>pedido_inexistente</c>; 409 <c>transicion_invalida</c>, <c>pago_por_revisar</c> (entregar o cancelar con un
    /// comprobante sin revisar), <c>garantia_requerida</c> (con <c>celulares</c>: los ids que faltan),
    /// <c>celular_no_reservado</c> o <c>stock_insuficiente</c>.
    /// </summary>
    [HttpPost("{id:guid}/estado")]
    [Authorize(Policy = Permisos.PedidosGestionar)]
    public async Task<ActionResult<PedidoPanelDto>> CambiarEstado(
        Guid id, CambiarEstadoPedidoRequest? request, CancellationToken ct)
    {
        var resultado = await cambiarEstado.HandleAsync(
            new CambiarEstadoPedidoCommand(
                id,
                request?.Estado,
                request?.Motivo,
                request?.MontoCobrado,
                request?.MetodoPago,
                LeerGarantias(request?.Garantias)),
            ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Acepta el comprobante revisado: pagado por transferencia. 404 <c>pedido_inexistente</c>; 400
    /// <c>comprobante_requerido</c>; 409 <c>pago_no_informado</c> o <c>comprobante_desactualizado</c> (el cliente subió otro).
    /// </summary>
    [HttpPost("{id:guid}/pago/confirmar")]
    [Authorize(Policy = Permisos.PedidosGestionar)]
    public async Task<ActionResult<PedidoPanelDto>> ConfirmarPago(Guid id, ConfirmarPagoRequest? request, CancellationToken ct)
    {
        var resultado = await confirmarPago.HandleAsync(id, LeerId(request?.ComprobanteId), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Rechaza el comprobante revisado; el cliente puede subir otro, con 2 horas como mínimo. 404 <c>pedido_inexistente</c>; 400
    /// <c>comprobante_requerido</c> / <c>motivo_requerido</c> / <c>motivo_invalido</c>; 409 <c>pago_no_informado</c> o
    /// <c>comprobante_desactualizado</c> (el cliente subió otro).
    /// </summary>
    [HttpPost("{id:guid}/pago/rechazar")]
    [Authorize(Policy = Permisos.PedidosGestionar)]
    public async Task<ActionResult<PedidoPanelDto>> RechazarComprobante(
        Guid id, RechazarComprobanteRequest? request, CancellationToken ct)
    {
        var resultado = await rechazarComprobante.HandleAsync(
            id, LeerId(request?.ComprobanteId), request?.Motivo, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Registra un pago a mano, sin comprobante. 400 <c>medio_invalido</c>; 404 <c>pedido_inexistente</c>; 409
    /// <c>pago_ya_registrado</c>, <c>pago_por_revisar</c> o <c>transicion_invalida</c> (cancelado).
    /// </summary>
    [HttpPost("{id:guid}/pago/registrar")]
    [Authorize(Policy = Permisos.PedidosGestionar)]
    public async Task<ActionResult<PedidoPanelDto>> RegistrarPago(Guid id, RegistrarPagoRequest? request, CancellationToken ct)
    {
        var resultado = await registrarPago.HandleAsync(id, request?.Medio, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Anota que ya se devolvió el dinero de un pedido pagado y cancelado. 404 <c>pedido_inexistente</c>; 409
    /// <c>sin_devolucion_pendiente</c>.
    /// </summary>
    [HttpPost("{id:guid}/pago/devolucion")]
    [Authorize(Policy = Permisos.PedidosGestionar)]
    public async Task<ActionResult<PedidoPanelDto>> RegistrarDevolucion(Guid id, CancellationToken ct)
    {
        var resultado = await registrarDevolucion.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Un comprobante del pedido, con su tipo de contenido. 404 <c>comprobante_inexistente</c>.</summary>
    [HttpGet("{id:guid}/comprobantes/{comprobanteId:guid}")]
    [Authorize(Policy = Permisos.PedidosVer)]
    public async Task<IActionResult> Comprobante(Guid id, Guid comprobanteId, CancellationToken ct)
    {
        var resultado = await obtenerComprobante.HandleAsync(id, comprobanteId, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
    }

    /// <summary>
    /// La foto de un celular del pedido, también si el equipo ya está vendido u oculto. 404 <c>foto_inexistente</c>.
    /// </summary>
    [HttpGet("{id:guid}/celulares/{celularId:guid}/foto")]
    [Authorize(Policy = Permisos.PedidosVer)]
    public async Task<IActionResult> FotoDeCelular(Guid id, Guid celularId, CancellationToken ct)
    {
        var resultado = await obtenerFotoDeCelular.HandleAsync(id, celularId, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
    }

    /// <summary>Las garantías con su celular; lo que llega sin id (o vacío) se descarta.</summary>
    private static List<GarantiaDeCelular> LeerGarantias(List<GarantiaDeCelularRequest>? garantias)
    {
        var leidas = new List<GarantiaDeCelular>();
        foreach (var garantia in garantias ?? [])
        {
            if (garantia?.CelularId is { } celularId)
            {
                leidas.Add(new GarantiaDeCelular(celularId, garantia.Garantia));
            }
        }

        return leidas;
    }

    /// <summary>El id, o null si falta o no es un texto con forma de id.</summary>
    private static Guid? LeerId(JsonElement? valor) =>
        valor is { ValueKind: JsonValueKind.String } texto && texto.TryGetGuid(out var id) ? id : null;
}
