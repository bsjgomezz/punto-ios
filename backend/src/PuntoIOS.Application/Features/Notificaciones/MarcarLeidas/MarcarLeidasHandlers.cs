using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Notificaciones.Puertos;

namespace PuntoIOS.Application.Features.Notificaciones.MarcarLeidas;

/// <summary>Precisión con que se guarda la hora (la de PostgreSQL: microsegundos).</summary>
internal static class HoraDeLectura
{
    private const long TicksPorMicrosegundo = TimeSpan.TicksPerMillisecond / 1000;

    /// <summary>
    /// Truncada a microsegundos: así la notificación que devuelve esta misma solicitud (armada con la entidad en memoria) es
    /// idéntica a la que devuelven después el listado y las repeticiones idempotentes (leídas de la base).
    /// </summary>
    public static DateTimeOffset Truncar(DateTimeOffset hora) => hora.AddTicks(-(hora.Ticks % TicksPorMicrosegundo));
}

/// <summary>
/// Marca como leída una notificación del usuario actual. Idempotente: si ya estaba leída devuelve 200 con la hora de la
/// primera lectura. Una notificación ajena responde exactamente lo mismo que una inexistente (404
/// <c>notificacion_inexistente</c>): no se puede averiguar qué ids existen.
/// </summary>
public sealed class MarcarNotificacionLeidaHandler(
    INotificacionRepositorio notificaciones, ICurrentUserAccessor usuarioActual, TimeProvider reloj)
{
    public const string NotificacionInexistente = "notificacion_inexistente";

    /// <summary>Misma instancia para la ajena y la inexistente.</summary>
    private static readonly Error ErrorInexistente =
        new(TipoError.NoEncontrado, NotificacionInexistente, "La notificación no existe.");

    public async Task<Resultado<NotificacionDto>> HandleAsync(Guid id, CancellationToken ct)
    {
        if (usuarioActual.GetCurrentUser()?.UsuarioId is not { } usuarioId)
        {
            return Resultado<NotificacionDto>.Falla(ErrorInexistente);
        }

        var notificacion = await notificaciones.ObtenerDelUsuarioAsync(id, usuarioId, ct);
        if (notificacion is null)
        {
            return Resultado<NotificacionDto>.Falla(ErrorInexistente);
        }

        if (notificacion.LeidaEn is null)
        {
            notificacion.MarcarLeida(HoraDeLectura.Truncar(reloj.GetUtcNow()));
            await notificaciones.GuardarCambiosAsync(ct);
        }

        return Resultado<NotificacionDto>.Ok(NotificacionDto.Desde(notificacion));
    }
}

/// <summary>Marca como leídas todas las no leídas del usuario actual y devuelve cuántas marcó (0 si no había ninguna).</summary>
public sealed class MarcarTodasLeidasHandler(
    INotificacionRepositorio notificaciones, ICurrentUserAccessor usuarioActual, TimeProvider reloj)
{
    public async Task<NotificacionesMarcadasDto> HandleAsync(CancellationToken ct) =>
        new(usuarioActual.GetCurrentUser()?.UsuarioId is { } usuarioId
            ? await notificaciones.MarcarTodasLeidasAsync(usuarioId, HoraDeLectura.Truncar(reloj.GetUtcNow()), ct)
            : 0);
}
