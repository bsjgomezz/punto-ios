using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas.Efectivo;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <param name="Contado">Cuánta plata hay en el cajón.</param>
/// <param name="Esperado">Lo que la pantalla mostró que tenía que haber.</param>
/// <param name="Nota">Opcional, hasta 300.</param>
public sealed record ContarEfectivoRequest(decimal? Contado, decimal? Esperado, string? Nota = null);

/// <summary>El efectivo del local: lo que tiene que haber en el cajón y las veces que se contó. Exige <c>caja.operar</c>.</summary>
[ApiController]
[Route("api/v1/finanzas/efectivo")]
[Authorize(Policy = Permisos.CajaOperar)]
public sealed class EfectivoController(
    ObtenerEfectivoHandler obtener,
    ContarEfectivoHandler contar,
    ListarConteosDeEfectivoHandler listar) : ControllerBase
{
    /// <summary>
    /// Lo que tiene que haber, el último conteo (o null) y lo que entró y salió después, con sus movimientos (hasta 200, el más
    /// nuevo primero). Siempre <c>ultimoConteo.contado + entro − salio = tieneQueHaber</c>.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<EfectivoDto>> Obtener(CancellationToken ct) => Ok(await obtener.HandleAsync(ct));

    /// <summary>
    /// Guarda un conteo y, si hay diferencia, su ajuste en el libro. 400 <c>efectivo_contado_invalido</c>, <c>nota_invalida</c>;
    /// 409 <c>cambio_el_efectivo</c> (con <c>tieneQueHaber</c>) o <c>cuenta_efectivo_inexistente</c>. El mismo envío repetido
    /// devuelve el conteo ya guardado.
    /// </summary>
    [HttpPost("conteos")]
    public async Task<ActionResult<ConteoDto>> Contar([FromBody] ContarEfectivoRequest request, CancellationToken ct)
    {
        var resultado = await contar.HandleAsync(new ContarEfectivoCommand(request.Contado, request.Esperado, request.Nota), ct);
        return resultado.EsExitoso ? StatusCode(StatusCodes.Status201Created, resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Los conteos, paginados, el más nuevo primero.</summary>
    [HttpGet("conteos")]
    public async Task<ActionResult<PagedResult<ConteoDto>>> Conteos(
        [FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultPageSize, CancellationToken ct = default) =>
        Ok(await listar.HandleAsync(new PageRequest(page, pageSize), ct));
}
