using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones;
using PuntoIOS.Application.Features.Notificaciones.MarcarLeidas;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Avisos internos del usuario actual. Basta con estar autenticado y registrado (la política por defecto, igual que
/// <c>/api/v1/me</c>): no hace falta ningún permiso, porque cada usuario solo ve y marca las suyas.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/notificaciones")]
public sealed class NotificacionesController(
    ListarNotificacionesHandler listar,
    ContarNotificacionesNoLeidasHandler contar,
    MarcarNotificacionLeidaHandler marcar,
    MarcarTodasLeidasHandler marcarTodas) : ControllerBase
{
    /// <summary>
    /// Notificaciones de la más nueva a la más vieja. Con <c>soloNoLeidas=true</c>, solo las no leídas.
    /// <c>pageSize</c> máximo 50.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<NotificacionDto>>> Listar(
        [FromQuery] bool soloNoLeidas = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        Ok(await listar.HandleAsync(soloNoLeidas, new PageRequest(page, pageSize), ct));

    /// <summary>Cantidad de no leídas: <c>{ "cantidad": n }</c>.</summary>
    [HttpGet("no-leidas")]
    public async Task<ActionResult<NotificacionesNoLeidasDto>> NoLeidas(CancellationToken ct) =>
        Ok(await contar.HandleAsync(ct));

    /// <summary>Marca una como leída (idempotente). Ajena o inexistente: 404 <c>notificacion_inexistente</c>.</summary>
    [HttpPost("{id:guid}/leida")]
    public async Task<ActionResult<NotificacionDto>> MarcarLeida(Guid id, CancellationToken ct)
    {
        var resultado = await marcar.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Marca todas las no leídas: <c>{ "marcadas": n }</c>.</summary>
    [HttpPost("leidas")]
    public async Task<ActionResult<NotificacionesMarcadasDto>> MarcarTodas(CancellationToken ct) =>
        Ok(await marcarTodas.HandleAsync(ct));
}
