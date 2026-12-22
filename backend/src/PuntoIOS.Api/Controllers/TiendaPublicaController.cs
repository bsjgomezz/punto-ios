using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.CatalogoPublico;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Carrito;
using PuntoIOS.Application.Features.TiendaPublica;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Tienda pública de accesorios (S23.9): anónima, solo productos publicados con al menos una variante activa del local,
/// con DTOs propios (<see cref="ProductoPublicoResumenDto"/>, <see cref="ProductoPublicoDto"/>) que nunca llevan SKU,
/// costos, stock exacto, mínimos ni movimientos. Mismos límites por IP que el catálogo de celulares
/// (<see cref="CatalogoPublicoOptions"/>; 429 <c>demasiadas_consultas</c> con Retry-After).
/// </summary>
[ApiController]
[Route("api/v1/publico/accesorios")]
[AllowAnonymous]
public sealed class TiendaPublicaController(
    ListarTiendaPublicaHandler listar,
    ObtenerProductoPublicoHandler obtener,
    ObtenerFotoProductoPublicaHandler obtenerFoto,
    ListarModelosPublicosHandler modelos,
    ConsultarCarritoPublicoHandler carrito)
    : ControllerBase
{
    /// <summary>Datos públicos: una caché compartida breve alcanza para aliviar al servidor sin mostrar estados viejos.</summary>
    private const string CacheDeDatos = "public, max-age=30";

    /// <summary>El archivo de una foto nunca cambia (una foto nueva tiene otro id).</summary>
    private const string CacheDeFotos = "public, max-age=3600";

    /// <summary>
    /// Accesorios visibles, con stock primero y después por nombre (tope 300). <c>tipo</c>: solo ese tipo. <c>modelo</c>:
    /// los compatibles con ese modelo y los universales.
    /// </summary>
    [HttpGet]
    [EnableRateLimiting(LimitesDelCatalogoPublico.Consultas)]
    public async Task<ActionResult<IReadOnlyList<ProductoPublicoResumenDto>>> Listar(
        [FromQuery] string? tipo, [FromQuery] string? modelo, CancellationToken ct)
    {
        var resultado = await listar.HandleAsync(tipo, modelo, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.CacheControl = CacheDeDatos;
        return Ok(resultado.Valor);
    }

    /// <summary>Modelos compatibles distintos de los accesorios visibles, ordenados (para el filtro).</summary>
    [HttpGet("modelos")]
    [EnableRateLimiting(LimitesDelCatalogoPublico.Consultas)]
    public async Task<ActionResult<IReadOnlyList<string>>> Modelos(CancellationToken ct)
    {
        var resultado = await modelos.HandleAsync(ct);
        Response.Headers.CacheControl = CacheDeDatos;
        return Ok(resultado);
    }

    /// <summary>Ficha pública. 404 <c>producto_no_disponible</c> si no existe, es de otro local o no está visible.</summary>
    [HttpGet("{id:guid}")]
    [EnableRateLimiting(LimitesDelCatalogoPublico.Consultas)]
    public async Task<ActionResult<ProductoPublicoDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.CacheControl = CacheDeDatos;
        return Ok(resultado.Valor);
    }

    /// <summary>
    /// Carrito del navegador (S23.10): no guarda nada, devuelve los precios y los problemas actuales de cada variante
    /// (cantidades de 1 a 10) y de cada celular, hasta 20 líneas en total. Lo que no existe vuelve como
    /// <c>no_disponible</c>. Sin caché.
    /// </summary>
    [HttpPost("carrito")]
    [EnableRateLimiting(LimitesDelCatalogoPublico.Consultas)]
    public async Task<ActionResult<CarritoDto>> Carrito(CarritoRequest? request, CancellationToken ct)
    {
        var resultado = await carrito.HandleAsync(request?.ADominio(), request?.Celulares, ct);
        Response.Headers.CacheControl = "no-store";
        return Ok(resultado);
    }

    /// <summary>Foto de un accesorio visible. 404 <c>foto_inexistente</c> si la foto o el accesorio no están a la vista.</summary>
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
