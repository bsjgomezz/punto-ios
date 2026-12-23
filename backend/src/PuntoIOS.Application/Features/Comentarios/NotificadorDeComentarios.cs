using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Comentarios;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Application.Features.Comentarios;

/// <summary>
/// Aviso en la campanita a cada usuario activo que puede borrar comentarios: "Ana P. dejó un comentario". NO guarda: se
/// confirma en la misma transacción que el comentario.
/// </summary>
public sealed class NotificadorDeComentarios(INotificacionRepositorio notificaciones, IDestinatariosDeNotificaciones destinatarios)
{
    public const string Permiso = Permisos.ComentariosGestionar;

    /// <summary>Ruta del frontend con los comentarios en el panel.</summary>
    public const string Enlace = "/comentarios";

    public async Task ComentarioNuevoAsync(ComentarioDeCliente comentario, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comentario);
        var estrellas = comentario.Estrellas == 1 ? "1 estrella" : $"{comentario.Estrellas} estrellas";
        foreach (var id in (await destinatarios.UsuariosConPermisoAsync(Permiso, ct)).Distinct())
        {
            notificaciones.Agregar(Notificacion.Crear(
                comentario.LocalId,
                id,
                TiposDeNotificacion.ComentarioNuevo,
                $"{comentario.Nombre} dejó un comentario",
                $"{estrellas}: {comentario.Texto}",
                Enlace,
                comentario.Id,
                comentario.CreadoEn));
        }
    }
}
