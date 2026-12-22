using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>
/// Pasos comunes de los casos de uso que cambian un pedido ya bloqueado: bloquear sus variantes (siempre ordenadas por
/// id), liberar la reserva, cancelar y auditar. Nada de esto guarda: lo hace el caso de uso al final.
/// </summary>
internal static class ReservasDePedido
{
    /// <summary>Bloquea las variantes de los ítems (ordenadas por id) y las lee ya bloqueadas.</summary>
    public static async Task<IReadOnlyDictionary<Guid, VarianteEnVenta>> BloquearVariantesAsync(
        IPedidoRepositorio pedidos, PedidoDeTienda pedido, CancellationToken ct)
    {
        var ids = pedido.Items.Select(i => i.VarianteId).Distinct().ToList();
        await pedidos.BloquearVariantesAsync(ids, ct);
        return await pedidos.ObtenerVariantesAsync(ids, ct);
    }

    /// <summary>
    /// Libera lo que reservó cada ítem. Defensivo: nunca libera más de lo que la variante tiene reservado, así un dato
    /// inconsistente no deja el pedido trabado para siempre.
    /// </summary>
    public static void Liberar(PedidoDeTienda pedido, IReadOnlyDictionary<Guid, VarianteEnVenta> variantes)
    {
        foreach (var item in pedido.Items)
        {
            if (!variantes.TryGetValue(item.VarianteId, out var enVenta))
            {
                continue;
            }

            var cantidad = Math.Min(item.Cantidad, enVenta.Variante.StockReservado);
            if (cantidad > 0)
            {
                enVenta.Variante.LiberarReserva(cantidad);
            }
        }
    }

    /// <summary>
    /// Cancela un pedido ya bloqueado (el caso de uso validó la transición y el motivo): bloquea sus variantes, libera la
    /// reserva, lo cancela y lo audita con <paramref name="accion"/> (<c>cancelado</c> o <c>vencido</c>).
    /// </summary>
    public static async Task CancelarAsync(
        IPedidoRepositorio pedidos,
        IAuditoriaRepositorio auditoria,
        PedidoDeTienda pedido,
        string origen,
        string? motivo,
        Guid? usuarioId,
        string accion,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        var (anterior, pagoAnterior) = (pedido.Estado, pedido.EstadoDePago);
        var variantes = await BloquearVariantesAsync(pedidos, pedido, ct);
        Liberar(pedido, variantes);
        if (origen == OrigenesDeCancelacion.Vencimiento)
        {
            pedido.Vencer(ahora);
        }
        else
        {
            pedido.Cancelar(origen, motivo, usuarioId, ahora);
        }

        auditoria.Agregar(Auditar(pedido, accion, anterior, pagoAnterior, usuarioId, ahora));
    }

    /// <summary>
    /// Registro de auditoría del cambio de estado, con el del pago si también cambió; con la cancelación suma quién canceló y
    /// el motivo.
    /// </summary>
    public static RegistroAuditoria Auditar(
        PedidoDeTienda pedido, string accion, string estadoAnterior, string pagoAnterior, Guid? usuarioId, DateTimeOffset ahora)
    {
        var cambios = new List<CambioDeCampo> { new("estado", estadoAnterior, pedido.Estado) };
        if (pedido.EstadoDePago != pagoAnterior)
        {
            cambios.Add(new CambioDeCampo("estado_de_pago", pagoAnterior, pedido.EstadoDePago));
        }

        if (pedido.Estado == EstadosDePedido.Cancelado)
        {
            cambios.Add(new CambioDeCampo("cancelado_por", null, pedido.CanceladoPor));
            if (pedido.MotivoCancelacion is not null)
            {
                cambios.Add(new CambioDeCampo("motivo", null, pedido.MotivoCancelacion));
            }
        }

        return RegistroAuditoria.Registrar(
            pedido.LocalId, EntidadesAuditadas.Pedido, pedido.Id, accion, usuarioId, ahora, cambios);
    }
}
