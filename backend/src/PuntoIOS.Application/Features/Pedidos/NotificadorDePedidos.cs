using System.Globalization;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>
/// Avisos internos <c>pedido_tienda</c> (S23.10), <c>pago_informado</c>, <c>comprobante_sin_revisar</c> e <c>iphone_liberado</c>: una
/// notificación a cada usuario activo con <see cref="Permiso"/> cuando un cliente hace un pedido o sube el comprobante de su
/// transferencia, y cuando pasa el tiempo sin que nadie lo revise, con enlace a <c>/pedidos/{id}</c>. NO guarda: el caso de uso lo llama antes de su
/// <c>GuardarCambiosAsync</c>, así el aviso se confirma en la misma transacción que el cambio.
/// </summary>
public sealed class NotificadorDePedidos(INotificacionRepositorio notificaciones, IDestinatariosDeNotificaciones destinatarios)
{
    public const string Permiso = Permisos.PedidosGestionar;

    /// <summary>Argentina no cambia la hora.</summary>
    private static readonly TimeSpan HusoHorario = TimeSpan.FromHours(-3);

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

    /// <summary>
    /// Pasó el plazo y nadie revisó el comprobante. <paramref name="vuelveALaVentaDesde"/>: cuándo se dejan de apartar sus iPhones si
    /// sigue sin revisarse (null = no pasa). Devuelve a cuántos usuarios avisó.
    /// </summary>
    public Task<int> ComprobanteSinRevisarAsync(
        PedidoDeTienda pedido, DateTimeOffset? vuelveALaVentaDesde, DateTimeOffset ahora, CancellationToken ct)
    {
        var texto = $"{pedido.NombreCliente} subió el comprobante de {NotificadorDeReparaciones.Pesos(pedido.Total)} el {DiaYHora(pedido.Comprobantes[^1].SubidoEn)} y todavía nadie lo revisó. Confirmá o rechazá el pago.";
        if (vuelveALaVentaDesde is { } desde)
        {
            texto += pedido.Celulares.Count == 1
                ? $" Si nadie lo revisa, el iPhone vuelve a la venta desde el {DiaYHora(desde)}."
                : $" Si nadie lo revisa, los iPhones vuelven a la venta desde el {DiaYHora(desde)}.";
        }

        return AvisarAsync(
            pedido, TiposDeNotificacion.ComprobanteSinRevisar, $"Falta revisar el pago del pedido {pedido.Numero}", texto, ahora, ct);
    }

    /// <summary>Nadie revisó el comprobante y sus iPhones volvieron a la venta. Devuelve a cuántos usuarios avisó.</summary>
    public Task<int> IphoneLiberadoAsync(PedidoDeTienda pedido, DateTimeOffset ahora, CancellationToken ct)
    {
        var uno = pedido.Celulares.Count == 1;
        var cuales = string.Join(
            " y ", pedido.Celulares.Select(c => CelularEnVenta.NombreComercialDe(c.Marca, c.Modelo, c.Almacenamiento, c.Color)));
        return AvisarAsync(
            pedido,
            TiposDeNotificacion.IphoneLiberado,
            $"A revisar: {(uno ? "el iPhone" : "los iPhones")} del pedido {pedido.Numero} {(uno ? "volvió" : "volvieron")} a la venta",
            $"Nadie revisó el comprobante de {pedido.NombreCliente} por {NotificadorDeReparaciones.Pesos(pedido.Total)}, así que {(uno ? "dejó" : "dejaron")} de estar {(uno ? "apartado" : "apartados")}: {cuales}. Confirmá o rechazá el pago: si {(uno ? "sigue" : "siguen")} en venta, se {(uno ? "aparta" : "apartan")} de nuevo.",
            ahora,
            ct);
    }

    /// <summary>"26/12 a las 15:30", en hora de Argentina.</summary>
    private static string DiaYHora(DateTimeOffset fecha) =>
        fecha.ToOffset(HusoHorario).ToString("dd/MM 'a las' HH:mm", CultureInfo.InvariantCulture);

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
