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

/// <summary>Celular de la venta: su garantía y, opcional, el precio (null = el de lista).</summary>
public sealed record CelularDeVentaRequest(Guid? CelularId, decimal? Precio = null, string? Garantia = null);

/// <summary>
/// Venta de mostrador. <c>Items</c>: accesorios, sin repetir variante; puede faltar si hay celulares. <c>Celulares</c>: sin
/// repetir; exige celulares.vender. Entre los dos, de 1 a 50. <c>MetodoPago</c>: efectivo, transferencia_bancaria,
/// tarjeta_debito o tarjeta_credito. <c>ClienteId</c>: ficha opcional. <c>Nota</c>: hasta 300.
/// <c>OperacionId</c>: id del envío, para no registrarlo dos veces (opcional; con otro contenido, 409 <c>operacion_repetida</c>).
/// </summary>
public sealed record RegistrarVentaRequest(
    List<ItemDeVentaRequest>? Items,
    string? MetodoPago,
    Guid? ClienteId = null,
    string? Nota = null,
    List<CelularDeVentaRequest>? Celulares = null,
    Guid? OperacionId = null);

public sealed record AnularVentaRequest(string? Motivo);

/// <summary>
/// Venta de mostrador (S30b) de accesorios y celulares; los repuestos no se venden. Buscar, registrar y ver las ventas pide
/// ventas_mostrador.registrar; anular, ventas_mostrador.anular; cobrar por debajo del precio de lista, además,
/// ventas_mostrador.descuento; ver o llevar celulares, además, celulares.vender. Registrar resta stock disponible con movimientos
/// <c>venta</c> y vende los celulares; anular devuelve el stock con movimientos <c>devolucion</c> y deja los celulares ocultos
/// para volver a publicarlos. Sin costos ni IMEI en ninguna respuesta.
/// </summary>
[ApiController]
[Route("api/v1/mostrador")]
public sealed class MostradorController(
    BuscarParaVenderHandler buscar,
    BuscarCelularesParaVenderHandler buscarCelulares,
    ListarVentasDeMostradorHandler listar,
    ObtenerVentaDeMostradorHandler obtener,
    RegistrarVentaDeMostradorHandler registrar,
    AnularVentaDeMostradorHandler anular) : ControllerBase
{
    /// <summary>
    /// Accesorios que se pueden vender, por nombre, marca, modelo o SKU. Con <c>page</c>: <see cref="PagedResult{T}"/>, los que
    /// tienen stock primero y con <c>q</c> opcional. Sin <c>page</c>: la lista de hasta 20 que usa la versión anterior de la
    /// página, con <c>q</c> obligatorio. 400 <c>texto_invalido</c>.
    /// </summary>
    [HttpGet("productos")]
    [Authorize(Policy = Permisos.VentasMostradorRegistrar)]
    public async Task<ActionResult> Buscar(
        [FromQuery] string? q,
        [FromQuery] int? page,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (page is { } pagina)
        {
            var paginado = await buscar.ListarAsync(q, new PageRequest(pagina, pageSize), ct);
            return paginado.EsExitoso ? Ok(paginado.Valor) : paginado.Error!.ToProblem();
        }

        var resultado = await buscar.HandleAsync(q, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Celulares que se pueden vender (disponibles y con precio), el más nuevo primero, con el buscador de <c>/celulares</c> (las
    /// dos políticas juntas). <c>id</c>: solo ese. Sin IMEI ni costos.
    /// </summary>
    [HttpGet("celulares")]
    [Authorize(Policy = Permisos.VentasMostradorRegistrar)]
    [Authorize(Policy = Permisos.CelularesVender)]
    public async Task<ActionResult<PagedResult<CelularParaVenderDto>>> BuscarCelulares(
        [FromQuery] string? q,
        [FromQuery] Guid? id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        Ok(await buscarCelulares.HandleAsync(q, id, new PageRequest(page, pageSize), ct));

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

    /// <summary>
    /// Registra la venta (201). 409 <c>sin_stock_suficiente</c> (con <c>items</c>), <c>celulares_no_disponibles</c> (con
    /// <c>celulares</c>) o <c>repuesto_no_se_vende</c>; 403 <c>sin_permiso_descuento</c> o <c>sin_permiso_celulares</c>.
    /// </summary>
    [HttpPost("ventas")]
    [Authorize(Policy = Permisos.VentasMostradorRegistrar)]
    public async Task<ActionResult<VentaDeMostradorDto>> Registrar(RegistrarVentaRequest request, CancellationToken ct)
    {
        var resultado = await registrar.HandleAsync(
            new RegistrarVentaDeMostradorCommand(
                request.Items?.Select(i => i is null ? null! : new ItemDeVentaPedido(i.VarianteId, i.Cantidad, i.PrecioUnitario)).ToList(),
                request.MetodoPago,
                request.ClienteId,
                request.Nota,
                request.Celulares?.Select(c => c is null ? null! : new CelularDeVentaPedido(c.CelularId, c.Precio, c.Garantia)).ToList(),
                request.OperacionId),
            ct);
        return resultado.EsExitoso
            ? CreatedAtAction(nameof(Obtener), new { id = resultado.Valor!.Id }, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Anula la venta, devuelve el stock y deja los celulares ocultos para volver a publicarlos. 409 <c>venta_ya_anulada</c> o
    /// <c>celular_no_vendido</c>.
    /// </summary>
    [HttpPost("ventas/{id:guid}/anular")]
    [Authorize(Policy = Permisos.VentasMostradorAnular)]
    public async Task<ActionResult<VentaDeMostradorDto>> Anular(Guid id, AnularVentaRequest request, CancellationToken ct)
    {
        var resultado = await anular.HandleAsync(new AnularVentaDeMostradorCommand(id, request.Motivo), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
