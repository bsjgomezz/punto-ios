using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.Authentication;
using PuntoIOS.Api.Canjes;
using PuntoIOS.Api.MiCuenta;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Canjes;
using PuntoIOS.Application.Features.Canjes.CrearSolicitud;
using PuntoIOS.Application.Features.Canjes.MisCanjes;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Campos de texto del formulario de canje. Todos texto a propósito: un valor mal escrito (p. ej. la batería "abc") llega
/// al caso de uso y responde su propio código en vez del 400 genérico del model binding.
/// <c>SinHistorialDePiezas</c>: <c>"true"</c> o <c>"false"</c>.
/// </summary>
public sealed class CrearCanjeForm
{
    public string? CelularInteresId { get; set; }

    public string? Modelo { get; set; }

    public string? Almacenamiento { get; set; }

    public string? PorcentajeBateria { get; set; }

    public string? Imei { get; set; }

    public string? SinHistorialDePiezas { get; set; }

    public string? Comentario { get; set; }
}

/// <summary>Número de la oferta que el cliente tenía en pantalla al aceptar o rechazar.</summary>
public sealed record ResponderOfertaRequest(int? OfertaNumero);

/// <summary>
/// Plan canje de la cuenta de cliente, en <c>/api/v1/mi-cuenta</c> como el resto de "Mi cuenta": política
/// <see cref="Politicas.SesionValida"/> y siempre sobre la cuenta del uid del token (sin cuenta de cliente, 404
/// <c>cuenta_inexistente</c>). Pedir una cotización tiene su propio límite por IP (sección <c>Canjes</c>); aceptar, rechazar
/// y cancelar comparten el de las escrituras de "Mi cuenta". Ambos responden 429 <c>demasiadas_consultas</c>.
/// </summary>
[ApiController]
[Authorize(Policy = Politicas.SesionValida)]
[Route("api/v1/mi-cuenta")]
public sealed class MiCuentaCanjesController(
    CrearSolicitudDeCanjeHandler crearSolicitud,
    ListarMisCanjesHandler listarCanjes,
    ObtenerMiCanjeHandler obtenerCanje,
    ObtenerImagenDeMiCanjeHandler obtenerImagen,
    ResponderOfertaDeCanjeHandler responderOferta,
    CancelarMiCanjeHandler cancelarCanje)
    : ControllerBase
{
    private const string CampoCaptura = "captura";
    private const string CampoFotos = "fotos";

    /// <summary>
    /// Pide la cotización (<c>multipart/form-data</c>): textos <c>celularInteresId</c>, <c>modelo</c>, <c>almacenamiento</c>,
    /// <c>porcentajeBateria</c>, <c>imei</c>, <c>sinHistorialDePiezas</c>, <c>comentario</c>; archivos <c>captura</c> (0–1)
    /// y <c>fotos</c> (0–6). 201 con la solicitud (IMEI completo: es del cliente). 400 <c>modelo_invalido</c>,
    /// <c>almacenamiento_invalido</c>, <c>bateria_invalida</c>, <c>imei_invalido</c>, <c>comentario_invalido</c>,
    /// <c>captura_requerida</c>, <c>demasiadas_fotos</c>, <c>imagen_muy_grande</c> / <c>formato_no_admitido</c> (con
    /// <c>campo</c>) o <c>celular_no_disponible</c>; 409 <c>perfil_incompleto</c> (con <c>campos</c>) o
    /// <c>demasiadas_solicitudes</c>.
    /// </summary>
    [HttpPost("canjes")]
    [EnableRateLimiting(LimitesDeCanjes.Solicitudes)]
    [EncabezadosDelPortal]
    [RequestSizeLimit(LimitesDeCanjes.MaximoDelFormulario)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimitesDeCanjes.MaximoDelFormulario)]
    public async Task<ActionResult<SolicitudDeCanjeDto>> Crear([FromForm] CrearCanjeForm? form, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var archivos = Request.HasFormContentType ? (await Request.ReadFormAsync(ct)).Files : null;
        var abiertos = new List<Stream>();
        try
        {
            ArchivoEntrante Abrir(IFormFile archivo)
            {
                var contenido = archivo.OpenReadStream();
                abiertos.Add(contenido);
                return new ArchivoEntrante(contenido, archivo.Length);
            }

            var captura = archivos?.GetFile(CampoCaptura) is { } archivoCaptura ? Abrir(archivoCaptura) : null;
            var fotos = (archivos?.GetFiles(CampoFotos) ?? []).Select(Abrir).ToList();
            var comando = new CrearSolicitudDeCanjeCommand(
                uid,
                form?.CelularInteresId,
                form?.Modelo,
                form?.Almacenamiento,
                form?.PorcentajeBateria,
                form?.Imei,
                string.Equals(form?.SinHistorialDePiezas?.Trim(), "true", StringComparison.OrdinalIgnoreCase),
                form?.Comentario,
                captura,
                fotos);

            var resultado = await crearSolicitud.HandleAsync(comando, ct);
            return resultado.EsExitoso
                ? CreatedAtAction(nameof(Canje), new { id = resultado.Valor!.Id }, resultado.Valor)
                : resultado.Error!.ToProblem();
        }
        finally
        {
            foreach (var contenido in abiertos)
            {
                await contenido.DisposeAsync();
            }
        }
    }

    /// <summary>"Mis canjes": las solicitudes de la cuenta, la más nueva primero.</summary>
    [HttpGet("canjes")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PagedResult<SolicitudDeCanjeResumenDto>>> Canjes(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await listarCanjes.HandleAsync(uid, new PageRequest(page, pageSize), ct));
    }

    /// <summary>Una solicitud de la cuenta, con el IMEI completo. 404 <c>canje_inexistente</c> si no existe o no es suya.</summary>
    [HttpGet("canjes/{id:guid}")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<SolicitudDeCanjeDto>> Canje(Guid id, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await obtenerCanje.HandleAsync(uid, id, ct));
    }

    /// <summary>
    /// Una imagen de la solicitud (captura o foto), con su tipo de contenido. 404 <c>imagen_inexistente</c> uniforme, también
    /// si la solicitud es ajena.
    /// </summary>
    [HttpGet("canjes/{id:guid}/imagenes/{imagenId:guid}")]
    public async Task<IActionResult> Imagen(Guid id, Guid imagenId, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await obtenerImagen.HandleAsync(uid, id, imagenId, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
    }

    /// <summary>
    /// Acepta la oferta vigente. 409 <c>transicion_invalida</c> (no está cotizada), <c>oferta_desactualizada</c>
    /// (<c>ofertaNumero</c> no es la vigente) o <c>plazo_finalizado</c>.
    /// </summary>
    [HttpPost("canjes/{id:guid}/aceptar")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    public Task<ActionResult<SolicitudDeCanjeDto>> Aceptar(Guid id, ResponderOfertaRequest? request, CancellationToken ct) =>
        ResponderOfertaAsync(id, request, acepta: true, ct);

    /// <summary>
    /// Rechaza la oferta vigente (aunque su plazo haya finalizado). 409 <c>transicion_invalida</c> u
    /// <c>oferta_desactualizada</c>.
    /// </summary>
    [HttpPost("canjes/{id:guid}/rechazar")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    public Task<ActionResult<SolicitudDeCanjeDto>> Rechazar(Guid id, ResponderOfertaRequest? request, CancellationToken ct) =>
        ResponderOfertaAsync(id, request, acepta: false, ct);

    /// <summary>Cancela una solicitud nueva o cotizada (si no, 409 <c>transicion_invalida</c>).</summary>
    [HttpPost("canjes/{id:guid}/cancelar")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    public async Task<ActionResult<SolicitudDeCanjeDto>> Cancelar(Guid id, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await cancelarCanje.HandleAsync(uid, id, ct));
    }

    private async Task<ActionResult<SolicitudDeCanjeDto>> ResponderOfertaAsync(
        Guid id, ResponderOfertaRequest? request, bool acepta, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await responderOferta.HandleAsync(
            new ResponderOfertaCommand(uid, id, request?.OfertaNumero, acepta), ct));
    }

    private string? Uid() => FirebaseClaims.Leer(User)?.Uid;

    private ActionResult<T> Responder<T>(Resultado<T> resultado) =>
        resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
}
