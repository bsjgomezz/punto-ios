using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos.Vencimiento;

/// <summary>
/// Cancela los pedidos pendientes cuya reserva venció (S23.10); lo llama el vigilante cada 5 minutos. Cada pedido va en
/// su propia transacción, con el pedido y después sus variantes bloqueados (ordenadas por id), y se vuelve a mirar ya
/// bloqueado: si mientras tanto alguien lo preparó, lo entregó o lo canceló, no se toca. Libera la reserva, lo cancela
/// con <c>canceladoPor = "vencimiento"</c> y el motivo "Venció la reserva", y lo audita como <c>vencido</c>. Un pedido
/// preparado nunca vence.
/// </summary>
public sealed class VencerPedidosHandler(IPedidoRepositorio pedidos, IAuditoriaRepositorio auditoria, TimeProvider reloj)
{
    /// <summary>Tope de pedidos por corrida (el vigilante vuelve a pasar en el próximo intervalo).</summary>
    public const int LimitePorCorrida = 200;

    /// <summary>Devuelve cuántos pedidos venció en esta corrida.</summary>
    public async Task<int> HandleAsync(CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var candidatos = await pedidos.ListarVencidosAsync(ahora, LimitePorCorrida, ct);
        var vencidos = 0;
        foreach (var id in candidatos)
        {
            var vencio = await pedidos.EjecutarEnTransaccionAsync(async token =>
            {
                await pedidos.BloquearPedidoAsync(id, token);
                var pedido = await pedidos.ObtenerPorIdAsync(id, token);
                if (pedido is null || !pedido.Vencido(ahora))
                {
                    return false;
                }

                await ReservasDePedido.CancelarAsync(
                    pedidos,
                    auditoria,
                    pedido,
                    OrigenesDeCancelacion.Vencimiento,
                    PedidoDeTienda.MotivoVencimiento,
                    null,
                    AccionesAuditadas.Vencido,
                    ahora,
                    token);
                await pedidos.GuardarCambiosAsync(token);
                return true;
            }, ct);

            if (vencio)
            {
                vencidos++;
            }
        }

        return vencidos;
    }
}
