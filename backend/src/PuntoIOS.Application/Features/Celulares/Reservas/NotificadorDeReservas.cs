using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Application.Features.Celulares.Reservas;

/// <summary>
/// Aviso interno <c>reserva_vencida</c> (Fase 9, S25): una notificación a cada usuario activo con <see cref="Permiso"/>
/// cuando el vigilante vence una reserva, con enlace a <c>/celulares/{id}</c> para decidir la seña. NO guarda: el caso de
/// uso lo llama antes de su <c>GuardarCambiosAsync</c>, así el aviso se confirma en la misma transacción que el vencimiento.
/// </summary>
public sealed class NotificadorDeReservas(INotificacionRepositorio notificaciones, IDestinatariosDeNotificaciones destinatarios)
{
    public const string Permiso = Permisos.CelularesVender;

    /// <summary>Ruta del frontend con la ficha del celular en el panel.</summary>
    public static string Enlace(Guid celularId) => $"/celulares/{celularId}";

    /// <summary>
    /// "Venció la reserva del iPhone 13 128 GB de Ana Pérez: decidí qué hacer con la seña. El celular quedó fuera de la
    /// tienda".
    /// </summary>
    public static string Texto(CelularEnVenta celular, string nombreCliente) =>
        $"Venció la reserva del {celular.Modelo} {celular.Almacenamiento} de {nombreCliente}: decidí qué hacer con la seña. "
        + "El celular quedó fuera de la tienda";

    /// <summary>Agrega los avisos y devuelve a cuántos usuarios avisó.</summary>
    public async Task<int> ReservaVencidaAsync(
        CelularEnVenta celular, string nombreCliente, DateTimeOffset ahora, CancellationToken ct)
    {
        var ids = (await destinatarios.UsuariosConPermisoAsync(Permiso, ct)).Distinct().ToList();
        var texto = Texto(celular, nombreCliente);
        foreach (var id in ids)
        {
            notificaciones.Agregar(Notificacion.Crear(
                celular.LocalId,
                id,
                TiposDeNotificacion.ReservaVencida,
                "Reserva vencida",
                texto,
                Enlace(celular.Id),
                celular.Id,
                ahora));
        }

        return ids.Count;
    }
}
