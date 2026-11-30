using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.NotificarPlazosVencidos;

/// <summary>
/// Avisos internos de plazo de retiro vencido (S23.5). Todo el lote va en una transacción: se reclaman las órdenes con un
/// UPDATE condicional, se arman los avisos y se guarda junto. Dos vigilantes (o dos instancias) no pueden avisar dos veces
/// la misma orden: solo quien cambia <c>plazo_vencido_notificado_en</c> desde NULL se queda con ella.
/// </summary>
public sealed class NotificarPlazosVencidosHandler(
    IOrdenReparacionRepositorio ordenes,
    INotificacionRepositorio notificaciones,
    NotificadorDeReparaciones notificador,
    TimeProvider reloj)
{
    /// <summary>Tope de órdenes por corrida para no procesar un lote enorme de una vez (el vigilante vuelve a iterar).</summary>
    public const int LimitePorCorrida = 200;

    /// <summary>
    /// Devuelve cuántas órdenes se reclamaron (y por lo tanto avisaron) en esta corrida.
    /// </summary>
    public Task<int> HandleAsync(CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        // Vencido = ahora >= desde + 30 días, es decir desde <= ahora - 30 días (misma regla que PlazoDeRetiro.Vencido).
        var corte = ahora.AddDays(-PlazoDeRetiro.Dias);

        return ordenes.EjecutarEnTransaccionAsync(async transactionCt =>
        {
            var candidatas = await ordenes.ListarPlazosVencidosSinNotificarAsync(corte, LimitePorCorrida, transactionCt);
            if (candidatas.Count == 0)
            {
                return 0;
            }

            var reclamadas = await ordenes.ReclamarPlazosVencidosAsync(
                candidatas.Select(o => o.Id), corte, ahora, transactionCt);
            if (reclamadas.Count == 0)
            {
                return 0;
            }

            var ids = reclamadas.ToHashSet();
            await notificador.PlazosVencidosAsync(
                candidatas.Where(o => ids.Contains(o.Id)).ToList(), ahora, transactionCt);
            await notificaciones.GuardarCambiosAsync(transactionCt);
            return reclamadas.Count;
        }, ct);
    }
}
