using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares;

/// <summary>
/// Un celular reservado por un pedido de la tienda se entrega o se libera desde ese pedido: reservarlo, venderlo, cambiarle
/// el estado o editarlo a mano responde 409 <c>reservado_por_pedido</c>. El costo y los gastos se pueden seguir cargando.
/// </summary>
internal static class ReservadoPorPedido
{
    /// <summary>
    /// Null si no lo reservó un pedido. Se mira con el celular bloqueado y leído después de bloquearlo; el número del pedido
    /// se lee sin bloquearlo (el pedido se bloquea siempre antes que el celular, nunca al revés).
    /// </summary>
    public static async Task<Error?> ErrorAsync(ICelularRepositorio celulares, CelularEnVenta celular, CancellationToken ct)
    {
        if (celular.ReservadoPorPedidoId is not { } pedidoId)
        {
            return null;
        }

        var pedido = PedidoDelCelularDto.Desde(pedidoId, await celulares.ObtenerNumerosDePedidoAsync([pedidoId], ct))!;
        return ReservasYVentasErrores.DeUnPedido(pedido);
    }
}
