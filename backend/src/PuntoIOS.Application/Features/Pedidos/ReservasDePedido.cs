using System.Globalization;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>
/// Pasos comunes de los casos de uso que cambian lo que reserva un pedido: bloquear sus celulares y después sus variantes
/// (siempre en ese orden y cada grupo por id), reservar y liberar, cancelar y auditar. Nada de esto guarda: lo hace el caso
/// de uso al final.
/// </summary>
internal static class ReservasDePedido
{
    /// <summary>
    /// Bloquea los celulares (ordenados por id) y los lee ya bloqueados: antes del bloqueo otro pedido, una reserva o una
    /// venta a mano los puede cambiar. Siempre antes que las variantes.
    /// </summary>
    public static async Task<IReadOnlyDictionary<Guid, CelularEnTienda>> BloquearCelularesAsync(
        IPedidoRepositorio pedidos, IReadOnlyCollection<Guid> celularIds, CancellationToken ct)
    {
        await pedidos.BloquearCelularesAsync(celularIds, ct);
        return await pedidos.ObtenerCelularesAsync(celularIds, ct);
    }

    /// <summary>
    /// Reserva los celulares a nombre del pedido (el caso de uso ya los bloqueó y vio que se venden) y lo audita en cada
    /// uno: <c>reservado</c>, con el número del pedido y el precio congelado.
    /// </summary>
    public static void ReservarCelulares(
        IAuditoriaRepositorio auditoria,
        PedidoDeTienda pedido,
        IReadOnlyDictionary<Guid, CelularEnTienda> celulares,
        DateTimeOffset ahora)
    {
        foreach (var copia in pedido.Celulares)
        {
            ReservarCelular(auditoria, pedido, copia, celulares[copia.CelularId].Celular, null, ahora);
        }
    }

    private static void ReservarCelular(
        IAuditoriaRepositorio auditoria,
        PedidoDeTienda pedido,
        CelularDePedido copia,
        CelularEnVenta celular,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        var anterior = celular.Estado;
        celular.ReservarParaPedido(pedido.Id);
        auditoria.Agregar(AuditoriaDeReservas.Registrar(celular, AccionesAuditadas.Reservado, usuarioId, ahora,
        [
            new CambioDeCampo("pedido", null, pedido.Numero),
            new CambioDeCampo("precio_acordado", null, CelularEnVenta.FormatearMonto(copia.Precio)),
            new CambioDeCampo("estado", anterior, celular.Estado),
        ]));
    }

    /// <summary>
    /// Nadie revisó el comprobante: los iPhones de un pedido ya bloqueado (el caso de uso vio que le toca) vuelven a la tienda
    /// como en un vencimiento, y se audita en cada uno y en el pedido, sin usuario. El pedido y sus accesorios siguen igual.
    /// </summary>
    public static async Task LiberarSinCancelarAsync(
        IPedidoRepositorio pedidos,
        IAuditoriaRepositorio auditoria,
        PedidoDeTienda pedido,
        DateTimeOffset ahora,
        int horas,
        CancellationToken ct)
    {
        var celulares = await BloquearCelularesAsync(pedidos, pedido.Celulares.Select(c => c.CelularId).ToList(), ct);
        LiberarCelulares(auditoria, pedido, celulares, OrigenesDeCancelacion.Vencimiento, null, ahora);
        pedido.LiberarCelulares(ahora, horas);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            pedido.LocalId, EntidadesAuditadas.Pedido, pedido.Id, AccionesAuditadas.CelularesLiberados, null, ahora,
            [new CambioDeCampo("celulares_liberados", null, Entero(pedido.CelularesSinApartar.Count))]));
    }

    /// <summary>
    /// Se revisó el comprobante después de liberar los iPhones: aparta otra vez los que siguen en venta, al precio del pedido
    /// aunque la ficha haya cambiado. Los que ya no están (los reservó o compró otro, o se ocultaron) no se tocan y quedan en
    /// <see cref="PedidoDeTienda.CelularesSinApartar"/>. Va con el pedido ya bloqueado; devuelve lo que cambió, para la
    /// auditoría del pedido.
    /// </summary>
    public static async Task<IReadOnlyList<CambioDeCampo>> VolverAApartarAsync(
        IPedidoRepositorio pedidos,
        IAuditoriaRepositorio auditoria,
        PedidoDeTienda pedido,
        Guid? usuarioId,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        var celulares = await BloquearCelularesAsync(pedidos, pedido.CelularesSinApartar, ct);
        var apartados = new List<Guid>();
        foreach (var copia in pedido.Celulares.Where(c => pedido.CelularesSinApartar.Contains(c.CelularId)))
        {
            if (celulares.GetValueOrDefault(copia.CelularId) is { SeVende: true } enVenta)
            {
                ReservarCelular(auditoria, pedido, copia, enVenta.Celular, usuarioId, ahora);
                apartados.Add(copia.CelularId);
            }
        }

        pedido.VolverAApartar(apartados);
        return
        [
            new CambioDeCampo("celulares_apartados", null, Entero(apartados.Count)),
            new CambioDeCampo("celulares_que_faltan", null, Entero(pedido.CelularesSinApartar.Count)),
        ];
    }

    private static string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);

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
    /// Libera los celulares que siguen reservados por este pedido: vuelven a la tienda, o quedan ocultos si lo canceló el
    /// local (puede haber algo que revisar antes de volver a publicarlos). Uno que ya es de otro pedido no se toca. Se audita
    /// en cada celular con las mismas acciones que una reserva con seña: de ahí sale que la venta se cayó.
    /// </summary>
    private static void LiberarCelulares(
        IAuditoriaRepositorio auditoria,
        PedidoDeTienda pedido,
        IReadOnlyDictionary<Guid, CelularEnTienda> celulares,
        string origen,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        var accion = origen == OrigenesDeCancelacion.Vencimiento
            ? AccionesAuditadas.ReservaVencida
            : AccionesAuditadas.ReservaCancelada;
        foreach (var celular in celulares.Values.Select(c => c.Celular))
        {
            var anterior = celular.Estado;
            if (celular.LiberarDePedido(pedido.Id, volverALaTienda: origen != OrigenesDeCancelacion.Local))
            {
                auditoria.Agregar(AuditoriaDeReservas.Registrar(celular, accion, usuarioId, ahora,
                [
                    new CambioDeCampo("pedido", null, pedido.Numero),
                    new CambioDeCampo("estado", anterior, celular.Estado),
                ]));
            }
        }
    }

    /// <summary>
    /// Cancela un pedido ya bloqueado (el caso de uso validó la transición y el motivo): bloquea sus celulares y después sus
    /// variantes, libera lo reservado, lo cancela y lo audita con <paramref name="accion"/> (<c>cancelado</c> o
    /// <c>vencido</c>).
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
        var celulares = await BloquearCelularesAsync(pedidos, pedido.Celulares.Select(c => c.CelularId).ToList(), ct);
        var variantes = await BloquearVariantesAsync(pedidos, pedido, ct);
        LiberarCelulares(auditoria, pedido, celulares, origen, usuarioId, ahora);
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
