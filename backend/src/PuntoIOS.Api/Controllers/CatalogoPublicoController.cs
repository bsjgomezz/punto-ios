using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.CatalogoPublico;
using PuntoIOS.Application.Features.CatalogoPublico;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Catálogo público de celulares (S23): anónimo, solo equipos disponibles o reservados del local, con un DTO propio
/// (<see cref="CelularPublicoDto"/>) que nunca lleva IMEI, costos ni datos internos. Límite por IP: ver
/// <see cref="CatalogoPublicoOptions"/> (429 <c>demasiadas_consultas</c> con Retry-After).
/// </summary>
[ApiController]
[Route("api/v1/publico/celulares")]
[AllowAnonymous]
public sealed class CatalogoPublicoController(
    ListarCatalogoPublicoHandler listar,
    ObtenerCelularPublicoHandler obtener,
    ObtenerFotoPublicaHandler obtenerFoto)
    : ControllerBase
{
    /// <summary>Datos públicos: una caché compartida breve alcanza para aliviar al servidor sin mostrar estados viejos.</summary>
    private const string CacheDeDatos = "public, max-age=30";

    /// <summary>El archivo de una foto nunca cambia (una foto nueva tiene otro id).</summary>
    private const string CacheDeFotos = "public, max-age=3600";

    /// <summary>Equipos disponibles (primero) y reservados, del más nuevo al más viejo dentro de cada grupo.</summary>
    [HttpGet]
    [EnableRateLimiting(LimitesDelCatalogoPublico.Consultas)]
    public async Task<ActionResult<IReadOnlyList<CelularPublicoDto>>> Listar(CancellationToken ct)
    {
        var resultado = await listar.HandleAsync(ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.CacheControl = CacheDeDatos;
        return Ok(resultado.Valor);
    }

    /// <summary>Ficha pública. 404 <c>equipo_no_disponible</c> si no existe o no está disponible ni reservado.</summary>
    [HttpGet("{id:guid}")]
    [EnableRateLimiting(LimitesDelCatalogoPublico.Consultas)]
    public async Task<ActionResult<CelularPublicoDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.CacheControl = CacheDeDatos;
        return Ok(resultado.Valor);
    }

    /// <summary>Foto de un equipo visible. 404 <c>foto_inexistente</c> si la foto o el equipo no están a la vista.</summary>
    [HttpGet("{id:guid}/fotos/{fotoId:guid}")]
    [EnableRateLimiting(LimitesDelCatalogoPublico.Fotos)]
    public async Task<IActionResult> Foto(Guid id, Guid fotoId, CancellationToken ct)
    {
        var resultado = await obtenerFoto.HandleAsync(id, fotoId, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = CacheDeFotos;
        return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
    }
}
