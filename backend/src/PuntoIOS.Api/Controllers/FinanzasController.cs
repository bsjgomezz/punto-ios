using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Finanzas.Ventas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Finanzas (S31, S33, S34): cuentas de dinero con su saldo, libro de movimientos, resumen de ganancias, exportación del
/// libro a CSV y sección Ventas. Solo lectura; exige finanzas.ver. Los retiros personales, solo con finanzas.retiros, y lo
/// pagado por equipos, solo con celulares.ver_costos: a los demás se les dice que hay movimientos que no ven, nada más.
/// </summary>
[ApiController]
[Route("api/v1/finanzas")]
[Authorize(Policy = Permisos.FinanzasVer)]
public sealed class FinanzasController(
    ListarCuentasHandler listarCuentas,
    ListarMovimientosDeDineroHandler listarMovimientos,
    ObtenerResumenFinancieroHandler obtenerResumen,
    ExportarMovimientosHandler exportarMovimientos,
    ObtenerVentasDelPeriodoHandler obtenerVentasDelPeriodo,
    ObtenerVentasDelDiaHandler obtenerVentasDelDia) : ControllerBase
{
    /// <summary>Cuentas de dinero del local (Efectivo, Banco, Mercado Pago, etc.) con su saldo.</summary>
    [HttpGet("cuentas")]
    public async Task<ActionResult<IReadOnlyList<CuentaDeDineroDto>>> Cuentas(CancellationToken ct) =>
        Ok(await listarCuentas.HandleAsync(ct));

    /// <summary>
    /// Movimientos de dinero, paginados (por defecto el más nuevo primero). Filtros opcionales: <c>cuentaId</c>,
    /// <c>origen</c> (reparacion, sena, venta_celular, mostrador, pedido_web, compra, gasto, retiro, transferencia,
    /// cierre, efectivo_inicial, compra_celular, arreglo_celular), <c>desde</c> y <c>hasta</c> (días <c>yyyy-MM-dd</c> de Argentina, inclusive). Orden: <c>sortBy</c>
    /// fecha|monto, <c>sortDirection</c> asc|desc. 400 <c>origen_invalido</c>, <c>rango_invalido</c> u <c>orden_invalido</c>.
    /// </summary>
    [HttpGet("movimientos")]
    public async Task<ActionResult<PaginaDeMovimientosDto>> Movimientos(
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
    /// ganancia neta, lo vendido sin costo cargado (que queda aparte), retiros, ajustes de caja, flujo y saldo por cuenta, serie
    /// diaria y advertencias de costos faltantes.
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
    /// Sección Ventas: vendido, costo, ganancia y serie por día de lo vendido en el local (mostrador y celulares) y por la
    /// web (pedidos entregados), sin reparaciones ni anuladas. Los renglones sin costo van aparte en <c>sinCosto</c>.
    /// <c>canal</c>: todas (por defecto), locales o web. 400 <c>canal_invalido</c> y los mismos del rango del resumen.
    /// </summary>
    [HttpGet("ventas")]
    public async Task<ActionResult<VentasDelPeriodoDto>> Ventas(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, [FromQuery] string? canal, CancellationToken ct)
    {
        var resultado = await obtenerVentasDelPeriodo.HandleAsync(new ObtenerVentasDelPeriodoQuery(desde, hasta, canal), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Las ventas de un día (<c>fecha</c>, <c>yyyy-MM-dd</c> de Argentina, obligatoria) en orden de hora, con lo ganado antes
    /// y después de cada una dentro del <c>canal</c> pedido. 400 <c>canal_invalido</c>, <c>rango_obligatorio</c> o
    /// <c>rango_invalido</c>.
    /// </summary>
    [HttpGet("ventas/dia")]
    public async Task<ActionResult<VentasDelDiaDto>> VentasDelDia(
        [FromQuery] DateOnly? fecha, [FromQuery] string? canal, CancellationToken ct)
    {
        var resultado = await obtenerVentasDelDia.HandleAsync(new ObtenerVentasDelDiaQuery(fecha, canal), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Exporta los movimientos del período (y de la cuenta, si se indica) a CSV para Excel (S34): UTF-8 con BOM, separador
    /// <c>;</c>, coma decimal, fechas <c>dd/MM/yyyy HH:mm</c> de Argentina; archivo
    /// <c>Punto iOS - plata del DD-MM-AAAA al DD-MM-AAAA.csv</c>. Mismos códigos 400 que el resumen.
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
