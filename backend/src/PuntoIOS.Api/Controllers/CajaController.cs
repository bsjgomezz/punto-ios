using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas.Caja;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

public sealed record AbrirCajaRequest(decimal? EfectivoInicial);

/// <param name="CajaId">Opcional: la caja que se está viendo; si ya no es la abierta, 409 <c>caja_ya_cerrada</c>.</param>
public sealed record CerrarCajaRequest(Guid? CajaId, decimal? EfectivoContado, string? Nota);

/// <summary>Caja diaria del efectivo (F11): ver la del día, abrir, cerrar e historial. Exige <c>caja.operar</c>.</summary>
[ApiController]
[Route("api/v1/finanzas/caja")]
[Authorize(Policy = Permisos.CajaOperar)]
public sealed class CajaController(
    ObtenerCajaActualHandler obtener,
    AbrirCajaHandler abrir,
    CerrarCajaHandler cerrar,
    ListarCajasHandler listar) : ControllerBase
{
    /// <summary>
    /// La caja del día: <c>abierta</c> (false = no hay caja abierta: los cobros en efectivo igual se registran, sin caja),
    /// la caja con sus ingresos, egresos y esperado en vivo, sus movimientos (hasta 200, el más nuevo primero) y la
    /// sugerencia de efectivo inicial (lo contado en el último cierre).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<CajaActualDto>> Actual(CancellationToken ct) => Ok(await obtener.HandleAsync(ct));

    /// <summary>Abre la caja. 400 <c>efectivo_inicial_invalido</c>; 409 <c>caja_ya_abierta</c> o <c>cuenta_efectivo_inexistente</c>.</summary>
    [HttpPost("abrir")]
    public async Task<ActionResult<CajaDiariaDto>> Abrir([FromBody] AbrirCajaRequest request, CancellationToken ct)
    {
        var resultado = await abrir.HandleAsync(new AbrirCajaCommand(request.EfectivoInicial), ct);
        return resultado.EsExitoso ? StatusCode(StatusCodes.Status201Created, resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Cierra la caja abierta con lo contado. Si hay diferencia, nota obligatoria y queda el ajuste (sobrante = ingreso,
    /// faltante = egreso, categoría "Ajuste de caja"). 400 <c>efectivo_contado_invalido</c>, <c>nota_obligatoria</c>,
    /// <c>nota_invalida</c>; 409 <c>caja_no_abierta</c> o <c>caja_ya_cerrada</c>.
    /// </summary>
    [HttpPost("cerrar")]
    public async Task<ActionResult<CajaDiariaDto>> Cerrar([FromBody] CerrarCajaRequest request, CancellationToken ct)
    {
        var resultado = await cerrar.HandleAsync(new CerrarCajaCommand(request.CajaId, request.EfectivoContado, request.Nota), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Historial de cajas (abiertas y cerradas), paginado, la más nueva primero.</summary>
    [HttpGet("historial")]
    public async Task<ActionResult<PagedResult<CajaDiariaDto>>> Historial(
        [FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultPageSize, CancellationToken ct = default) =>
        Ok(await listar.HandleAsync(new PageRequest(page, pageSize), ct));
}
