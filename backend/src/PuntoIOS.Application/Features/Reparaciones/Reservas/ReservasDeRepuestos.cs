using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.Reservas;

/// <summary>
/// Reservas de repuestos del stock para una reparación (S30a). Se comparte entre la aprobación (personal o portal), el
/// reenvío de una versión, el rechazo/no realizado/cancelado y la terminación.
/// <list type="bullet">
/// <item><see cref="AprobarAsync"/>: reserva lo que haya del stock de cada ítem con variante; si no alcanza, deja la
/// reserva marcada como faltante y avisa a Compras. La aprobación NO se rechaza por falta de stock.</item>
/// <item><see cref="LiberarAsync"/>: devuelve el stock reservado de todas las reservas abiertas de la orden.</item>
/// <item><see cref="ConsumirAsync"/>: al terminar, valida el stock físico de todas, libera las reservas y registra los
/// movimientos <c>consumo_reparacion</c>. Si a alguna le falta stock físico devuelve la lista y no toca nada.</item>
/// </list>
/// Las variantes se bloquean SIEMPRE en el mismo orden (por id, ver
/// <see cref="IProductoRepositorio.BloquearVariantesAsync"/>) y dentro de la transacción del bloqueo de la orden.
/// No guarda: quien llama lo hace dentro de su transacción.
/// </summary>
internal sealed class ReservasDeRepuestos(
    IOrdenReparacionRepositorio ordenes,
    IProductoRepositorio productos,
    NotificadorDeReparaciones notificador)
{
    /// <summary>Reserva lo que haya de cada ítem del stock de la versión aprobada (ver el resumen de la clase).</summary>
    public async Task AprobarAsync(
        OrdenReparacion orden, VersionDePresupuesto version, DateTimeOffset ahora, CancellationToken ct)
    {
        var items = version.Items.Where(i => i.VarianteId is not null).ToList();
        if (items.Count == 0)
        {
            return;
        }

        var variantes = await BloquearYCargarAsync(items.Select(i => i.VarianteId!.Value), ct);
        var faltantes = new List<string>();
        foreach (var item in items)
        {
            if (!variantes.TryGetValue(item.VarianteId!.Value, out var variante))
            {
                faltantes.Add($"{item.Descripcion} (el repuesto ya no existe)");
                continue;
            }

            var reservable = Math.Min(item.Cantidad, variante.Disponible);
            if (reservable > 0)
            {
                variante.Reservar(reservable);
            }

            var reserva = ReservaDeRepuesto.Crear(
                orden.LocalId,
                orden.Id,
                version.Id,
                variante.Id,
                variante.ProductoId,
                item.Descripcion,
                item.Cantidad,
                reservable,
                ahora);
            ordenes.AgregarReserva(reserva);
            if (reserva.Faltante)
            {
                faltantes.Add($"{item.Descripcion} (hay {reservable} de {item.Cantidad})");
            }
        }

        if (faltantes.Count > 0)
        {
            await notificador.RepuestoFaltanteAsync(orden, faltantes, ahora, ct);
        }
    }

    /// <summary>Libera todas las reservas abiertas de la orden (rechazo, no realizado, cancelado, versión reemplazada).</summary>
    public static async Task LiberarAsync(
        IOrdenReparacionRepositorio ordenes,
        IProductoRepositorio productos,
        OrdenReparacion orden,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        var reservas = await ordenes.ListarReservasReservadasAsync(orden.Id, ct);
        if (reservas.Count == 0)
        {
            return;
        }

        var variantes = await BloquearYCargarAsync(productos, reservas.Select(r => r.VarianteId), ct);
        foreach (var reserva in reservas)
        {
            if (reserva.CantidadReservada > 0 && variantes.TryGetValue(reserva.VarianteId, out var variante))
            {
                variante.LiberarReserva(reserva.CantidadReservada);
            }

            reserva.Liberar(ahora);
        }
    }

    /// <summary>
    /// Consume las reservas abiertas de la orden: libera el stock apartado y registra un movimiento
    /// <c>consumo_reparacion</c> por la cantidad completa de cada reserva, con el costo promedio del momento. Valida
    /// todas antes de tocar nada; si alguna no tiene stock físico suficiente, devuelve qué falta y no modifica nada.
    /// </summary>
    public async Task<IReadOnlyList<string>> ConsumirAsync(
        OrdenReparacion orden, Guid? usuarioId, DateTimeOffset ahora, CancellationToken ct)
    {
        var reservas = await ordenes.ListarReservasReservadasAsync(orden.Id, ct);
        if (reservas.Count == 0)
        {
            return [];
        }

        var variantes = await BloquearYCargarAsync(reservas.Select(r => r.VarianteId), ct);
        var faltantes = new List<string>();

        // Se valida por variante, sumando todas las reservas de la orden sobre el mismo repuesto: dos ítems de la misma
        // pantalla no pueden pasar cada uno por su lado si juntos superan el stock.
        foreach (var grupo in reservas.GroupBy(r => r.VarianteId))
        {
            var descripcion = grupo.First().Descripcion;
            if (!variantes.TryGetValue(grupo.Key, out var variante))
            {
                faltantes.Add($"{descripcion} (el repuesto ya no existe)");
                continue;
            }

            // El movimiento descuenta la cantidad completa. Al liberar estas reservas, el stock reservado que queda es
            // el de otras reparaciones/pedidos: el físico tiene que alcanzar para lo que no se reservó.
            var cantidad = grupo.Sum(r => (long)r.Cantidad);
            var resultante = variante.StockActual - cantidad;
            var reservadoAjeno = variante.StockReservado - grupo.Sum(r => (long)r.CantidadReservada);
            if (resultante < 0 || resultante < reservadoAjeno)
            {
                faltantes.Add($"{descripcion} (hay {variante.StockActual} de {cantidad})");
            }
        }

        if (faltantes.Count > 0)
        {
            return faltantes;
        }

        var motivo = $"Orden {orden.Numero}";
        foreach (var reserva in reservas)
        {
            var variante = variantes[reserva.VarianteId];
            if (reserva.CantidadReservada > 0)
            {
                variante.LiberarReserva(reserva.CantidadReservada);
            }

            var registrado = variante.RegistrarMovimiento(
                TiposDeMovimientoDeStock.ConsumoReparacion,
                reserva.Cantidad,
                motivo,
                variante.Costo,
                usuarioId,
                ahora);
            productos.AgregarMovimiento(registrado.Movimiento);
            reserva.Consumir(ahora);
        }

        return [];
    }

    /// <summary>Bloquea las variantes (en orden por id) y las devuelve por id.</summary>
    private Task<Dictionary<Guid, VarianteDeProducto>> BloquearYCargarAsync(
        IEnumerable<Guid> varianteIds, CancellationToken ct) =>
        BloquearYCargarAsync(productos, varianteIds, ct);

    private static async Task<Dictionary<Guid, VarianteDeProducto>> BloquearYCargarAsync(
        IProductoRepositorio productos, IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        var ids = varianteIds.Distinct().ToList();
        await productos.BloquearVariantesAsync(ids, ct);
        return (await productos.ObtenerVariantesPorIdsAsync(ids, ct)).ToDictionary(v => v.Id);
    }
}
