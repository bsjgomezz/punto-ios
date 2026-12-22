using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.Celulares.Reservas;

/// <summary>
/// Vence las reservas activas cuyo vencimiento ya pasó (Fase 9, S25); lo llama el vigilante cada 5 minutos. Cada reserva
/// va en su propia transacción, con el celular y después la reserva bloqueados, y se vuelve a mirar ya bloqueada: si
/// mientras tanto se vendió, se canceló o se extendió, no se toca. La reserva queda vencida con la seña por decidir, el
/// celular queda oculto (si seguía reservado) hasta que se vuelva a publicar, se audita <c>reserva_vencida</c> (sin usuario) y se avisa
/// <c>reserva_vencida</c> a quienes tienen celulares.vender.
/// </summary>
public sealed class VencerReservasHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    NotificadorDeReservas notificador,
    TimeProvider reloj)
{
    /// <summary>Tope de reservas por corrida (el vigilante vuelve a pasar en el próximo intervalo).</summary>
    public const int LimitePorCorrida = 200;

    /// <summary>Devuelve cuántas reservas venció en esta corrida.</summary>
    public async Task<int> HandleAsync(CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var candidatas = await celulares.ListarReservasVencidasAsync(ahora, LimitePorCorrida, ct);
        var vencidas = 0;
        foreach (var candidata in candidatas)
        {
            var vencio = await celulares.EjecutarConCelularBloqueadoAsync(candidata.CelularId, async token =>
            {
                await celulares.BloquearReservaAsync(candidata.ReservaId, token);
                var reserva = await celulares.ObtenerReservaAsync(candidata.ReservaId, token);
                if (reserva is null || !reserva.Vencida(ahora))
                {
                    return false;
                }

                var celular = await celulares.ObtenerPorIdAsync(reserva.CelularId, token);
                if (celular is null)
                {
                    return false;
                }

                var estadoAnterior = celular.Estado;
                reserva.Vencer(celular, ahora);
                auditoria.Agregar(AuditoriaDeReservas.Finalizada(
                    celular, reserva, AccionesAuditadas.ReservaVencida, estadoAnterior, null, ahora));
                var clientes = await celulares.ObtenerClientesAsync([reserva.ClienteId], token);
                var nombre = clientes.TryGetValue(reserva.ClienteId, out var cliente) ? cliente.Nombre : "un cliente";
                await notificador.ReservaVencidaAsync(celular, nombre, ahora, token);
                await celulares.GuardarCambiosAsync(token);
                return true;
            }, ct);

            if (vencio)
            {
                vencidas++;
            }
        }

        return vencidas;
    }
}
