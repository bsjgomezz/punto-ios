using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.CatalogoPublico;
using PuntoIOS.Application.Features.Canjes;
using PuntoIOS.Application.Features.Canjes.Modelos;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Datos públicos del plan canje: la lista fija de modelos de iPhone que se aceptan, con sus capacidades. Anónimo, con el
/// mismo límite por IP que el catálogo público (429 <c>demasiadas_consultas</c>).
/// </summary>
[ApiController]
[Route("api/v1/publico/canjes")]
[AllowAnonymous]
public sealed class CanjesPublicoController(ListarModelosDeIphoneHandler listarModelos) : ControllerBase
{
    /// <summary>La lista solo cambia con una versión nueva del sistema: se puede cachear una hora.</summary>
    private const string CacheDeModelos = "public, max-age=3600";

    /// <summary>Modelos del más nuevo al más viejo, cada uno con sus capacidades ("64 GB" … "2 TB").</summary>
    [HttpGet("modelos")]
    [EnableRateLimiting(LimitesDelCatalogoPublico.Consultas)]
    public ActionResult<IReadOnlyList<ModeloDeIphoneDto>> Modelos()
    {
        Response.Headers.CacheControl = CacheDeModelos;
        return Ok(listarModelos.Handle());
    }
}
