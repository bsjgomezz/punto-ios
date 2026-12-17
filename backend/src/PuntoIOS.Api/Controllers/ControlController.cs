using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Api.Authentication;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Control;
using PuntoIOS.Application.Features.Control.Consumos;
using PuntoIOS.Application.Features.Control.Movimientos;
using PuntoIOS.Application.Features.Control.Tablero;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Control del taller (S30c). Solo lectura: tablero por técnico, consumos de repuestos e historial de stock.
/// Requiere <c>control.ver</c>. El historial de stock incluye accesorios solo si el usuario también tiene
/// <c>accesorios.ver</c>.
/// </summary>
[ApiController]
[Route("api/v1/control")]
public sealed class ControlController(
    ObtenerTableroControlHandler tablero,
    ListarConsumosControlHandler consumos,
    ListarMovimientosControlHandler movimientos) : ControllerBase
{
    /// <summary>Tablero por técnico: órdenes activas por estado, atrasadas y tiempos promedio de reparación.</summary>
    [HttpGet("tablero")]
    [Authorize(Policy = Permisos.ControlVer)]
    public async Task<ActionResult<TableroControlDto>> Tablero(CancellationToken ct)
    {
        var resultado = await tablero.HandleAsync(ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Consumos de repuestos en reparaciones, con técnico de la orden. Filtros: desde/hasta (yyyy-MM-dd) y tecnicoUsuarioId.</summary>
    [HttpGet("consumos")]
    [Authorize(Policy = Permisos.ControlVer)]
    public async Task<ActionResult<PagedResult<ConsumoRepuestoDto>>> Consumos(
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] Guid? tecnicoUsuarioId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await consumos.HandleAsync(
            new ListarConsumosControlQuery(desde, hasta, tecnicoUsuarioId, new PageRequest(page, pageSize)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Historial de movimientos de stock de repuestos (y accesorios si tiene permiso). Filtros: tipo, usuarioId, desde/hasta.</summary>
    [HttpGet("movimientos")]
    [Authorize(Policy = Permisos.ControlVer)]
    public async Task<ActionResult<PagedResult<MovimientoStockControlDto>>> Movimientos(
        [FromQuery] string? tipo,
        [FromQuery] Guid? usuarioId,
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var incluirAccesorios = User.HasClaim(FirebaseClaims.Permiso, Permisos.AccesoriosVer);
        var resultado = await movimientos.HandleAsync(
            new ListarMovimientosControlQuery(tipo, usuarioId, desde, hasta, incluirAccesorios, new PageRequest(page, pageSize)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
