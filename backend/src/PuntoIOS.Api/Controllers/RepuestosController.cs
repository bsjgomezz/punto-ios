using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Accesorios.ConsultarProductos;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Sección Repuestos del panel (S29b): solo lectura de los productos de tipo repuesto, con la misma forma que los
/// accesorios. Pide repuestos.ver (el Técnico la tiene, para consultar stock); los costos (de las variantes y de los
/// movimientos) solo con repuestos.ver_costos, null si no. Un producto que no es repuesto responde 404
/// <c>producto_inexistente</c>. Las altas y los cambios de un repuesto van por <c>/api/v1/accesorios</c> con
/// repuestos.gestionar.
/// </summary>
[ApiController]
[Route("api/v1/repuestos")]
public sealed class RepuestosController(
    ListarProductosHandler listar,
    ObtenerProductoHandler obtener,
    ListarMovimientosHandler listarMovimientos) : ControllerBase
{
    /// <summary>
    /// Repuestos del más nuevo al más viejo. <c>buscar</c>: nombre, marca, modelos o SKU (sin distinguir tildes);
    /// <c>estado</c> filtra por código; <c>stockBajo=true</c>: solo los que tienen alguna variante activa en su mínimo o
    /// por debajo, sin los archivados (salvo con <c>estado=archivado</c>). Nunca lleva costos.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.RepuestosVer)]
    public async Task<ActionResult<PagedResult<ProductoResumenDto>>> Listar(
        [FromQuery] string? buscar,
        [FromQuery] string? estado,
        [FromQuery] bool? stockBajo,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listar.HandleAsync(
            new ListarProductosQuery(
                buscar, null, estado, stockBajo == true, new PageRequest(page, pageSize), SeccionDeProductos.Repuestos),
            ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Ficha del repuesto; el costo de cada variante solo con repuestos.ver_costos.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permisos.RepuestosVer)]
    public async Task<ActionResult<ProductoDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, SeccionDeProductos.Repuestos, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Movimientos de la variante, del más nuevo al más viejo; el costo unitario solo con repuestos.ver_costos.</summary>
    [HttpGet("{id:guid}/variantes/{varianteId:guid}/movimientos")]
    [Authorize(Policy = Permisos.RepuestosVer)]
    public async Task<ActionResult<PagedResult<MovimientoDto>>> Movimientos(
        Guid id,
        Guid varianteId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listarMovimientos.HandleAsync(
            id, varianteId, new PageRequest(page, pageSize), SeccionDeProductos.Repuestos, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
