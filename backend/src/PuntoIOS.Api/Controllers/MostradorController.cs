using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Application.Features.Mostrador.AnularVenta;
using PuntoIOS.Application.Features.Mostrador.ConsultarVentas;
using PuntoIOS.Application.Features.Mostrador.RegistrarVenta;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>Ítem de la venta: variante, cantidad 1–999 y, opcional, el precio por unidad (null = el de lista).</summary>
public sealed record ItemDeVentaRequest(Guid? VarianteId, int? Cantidad, decimal? PrecioUnitario = null);

/// <summary>
/// Venta de mostrador. <c>Items</c>: 1 a 50, sin repetir variante. <c>MetodoPago</c>: efectivo, transferencia_bancaria,
/// tarjeta_debito o tarjeta_credito. <c>ClienteId</c>: ficha opcional. <c>Nota</c>: hasta 300.
/// </summary>
public sealed record RegistrarVentaRequest(
    List<ItemDeVentaRequest>? Items,
    string? MetodoPago,
    Guid? ClienteId = null,
    string? Nota = null);

public sealed record AnularVentaRequest(string? Motivo);

/// <summary>
/// Venta de mostrador (S30b) de accesorios y repuestos. Buscar, registrar y ver las ventas pide
/// ventas_mostrador.registrar; anular, ventas_mostrador.anular; cobrar por debajo del precio de lista, además,
/// ventas_mostrador.descuento. Registrar resta stock disponible con movimientos <c>venta</c>; anular lo devuelve con
/// movimientos <c>devolucion</c>. Sin costos en ninguna respuesta.
/// </summary>
[ApiController]
[Route("api/v1/mostrador")]
public sealed class MostradorController(
    BuscarParaVenderHandler buscar,
    ListarVentasDeMostradorHandler listar,
    ObtenerVentaDeMostradorHandler obtener,
    RegistrarVentaDeMostradorHandler registrar,
    AnularVentaDeMostradorHandler anular) : ControllerBase
{
    /// <summary>Variantes que se pueden vender, por nombre, marca, modelo o SKU (hasta 20). 400 <c>texto_invalido</c>.</summary>
    [HttpGet("productos")]
    [Authorize(Policy = Permisos.VentasMostradorRegistrar)]
    public async Task<ActionResult<IReadOnlyList<VarianteParaVenderDto>>> Buscar([FromQuery] string? q, CancellationToken ct)
    {
        var resultado = await buscar.HandleAsync(q, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Ventas del período (<c>desde</c>/<c>hasta</c>, <c>yyyy-MM-dd</c>, inclusive; si faltan, hoy), la más nueva primero,
    /// con el resumen por método de pago. <c>estado</c>: registrada o anulada.
    /// </summary>
    [HttpGet("ventas")]
    [Authorize(Policy = Permisos.VentasMostradorRegistrar)]
    public async Task<ActionResult<ListadoDeVentasDto>> Listar(
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] string? estado,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listar.HandleAsync(
            new ListarVentasDeMostradorQuery(desde, hasta, estado, new PageRequest(page, pageSize)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("ventas/{id:guid}")]
    [Authorize(Policy = Permisos.VentasMostradorRegistrar)]
    public async Task<ActionResult<VentaDeMostradorDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Registra la venta (201). 409 <c>sin_stock_suficiente</c> (con <c>items</c>), 403 <c>sin_permiso_descuento</c>.</summary>
    [HttpPost("ventas")]
    [Authorize(Policy = Permisos.VentasMostradorRegistrar)]
    public async Task<ActionResult<VentaDeMostradorDto>> Registrar(RegistrarVentaRequest request, CancellationToken ct)
    {
        var resultado = await registrar.HandleAsync(
            new RegistrarVentaDeMostradorCommand(
                request.Items?.Select(i => i is null ? null! : new ItemDeVentaPedido(i.VarianteId, i.Cantidad, i.PrecioUnitario)).ToList(),
                request.MetodoPago,
                request.ClienteId,
                request.Nota),
            ct);
        return resultado.EsExitoso
            ? CreatedAtAction(nameof(Obtener), new { id = resultado.Valor!.Id }, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>Anula la venta y devuelve el stock. 409 <c>venta_ya_anulada</c>.</summary>
    [HttpPost("ventas/{id:guid}/anular")]
    [Authorize(Policy = Permisos.VentasMostradorAnular)]
    public async Task<ActionResult<VentaDeMostradorDto>> Anular(Guid id, AnularVentaRequest request, CancellationToken ct)
    {
        var resultado = await anular.HandleAsync(new AnularVentaDeMostradorCommand(id, request.Motivo), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
