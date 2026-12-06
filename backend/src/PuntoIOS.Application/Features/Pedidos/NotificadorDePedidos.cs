using System.Globalization;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>
/// Aviso interno <c>pedido_tienda</c> (S23.10): una notificación a cada usuario activo con <see cref="Permiso"/> cuando un
/// cliente hace un pedido, con enlace a <c>/pedidos/{id}</c>. NO guarda: el caso de uso lo llama antes de su
/// <c>GuardarCambiosAsync</c>, así el aviso se confirma en la misma transacción que el pedido.
/// </summary>
public sealed class NotificadorDePedidos(INotificacionRepositorio notificaciones, IDestinatariosDeNotificaciones destinatarios)
{
    public const string Permiso = Permisos.PedidosGestionar;

    /// <summary>Ruta del frontend con el detalle del pedido en el panel.</summary>
    public static string Enlace(Guid pedidoId) => $"/pedidos/{pedidoId}";

    /// <summary>Agrega los avisos y devuelve a cuántos usuarios avisó.</summary>
    public async Task<int> PedidoCreadoAsync(PedidoDeTienda pedido, DateTimeOffset ahora, CancellationToken ct)
    {
        var ids = (await destinatarios.UsuariosConPermisoAsync(Permiso, ct)).Distinct().ToList();
        var unidades = pedido.CantidadDeUnidades;
        var horas = (int)Math.Round((pedido.VenceEn - pedido.CreadoEn).TotalHours);
        var texto = string.Create(
            CultureInfo.InvariantCulture,
            $"{pedido.NombreCliente} pidió {unidades} {(unidades == 1 ? "unidad" : "unidades")} por {NotificadorDeReparaciones.Pesos(pedido.Total)} ({TiposDeEntrega.Nombre(pedido.Entrega)}). La reserva vence en {horas} horas si no se prepara.");
        foreach (var id in ids)
        {
            notificaciones.Agregar(Notificacion.Crear(
                pedido.LocalId,
                id,
                TiposDeNotificacion.PedidoTienda,
                $"Pedido nuevo {pedido.Numero}",
                texto,
                Enlace(pedido.Id),
                pedido.Id,
                ahora));
        }

        return ids.Count;
    }
}
