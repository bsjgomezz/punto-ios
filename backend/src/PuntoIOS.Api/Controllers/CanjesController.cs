using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Canjes;
using PuntoIOS.Application.Features.Canjes.Panel;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>Oferta del local: monto en pesos, nota opcional y plazo <c>yyyy-MM-dd</c> (día de Argentina, inclusive).</summary>
public sealed record OfertaCanjeRequest(decimal? Monto, string? Nota, string? PlazoHasta);

/// <summary>Cierre a mano: <c>Motivo</c> <c>concretada</c> o <c>sin_acuerdo</c> y nota opcional.</summary>
public sealed record CerrarCanjeRequest(string? Motivo, string? Nota);

/// <summary>
/// Sección "Canjes" del panel (plan canje). Ver la lista, la ficha (con el IMEI completo) y las imágenes:
/// <c>canjes.ver</c>; mandar ofertas y cerrar: <c>canjes.gestionar</c>. Todo queda auditado en la entidad <c>canje</c>.
/// </summary>
[ApiController]
[Route("api/v1/canjes")]
public sealed class CanjesController(
    ListarCanjesHandler listar,
    ObtenerCanjeHandler obtener,
    ObtenerImagenDeCanjeHandler obtenerImagen,
    OfertarCanjeHandler ofertar,
    CerrarCanjeHandler cerrar) : ControllerBase
{
    /// <summary>
    /// Solicitudes: primero las nuevas (la más vieja primero), después el resto por última actualización. <c>estado</c>:
    /// vacío = todas, <c>activas</c> (nueva, cotizada, aceptada y rechazada), <c>plazo_finalizado</c> o un estado (400
    /// <c>estado_invalido</c> si no existe). <c>q</c>: número, nombre, teléfono o IMEI.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.CanjesVer)]
    public async Task<ActionResult<PagedResult<SolicitudDeCanjePanelResumenDto>>> Listar(
        [FromQuery] string? estado,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        Responder(await listar.HandleAsync(new ListarCanjesQuery(estado, q, new PageRequest(page, pageSize)), ct));

    /// <summary>Ficha de la solicitud con el IMEI completo, las ofertas y el cliente. 404 <c>canje_inexistente</c>.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permisos.CanjesVer)]
    public async Task<ActionResult<SolicitudDeCanjePanelDto>> Obtener(Guid id, CancellationToken ct) =>
        Responder(await obtener.HandleAsync(id, ct));

    /// <summary>Una imagen de la solicitud (captura o foto), con su tipo de contenido. 404 <c>imagen_inexistente</c>.</summary>
    [HttpGet("{id:guid}/imagenes/{imagenId:guid}")]
    [Authorize(Policy = Permisos.CanjesVer)]
    public async Task<IActionResult> Imagen(Guid id, Guid imagenId, CancellationToken ct)
    {
        var resultado = await obtenerImagen.HandleAsync(id, imagenId, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
    }

    /// <summary>
    /// Manda una oferta (desde nueva, cotizada o rechazada): la solicitud queda cotizada. 400 <c>monto_invalido</c>,
    /// <c>nota_invalida</c> o <c>plazo_invalido</c>; 404 <c>canje_inexistente</c>; 409 <c>transicion_invalida</c>.
    /// </summary>
    [HttpPost("{id:guid}/ofertas")]
    [Authorize(Policy = Permisos.CanjesGestionar)]
    public async Task<ActionResult<SolicitudDeCanjePanelDto>> Ofertar(
        Guid id, OfertaCanjeRequest? request, CancellationToken ct) =>
        Responder(await ofertar.HandleAsync(
            new OfertarCanjeCommand(id, request?.Monto, request?.Nota, request?.PlazoHasta), ct));

    /// <summary>
    /// Cierra la solicitud (concretada o sin acuerdo) desde cualquier estado no final. 400 <c>motivo_invalido</c> o
    /// <c>nota_invalida</c>; 404 <c>canje_inexistente</c>; 409 <c>transicion_invalida</c>.
    /// </summary>
    [HttpPost("{id:guid}/cerrar")]
    [Authorize(Policy = Permisos.CanjesGestionar)]
    public async Task<ActionResult<SolicitudDeCanjePanelDto>> Cerrar(
        Guid id, CerrarCanjeRequest? request, CancellationToken ct) =>
        Responder(await cerrar.HandleAsync(new CerrarCanjeCommand(id, request?.Motivo, request?.Nota), ct));

    private ActionResult<T> Responder<T>(Resultado<T> resultado) =>
        resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
}
