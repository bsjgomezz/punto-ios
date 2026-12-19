using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Finanzas (S31, S33, S34): cuentas de dinero con su saldo, libro de movimientos, resumen de ganancias y exportación del
/// libro a CSV. Solo lectura; exige finanzas.ver.
/// </summary>
[ApiController]
[Route("api/v1/finanzas")]
[Authorize(Policy = Permisos.FinanzasVer)]
public sealed class FinanzasController(
    ListarCuentasHandler listarCuentas,
    ListarMovimientosDeDineroHandler listarMovimientos,
    ObtenerResumenFinancieroHandler obtenerResumen,
    ExportarMovimientosHandler exportarMovimientos) : ControllerBase
{
    /// <summary>Cuentas de dinero del local (Efectivo, Banco, Mercado Pago, etc.) con su saldo.</summary>
    [HttpGet("cuentas")]
    public async Task<ActionResult<IReadOnlyList<CuentaDeDineroDto>>> Cuentas(CancellationToken ct) =>
        Ok(await listarCuentas.HandleAsync(ct));

    /// <summary>
    /// Movimientos de dinero, paginados (por defecto el más nuevo primero). Filtros opcionales: <c>cuentaId</c>,
    /// <c>origen</c> (reparacion, sena, venta_celular, mostrador, pedido_web, compra, gasto, retiro, transferencia,
    /// cierre), <c>desde</c> y <c>hasta</c> (días <c>yyyy-MM-dd</c> de Argentina, inclusive). Orden: <c>sortBy</c>
    /// fecha|monto, <c>sortDirection</c> asc|desc. 400 <c>origen_invalido</c>, <c>rango_invalido</c> u <c>orden_invalido</c>.
    /// </summary>
    [HttpGet("movimientos")]
    public async Task<ActionResult<PagedResult<MovimientoDeDineroDto>>> Movimientos(
        [FromQuery] Guid? cuentaId,
        [FromQuery] string? origen,
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listarMovimientos.HandleAsync(
            new ListarMovimientosDeDineroQuery(cuentaId, origen, desde, hasta, sortBy, sortDirection, new PageRequest(page, pageSize)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Resumen del período (S33): ventas por fuente, costo de lo vendido, ganancia bruta, gastos operativos por categoría,
    /// ganancia neta, retiros, ajustes de caja, flujo y saldo por cuenta, serie diaria y advertencias de costos faltantes.
    /// <c>desde</c> y <c>hasta</c>: días <c>yyyy-MM-dd</c> de Argentina, inclusive, obligatorios, hasta 366 días.
    /// 400 <c>rango_obligatorio</c>, <c>rango_invalido</c> o <c>rango_demasiado_largo</c>.
    /// </summary>
    [HttpGet("resumen")]
    public async Task<ActionResult<ResumenFinancieroDto>> Resumen(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, CancellationToken ct)
    {
        var resultado = await obtenerResumen.HandleAsync(new ObtenerResumenFinancieroQuery(desde, hasta), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Exporta los movimientos del período (y de la cuenta, si se indica) a CSV para Excel (S34): UTF-8 con BOM, separador
    /// <c>;</c>, coma decimal, fechas <c>dd/MM/yyyy HH:mm</c> de Argentina; archivo
    /// <c>movimientos-AAAA-MM-DD_AAAA-MM-DD.csv</c>. Mismos códigos 400 que el resumen.
    /// </summary>
    [HttpGet("movimientos/exportar")]
    public async Task<IActionResult> ExportarMovimientos(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, [FromQuery] Guid? cuentaId, CancellationToken ct)
    {
        var resultado = await exportarMovimientos.HandleAsync(new ExportarMovimientosQuery(desde, hasta, cuentaId), ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.CacheControl = "no-store";
        return File(resultado.Valor!.Contenido, ArchivoCsv.TipoContenido, resultado.Valor.NombreDeArchivo);
    }
}
