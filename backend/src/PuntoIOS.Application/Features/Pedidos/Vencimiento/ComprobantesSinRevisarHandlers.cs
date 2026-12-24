using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos.Vencimiento;

/// <summary>
/// Le recuerda al local, una sola vez por comprobante, que hay uno sin revisar desde hace
/// <see cref="PedidosOptions.HorasParaRecordarComprobante"/> horas; lo llama el vigilante. Vale para cualquier pedido pendiente o
/// preparado, lleve iPhone o no. Cada pedido va en su propia transacción y se vuelve a mirar ya bloqueado: dos corridas a la vez no
/// repiten el aviso. Si no hay a quién avisar no lo anota: sin aviso no empieza a correr el plazo para liberar los iPhones.
/// </summary>
public sealed class RecordarComprobantesHandler(
    IPedidoRepositorio pedidos,
    IAuditoriaRepositorio auditoria,
    NotificadorDePedidos notificador,
    PedidosOptions opciones,
    TimeProvider reloj)
{
    /// <summary>Devuelve de cuántos pedidos avisó en esta corrida.</summary>
    public async Task<int> HandleAsync(CancellationToken ct)
    {
        var horas = Math.Max(1, opciones.HorasParaRecordarComprobante);
        var horasParaLiberar = Math.Max(1, opciones.HorasParaLiberarCelulares);
        var candidatos = await pedidos.ListarConComprobanteSinRecordarAsync(
            reloj.GetUtcNow().AddHours(-horas), VencerPedidosHandler.LimitePorCorrida, ct);
        var recordados = 0;
        foreach (var id in candidatos)
        {
            var aviso = await pedidos.EjecutarEnTransaccionAsync(async token =>
            {
                await pedidos.BloquearPedidoAsync(id, token);
                var pedido = await pedidos.ObtenerPorIdAsync(id, token);

                // La hora se toma con el pedido ya bloqueado: el plazo para liberar se cuenta desde este aviso.
                var ahora = reloj.GetUtcNow();
                if (pedido is null || !pedido.TocaRecordar(ahora, horas))
                {
                    return false;
                }

                DateTimeOffset? vuelveALaVentaDesde = pedido.Estado == EstadosDePedido.Pendiente && pedido.Celulares.Count > 0
                    ? ahora.AddHours(horasParaLiberar)
                    : null;
                if (await notificador.ComprobanteSinRevisarAsync(pedido, vuelveALaVentaDesde, ahora, token) == 0)
                {
                    return false;
                }

                pedido.AnotarRecordatorio(ahora);
                auditoria.Agregar(RegistroAuditoria.Registrar(
                    pedido.LocalId, EntidadesAuditadas.Pedido, pedido.Id, AccionesAuditadas.ComprobanteRecordado, null, ahora));
                await pedidos.GuardarCambiosAsync(token);
                return true;
            }, ct);

            if (aviso)
            {
                recordados++;
            }
        }

        return recordados;
    }
}

/// <summary>
/// Vuelve a poner en venta los iPhones de un pedido pendiente cuyo comprobante sigue sin revisar
/// <see cref="PedidosOptions.HorasParaLiberarCelulares"/> horas DESPUÉS del recordatorio; lo llama el vigilante. El pedido no se
/// cancela y sus accesorios siguen apartados: queda a revisar. Cada pedido va en su propia transacción, con el pedido y después sus
/// celulares bloqueados (por id), y se vuelve a mirar ya bloqueado: si mientras tanto alguien confirmó, rechazó o preparó, no se toca.
/// </summary>
public sealed class LiberarCelularesSinRevisarHandler(
    IPedidoRepositorio pedidos,
    IAuditoriaRepositorio auditoria,
    NotificadorDePedidos notificador,
    PedidosOptions opciones,
    TimeProvider reloj)
{
    /// <summary>Devuelve los iPhones de cuántos pedidos liberó en esta corrida.</summary>
    public async Task<int> HandleAsync(CancellationToken ct)
    {
        var horas = Math.Max(1, opciones.HorasParaLiberarCelulares);
        var candidatos = await pedidos.ListarConCelularesPorLiberarAsync(
            reloj.GetUtcNow().AddHours(-horas), VencerPedidosHandler.LimitePorCorrida, ct);
        var liberados = 0;
        foreach (var id in candidatos)
        {
            var libero = await pedidos.EjecutarEnTransaccionAsync(async token =>
            {
                await pedidos.BloquearPedidoAsync(id, token);
                var pedido = await pedidos.ObtenerPorIdAsync(id, token);
                var ahora = reloj.GetUtcNow();
                if (pedido is null || !pedido.TocaLiberarCelulares(ahora, horas))
                {
                    return false;
                }

                await ReservasDePedido.LiberarSinCancelarAsync(pedidos, auditoria, pedido, ahora, horas, token);
                await notificador.IphoneLiberadoAsync(pedido, ahora, token);
                await pedidos.GuardarCambiosAsync(token);
                return true;
            }, ct);

            if (libero)
            {
                liberados++;
            }
        }

        return liberados;
    }
}
