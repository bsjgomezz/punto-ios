using System.Globalization;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>
/// Avisos internos <c>pedido_tienda</c> (S23.10) y <c>pago_informado</c>: una notificación a cada usuario activo con
/// <see cref="Permiso"/> cuando un cliente hace un pedido o sube el comprobante de su transferencia, con enlace a <c>/pedidos/{id}</c>. NO guarda: el caso de uso lo llama antes de su
/// <c>GuardarCambiosAsync</c>, así el aviso se confirma en la misma transacción que el cambio.
/// </summary>
public sealed class NotificadorDePedidos(INotificacionRepositorio notificaciones, IDestinatariosDeNotificaciones destinatarios)
{
    public const string Permiso = Permisos.PedidosGestionar;

    /// <summary>Ruta del frontend con el detalle del pedido en el panel.</summary>
    public static string Enlace(Guid pedidoId) => $"/pedidos/{pedidoId}";

    /// <summary>Agrega los avisos y devuelve a cuántos usuarios avisó.</summary>
    public Task<int> PedidoCreadoAsync(PedidoDeTienda pedido, DateTimeOffset ahora, CancellationToken ct)
    {
        var unidades = pedido.CantidadDeUnidades;
        var horas = (int)Math.Round((pedido.VenceEn - pedido.CreadoEn).TotalHours);
        var texto = string.Create(
            CultureInfo.InvariantCulture,
            $"{pedido.NombreCliente} pidió {unidades} {(unidades == 1 ? "unidad" : "unidades")} por {NotificadorDeReparaciones.Pesos(pedido.Total)} ({TiposDeEntrega.Nombre(pedido.Entrega)}). La reserva vence en {horas} horas si no se prepara.");
        return AvisarAsync(pedido, TiposDeNotificacion.PedidoTienda, $"Pedido nuevo {pedido.Numero}", texto, ahora, ct);
    }

    /// <summary>El cliente subió el comprobante de su transferencia: hay que revisarlo. Devuelve a cuántos usuarios avisó.</summary>
    public Task<int> PagoInformadoAsync(PedidoDeTienda pedido, DateTimeOffset ahora, CancellationToken ct) =>
        AvisarAsync(
            pedido,
            TiposDeNotificacion.PagoInformado,
            $"Pago informado del pedido {pedido.Numero}",
            $"{pedido.NombreCliente} subió el comprobante de {NotificadorDeReparaciones.Pesos(pedido.Total)}. Revisalo y confirmá el pago.",
            ahora,
            ct);

    private async Task<int> AvisarAsync(
        PedidoDeTienda pedido, string tipo, string titulo, string texto, DateTimeOffset ahora, CancellationToken ct)
    {
        var ids = (await destinatarios.UsuariosConPermisoAsync(Permiso, ct)).Distinct().ToList();
        foreach (var id in ids)
        {
            notificaciones.Agregar(Notificacion.Crear(
                pedido.LocalId,
                id,
                tipo,
                titulo,
                texto,
                Enlace(pedido.Id),
                pedido.Id,
                ahora));
        }

        return ids.Count;
    }
}
