using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Compras;
using PuntoIOS.Application.Features.Compras.AnularCompra;
using PuntoIOS.Application.Features.Compras.ConsultarCompras;
using PuntoIOS.Application.Features.Compras.RegistrarCompra;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>Ítem de la compra: variante (de un accesorio o de un repuesto), cantidad 1–9999 y costo unitario en pesos.</summary>
public sealed record ItemDeCompraRequest(Guid? VarianteId, int? Cantidad, decimal? CostoUnitario);

/// <summary>
/// Compra a un proveedor. <c>ProveedorId</c>: activo. <c>Fecha</c>: <c>yyyy-MM-dd</c>, no futura (si falta, hoy).
/// <c>Comprobante</c>: hasta 60. <c>Nota</c>: hasta 500. <c>Items</c>: de 1 a 100, sin repetir variante.
/// <c>CuentaPagoId</c>: cuenta de dinero con la que se pagó (opcional, registra egreso "Mercadería").
/// <c>OperacionId</c>: id del envío, para no registrarlo dos veces (opcional; con otro contenido, 409 <c>operacion_repetida</c>).
/// </summary>
public sealed record RegistrarCompraRequest(
    Guid? ProveedorId,
    List<ItemDeCompraRequest>? Items,
    DateOnly? Fecha = null,
    string? Comprobante = null,
    string? Nota = null,
    Guid? CuentaPagoId = null,
    Guid? OperacionId = null);

/// <summary>Motivo de la anulación: 3 a 300 caracteres.</summary>
public sealed record AnularCompraRequest(string? Motivo);

/// <summary>
/// Compras a proveedores (S29b). Ver (con costos) pide compras.ver; registrar y anular, compras.gestionar (sin importar si
/// las variantes son de accesorios o de repuestos). Registrar suma stock con movimientos <c>compra</c> y lleva el costo
/// de cada variante al promedio ponderado; anular resta con movimientos <c>anulacion_compra</c> (sin tocar el costo).
/// Todo en una transacción con las variantes bloqueadas, y auditado (entidad <c>compra</c>).
/// </summary>
[ApiController]
[Route("api/v1/compras")]
public sealed class ComprasController(
    ListarComprasHandler listar,
    ObtenerCompraHandler obtener,
    RegistrarCompraHandler registrar,
    AnularCompraHandler anular) : ControllerBase
{
    /// <summary>
    /// Compras del día más nuevo al más viejo. <c>proveedorId</c>, <c>estado</c> (registrada o anulada) y días de compra
    /// <c>desde</c>/<c>hasta</c> (<c>yyyy-MM-dd</c>, inclusive). 400 <c>rango_invalido</c> / <c>estado_invalido</c>.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.ComprasVer)]
    public async Task<ActionResult<PagedResult<CompraResumenDto>>> Listar(
        [FromQuery] Guid? proveedorId,
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] string? estado,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listar.HandleAsync(
            new ListarComprasQuery(proveedorId, desde, hasta, estado, new PageRequest(page, pageSize)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permisos.ComprasVer)]
    public async Task<ActionResult<CompraDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Registra la compra (201) y devuelve su ficha.</summary>
    [HttpPost]
    [Authorize(Policy = Permisos.ComprasGestionar)]
    public async Task<ActionResult<CompraDto>> Registrar(RegistrarCompraRequest request, CancellationToken ct)
    {
        var resultado = await registrar.HandleAsync(
            new RegistrarCompraCommand(
                request.ProveedorId,
                request.Fecha,
                request.Comprobante,
                request.Nota,
                request.Items?.Select(i => i is null ? null! : new ItemDeCompraPedido(i.VarianteId, i.Cantidad, i.CostoUnitario)).ToList(),
                request.CuentaPagoId,
                request.OperacionId),
            ct);
        return resultado.EsExitoso
            ? CreatedAtAction(nameof(Obtener), new { id = resultado.Valor!.Id }, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Anula la compra y resta su stock. 409 <c>stock_insuficiente</c> (con <c>items</c>) si alguna variante ya no tiene
    /// sin reservar lo que la compra sumó; 409 <c>compra_ya_anulada</c>.
    /// </summary>
    [HttpPost("{id:guid}/anular")]
    [Authorize(Policy = Permisos.ComprasGestionar)]
    public async Task<ActionResult<CompraDto>> Anular(Guid id, AnularCompraRequest request, CancellationToken ct)
    {
        var resultado = await anular.HandleAsync(new AnularCompraCommand(id, request.Motivo), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
