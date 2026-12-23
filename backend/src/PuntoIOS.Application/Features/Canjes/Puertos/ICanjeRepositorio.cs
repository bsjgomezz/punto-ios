using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.Application.Features.Canjes.Puertos;

/// <summary>
/// Filtros del listado del panel. <c>Estados</c>: solo esos códigos (null = todos). <c>SoloPlazoFinalizado</c>: solo las
/// cotizadas cuyo plazo vigente es anterior a <c>Hoy</c> (día de Argentina). <c>Texto</c>: cada palabra tiene que aparecer
/// (sin distinguir mayúsculas ni tildes) en el número, el nombre, el teléfono o el IMEI.
/// </summary>
public sealed record FiltroDeCanjes(IReadOnlyCollection<string>? Estados, bool SoloPlazoFinalizado, DateOnly Hoy, string? Texto);

/// <summary>
/// Puerto de persistencia de las solicitudes de canje (plan canje), del local actual (filtro global). Comparte la unidad de
/// trabajo con los demás repositorios (auditoría, notificaciones).
/// </summary>
public interface ICanjeRepositorio
{
    /// <summary>Próximo número de la secuencia de canjes (no se reutiliza aunque la operación falle).</summary>
    Task<long> ReservarNumeroAsync(CancellationToken ct);

    void Agregar(SolicitudDeCanje solicitud);

    Task<SolicitudDeCanje?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>La solicitud solo si es de esa cuenta: una ajena se ve igual que una inexistente (null).</summary>
    Task<SolicitudDeCanje?> ObtenerDeLaCuentaAsync(Guid id, Guid cuentaClienteId, CancellationToken ct);

    /// <summary>Solicitudes abiertas (nueva, cotizada o aceptada) de la cuenta.</summary>
    Task<int> ContarAbiertasAsync(Guid cuentaClienteId, CancellationToken ct);

    /// <summary>Cuándo creó la cuenta sus solicitudes desde <paramref name="desde"/> (en cualquier estado), de la más vieja a la más nueva.</summary>
    Task<IReadOnlyList<DateTimeOffset>> ListarCreadasDesdeAsync(Guid cuentaClienteId, DateTimeOffset desde, CancellationToken ct);

    /// <summary>Solicitudes de la cuenta, de la más nueva a la más vieja.</summary>
    Task<PagedResult<SolicitudDeCanje>> ListarDeLaCuentaAsync(Guid cuentaClienteId, PageRequest pagina, CancellationToken ct);

    /// <summary>
    /// Solicitudes del panel: primero las nuevas (la más vieja primero), después el resto por última actualización (la más
    /// reciente primero).
    /// </summary>
    Task<PagedResult<SolicitudDeCanje>> ListarAsync(FiltroDeCanjes filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>El total de <see cref="ListarAsync"/> con ese filtro, sin traer las solicitudes.</summary>
    Task<int> ContarAsync(FiltroDeCanjes filtro, CancellationToken ct);

    /// <summary>
    /// Ejecuta <paramref name="operacion"/> en una transacción, con el seguimiento de cambios limpio al empezar: lo leído
    /// antes deja de estar seguido. Lo que se guarde adentro se confirma junto al final.
    /// </summary>
    Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary>
    /// <c>SELECT … FOR UPDATE</c> sobre la cuenta de cliente (dentro de la transacción): las solicitudes nuevas de una misma
    /// cuenta se atienden de a una (tope de abiertas).
    /// </summary>
    Task BloquearCuentaAsync(Guid cuentaClienteId, CancellationToken ct);

    /// <summary><c>SELECT … FOR UPDATE</c> sobre la solicitud (dentro de la transacción).</summary>
    Task BloquearSolicitudAsync(Guid solicitudId, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}
