using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.CatalogoPublico;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Comentarios;
using PuntoIOS.Application.Features.Comentarios.Publicos;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Comentarios de los clientes en la página de inicio. Anónimo, con el mismo límite por IP que el catálogo público (429
/// <c>demasiadas_consultas</c>) y un DTO propio que solo lleva lo que se publica.
/// </summary>
[ApiController]
[Route("api/v1/publico/comentarios")]
[AllowAnonymous]
public sealed class ComentariosPublicosController(ListarComentariosPublicosHandler listar) : ControllerBase
{
    /// <summary>Breve: uno que borra el local deja de verse enseguida también para quien ya tenía la página en caché.</summary>
    private const string CacheDeDatos = "public, max-age=30";

    /// <summary>El más nuevo primero, hasta 12 por página.</summary>
    [HttpGet]
    [EnableRateLimiting(LimitesDelCatalogoPublico.Consultas)]
    public async Task<ActionResult<PagedResult<ComentarioPublicoDto>>> Listar(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = ListarComentariosPublicosHandler.MaximoPorPagina,
        CancellationToken ct = default)
    {
        var pagina = await listar.HandleAsync(page, pageSize, ct);
        Response.Headers.CacheControl = CacheDeDatos;
        return Ok(pagina);
    }
}
