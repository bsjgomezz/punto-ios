using System.Globalization;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Canjes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Application.Features.Canjes;

/// <summary>
/// Avisos internos del plan canje: una notificación a cada usuario activo con <see cref="Permiso"/> cuando un cliente pide
/// una cotización (<c>canje_nuevo</c>) y cuando acepta, rechaza o cancela (<c>canje_respondido</c>), con enlace a
/// <c>/canjes/{id}</c>. NO guarda: el caso de uso lo llama antes de su <c>GuardarCambiosAsync</c>, así el aviso se confirma
/// en la misma transacción que la solicitud.
/// </summary>
public sealed class NotificadorDeCanjes(INotificacionRepositorio notificaciones, IDestinatariosDeNotificaciones destinatarios)
{
    public const string Permiso = Permisos.CanjesGestionar;

    /// <summary>Ruta del frontend con la solicitud en el panel.</summary>
    public static string Enlace(Guid id) => $"/canjes/{id}";

    /// <summary>"Canje nuevo CAN-000001": quién ofrece qué equipo. Devuelve a cuántos usuarios avisó.</summary>
    public Task<int> SolicitudCreadaAsync(SolicitudDeCanje solicitud, DateTimeOffset ahora, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var texto = string.Create(
            CultureInfo.InvariantCulture,
            $"{solicitud.NombreCliente} ofrece su {solicitud.ModeloNombre} {solicitud.Almacenamiento} (batería {solicitud.PorcentajeBateria} %).");
        return AvisarAsync(solicitud, TiposDeNotificacion.CanjeNuevo, $"Canje nuevo {solicitud.Numero}", texto, ahora, ct);
    }

    /// <summary>
    /// El cliente aceptó o rechazó la oferta vigente, o canceló la solicitud (según su estado actual). Lanza
    /// <see cref="InvalidOperationException"/> desde otro estado. Devuelve a cuántos usuarios avisó.
    /// </summary>
    public Task<int> RespondidaAsync(SolicitudDeCanje solicitud, DateTimeOffset ahora, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var titulo = solicitud.Estado switch
        {
            EstadosDeCanje.Aceptada => $"Aceptaron la oferta del canje {solicitud.Numero}",
            EstadosDeCanje.Rechazada => $"Rechazaron la oferta del canje {solicitud.Numero}",
            EstadosDeCanje.Cancelada => $"Cancelaron el canje {solicitud.Numero}",
            _ => throw new InvalidOperationException("La solicitud no fue respondida ni cancelada."),
        };
        var texto = $"{solicitud.NombreCliente} · {solicitud.ModeloNombre} {solicitud.Almacenamiento}";
        return AvisarAsync(solicitud, TiposDeNotificacion.CanjeRespondido, titulo, texto, ahora, ct);
    }

    private async Task<int> AvisarAsync(
        SolicitudDeCanje solicitud, string tipo, string titulo, string texto, DateTimeOffset ahora, CancellationToken ct)
    {
        var ids = (await destinatarios.UsuariosConPermisoAsync(Permiso, ct)).Distinct().ToList();
        foreach (var id in ids)
        {
            notificaciones.Agregar(Notificacion.Crear(
                solicitud.LocalId, id, tipo, titulo, texto, Enlace(solicitud.Id), solicitud.Id, ahora));
        }

        return ids.Count;
    }
}
