using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Notificaciones.Puertos;

namespace PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones;

/// <summary>
/// Notificaciones del usuario actual, de la más nueva a la más vieja. Con <c>soloNoLeidas</c>, solo las que todavía no
/// leyó. Cada usuario ve SOLO las suyas (el destinatario sale de la sesión, nunca de la solicitud).
/// </summary>
public sealed class ListarNotificacionesHandler(INotificacionRepositorio notificaciones, ICurrentUserAccessor usuarioActual)
{
    /// <summary>Tope propio de este listado (más bajo que el general de <see cref="PageRequest.MaxPageSize"/>).</summary>
    public const int MaximoPorPagina = 50;

    public async Task<PagedResult<NotificacionDto>> HandleAsync(bool soloNoLeidas, PageRequest pagina, CancellationToken ct)
    {
        if (pagina.PageSize > MaximoPorPagina)
        {
            pagina = new PageRequest(pagina.Page, MaximoPorPagina);
        }

        // Sin usuario local no hay destinatario posible (la API ya lo impide con la política por defecto).
        if (usuarioActual.GetCurrentUser()?.UsuarioId is not { } usuarioId)
        {
            return new PagedResult<NotificacionDto>([], pagina.Page, pagina.PageSize, 0);
        }

        var resultado = await notificaciones.ListarAsync(usuarioId, soloNoLeidas, pagina, ct);
        return new PagedResult<NotificacionDto>(
            resultado.Items.Select(NotificacionDto.Desde).ToList(), resultado.Page, resultado.PageSize, resultado.TotalCount);
    }
}

/// <summary>Cuántas notificaciones sin leer tiene el usuario actual (para el contador del encabezado).</summary>
public sealed class ContarNotificacionesNoLeidasHandler(
    INotificacionRepositorio notificaciones, ICurrentUserAccessor usuarioActual)
{
    public async Task<NotificacionesNoLeidasDto> HandleAsync(CancellationToken ct) =>
        new(usuarioActual.GetCurrentUser()?.UsuarioId is { } usuarioId
            ? await notificaciones.ContarNoLeidasAsync(usuarioId, ct)
            : 0);
}
