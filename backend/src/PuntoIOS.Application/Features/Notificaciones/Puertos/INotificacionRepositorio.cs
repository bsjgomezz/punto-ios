using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Application.Features.Notificaciones.Puertos;

/// <summary>
/// Puerto de persistencia de notificaciones. Siempre opera sobre el local actual. Comparte la unidad de trabajo con los
/// demás repositorios: lo agregado con <see cref="Agregar"/> se guarda en el próximo <c>GuardarCambiosAsync</c> de
/// cualquiera de ellos (así el aviso se confirma en la misma transacción que la acción que lo origina).
/// </summary>
public interface INotificacionRepositorio
{
    void Agregar(Notificacion notificacion);

    /// <summary>Notificaciones del usuario, de la más nueva a la más vieja (desempate por id, también descendente).</summary>
    Task<PagedResult<Notificacion>> ListarAsync(Guid usuarioId, bool soloNoLeidas, PageRequest pagina, CancellationToken ct);

    Task<int> ContarNoLeidasAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>La notificación SOLO si es del usuario indicado: una ajena se ve igual que una inexistente (null).</summary>
    Task<Notificacion?> ObtenerDelUsuarioAsync(Guid id, Guid usuarioId, CancellationToken ct);

    /// <summary>
    /// Marca como leídas, con la hora indicada, todas las no leídas del usuario, directamente en la base (sin cargarlas) y
    /// en el momento (no espera a <see cref="GuardarCambiosAsync"/>). Devuelve cuántas marcó.
    /// </summary>
    Task<int> MarcarTodasLeidasAsync(Guid usuarioId, DateTimeOffset ahora, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}
