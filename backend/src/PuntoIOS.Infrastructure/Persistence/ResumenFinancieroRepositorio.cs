using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Finanzas.Ventas;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Lecturas del resumen financiero (S33) y de la exportación del libro (S34). Todo pasa por el filtro global por local.
/// Qué se lee de cada origen y con qué costo: <c>docs/ADR/0002-reglas-de-ganancia-y-flujo.md</c>.
/// </summary>
internal sealed class ResumenFinancieroRepositorio(PuntoIosDbContext db) : IResumenFinancieroRepositorio
{
    private static readonly string[] OrigenesQueSeAnulan =
    [
        OrigenesDeMovimientoDeDinero.Gasto, OrigenesDeMovimientoDeDinero.Retiro, OrigenesDeMovimientoDeDinero.CompraCelular,
        OrigenesDeMovimientoDeDinero.ArregloCelular,
    ];

    public async Task<DatosDelResumen> ObtenerDatosAsync(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken ct)
    {
        var ventas = await ObtenerVentasAsync(desde, hasta, CalculadoraDeResumenFinanciero.Fuentes, conDetalle: false, ct);

        var movimientos = await db.MovimientosDeDinero.AsNoTracking()
            .Where(m => m.Fecha >= desde && m.Fecha < hasta)
            .OrderBy(m => m.Fecha).ThenBy(m => m.Id)
            .ToListAsync(ct);

        // Gastos, retiros y pagos de equipos del período dados vuelta: su contraasiento (ingreso con el mismo origen e id) puede
        // ser posterior.
        var egresosManuales = movimientos
            .Where(m => m.Tipo == TiposDeMovimientoDeDinero.Egreso && OrigenesQueSeAnulan.Contains(m.Origen))
            .Select(m => m.OrigenId)
            .ToList();
        var anulados = egresosManuales.Count == 0
            ? []
            : await db.MovimientosDeDinero.AsNoTracking()
                .Where(m => m.Tipo == TiposDeMovimientoDeDinero.Ingreso
                            && OrigenesQueSeAnulan.Contains(m.Origen)
                            && egresosManuales.Contains(m.OrigenId))
                .Select(m => m.OrigenId)
                .ToListAsync(ct);

        return new DatosDelResumen(ventas, movimientos, anulados.ToHashSet());
    }

    public async Task<IReadOnlyList<VentaDelPeriodo>> ObtenerVentasAsync(
        DateTimeOffset desde, DateTimeOffset hasta, IReadOnlyCollection<string> fuentes, bool conDetalle, CancellationToken ct)
    {
        var ventas = new List<VentaDelPeriodo>();
        foreach (var fuente in fuentes)
        {
            ventas.AddRange(fuente switch
            {
                OrigenesDeMovimientoDeDinero.Reparacion => await ReparacionesEntregadasAsync(desde, hasta, ct),
                OrigenesDeMovimientoDeDinero.VentaCelular => await CelularesVendidosAsync(desde, hasta, conDetalle, ct),
                OrigenesDeMovimientoDeDinero.Mostrador => await VentasDeMostradorAsync(desde, hasta, conDetalle, ct),
                OrigenesDeMovimientoDeDinero.PedidoWeb => await PedidosWebEntregadosAsync(desde, hasta, conDetalle, ct),
                _ => throw new ArgumentException($"Fuente de venta desconocida: {fuente}.", nameof(fuentes)),
            });
        }

        return ventas;
    }

    public async Task<IReadOnlyList<MovimientoDeDinero>> ListarMovimientosAsync(
        DateTimeOffset desde, DateTimeOffset hasta, Guid? cuentaId, CancellationToken ct)
    {
        var consulta = db.MovimientosDeDinero.AsNoTracking().Where(m => m.Fecha >= desde && m.Fecha < hasta);
        if (cuentaId is { } id)
        {
            consulta = consulta.Where(m => m.CuentaId == id);
        }

        return await consulta.OrderBy(m => m.Fecha).ThenBy(m => m.Id).ToListAsync(ct);
    }

    /// <summary>
    /// Reparaciones entregadas en el período: venta = monto cobrado (0 si no hubo cobro); costo = los repuestos del stock
    /// consumidos por la orden (movimientos <c>consumo_reparacion</c> con motivo "Orden N"), al costo unitario registrado
    /// en el movimiento (null si la variante no tenía costo) y sin importe, porque el cobro no se reparte por repuesto.
    /// </summary>
    private async Task<IEnumerable<VentaDelPeriodo>> ReparacionesEntregadasAsync(
        DateTimeOffset desde, DateTimeOffset hasta, CancellationToken ct)
    {
        var ordenes = await db.OrdenesReparacion.AsNoTracking()
            .Where(o => o.EntregadoEn >= desde && o.EntregadoEn < hasta)
            .Select(o => new { o.Numero, o.MontoCobrado, o.EntregadoEn })
            .ToListAsync(ct);
        if (ordenes.Count == 0)
        {
            return [];
        }

        var motivos = ordenes.Select(o => MotivoDeConsumo(o.Numero)).ToList();
        var consumos = (await db.MovimientosStock.AsNoTracking()
                .Where(m => m.Tipo == TiposDeMovimientoDeStock.ConsumoReparacion && m.Motivo != null && motivos.Contains(m.Motivo))
                .Select(m => new { m.Motivo, m.Cantidad, m.CostoUnitario })
                .ToListAsync(ct))
            .ToLookup(m => m.Motivo!, m => new LineaDeCosto(m.Cantidad, m.CostoUnitario, null), StringComparer.Ordinal);

        return ordenes.Select(o => new VentaDelPeriodo(
            OrigenesDeMovimientoDeDinero.Reparacion,
            o.EntregadoEn!.Value,
            o.MontoCobrado ?? 0m,
            false,
            consumos[MotivoDeConsumo(o.Numero)].ToList()));
    }

    /// <summary>Mismo texto que escribe el consumo de repuestos al terminar la reparación (S30a).</summary>
    private static string MotivoDeConsumo(long numero) => $"Orden {numero}";

    /// <summary>
    /// Celulares vendidos a mano: venta = precio final (incluye la seña aplicada); costo = costo total copiado al vender. Los
    /// que salieron de un pedido de la tienda o de una venta de mostrador se cuentan ahí, como su ingreso en el libro. Las
    /// anuladas no cuentan.
    /// </summary>
    private async Task<IEnumerable<VentaDelPeriodo>> CelularesVendidosAsync(
        DateTimeOffset desde, DateTimeOffset hasta, bool conDetalle, CancellationToken ct)
    {
        var vendidos = await db.VentasCelular.AsNoTracking()
            .Where(v => v.PedidoId == null && v.VentaMostradorId == null && v.AnuladaEn == null
                && v.VendidaEn >= desde && v.VendidaEn < hasta)
            .Select(v => new { v.Id, v.CelularId, v.VendidaEn, v.PrecioFinal, v.CostoTotalSnapshot })
            .ToListAsync(ct);
        var nombres = conDetalle ? await NombresDeCelularesAsync(vendidos.Select(v => v.CelularId).ToList(), ct) : null;
        return vendidos.Select(v => new VentaDelPeriodo(
            OrigenesDeMovimientoDeDinero.VentaCelular,
            v.VendidaEn,
            v.PrecioFinal,
            false,
            [new LineaDeCosto(1, v.CostoTotalSnapshot, v.PrecioFinal)])
        {
            Detalle = nombres is null
                ? null
                : new DetalleDeVenta(v.Id, null, nombres[v.CelularId], v.CelularId)
                {
                    CelularesSinCosto = v.CostoTotalSnapshot is null ? [new CelularSinCosto(v.CelularId, nombres[v.CelularId])] : [],
                },
        });
    }

    /// <summary>Nombre comercial de cada celular, en una sola consulta y sin leer el IMEI.</summary>
    private async Task<Dictionary<Guid, string>> NombresDeCelularesAsync(List<Guid> ids, CancellationToken ct) =>
        ids.Count == 0
            ? []
            : (await db.CelularesEnVenta.AsNoTracking()
                    .Where(c => ids.Contains(c.Id))
                    .Select(c => new { c.Id, c.Marca, c.Modelo, c.Almacenamiento, c.Color })
                    .ToListAsync(ct))
                .ToDictionary(c => c.Id, c => CelularEnVenta.NombreComercialDe(c.Marca, c.Modelo, c.Almacenamiento, c.Color));

    /// <summary>
    /// Ventas de mostrador registradas en el período: venta = total; anulada si hoy está anulada. Costo = el costo unitario
    /// copiado en cada línea al vender (ADR-0002) más el costo total copiado en la venta de cada celular; una línea o un celular
    /// sin costo (null) queda aparte por su importe (<see cref="CuentaDeVenta"/>).
    /// </summary>
    private async Task<IEnumerable<VentaDelPeriodo>> VentasDeMostradorAsync(
        DateTimeOffset desde, DateTimeOffset hasta, bool conDetalle, CancellationToken ct)
    {
        var registradas = await db.VentasMostrador.AsNoTracking()
            .Where(v => v.RegistradaEn >= desde && v.RegistradaEn < hasta)
            .ToListAsync(ct);
        var conCelulares = registradas.Where(v => !v.EstaAnulada && v.Celulares.Any()).Select(v => v.Id).ToList();
        var costosDeCelulares = conCelulares.Count == 0
            ? []
            : await db.VentasCelular.AsNoTracking()
                .Where(v => v.AnuladaEn == null && v.VentaMostradorId != null && conCelulares.Contains(v.VentaMostradorId.Value))
                .Select(v => new { v.CelularId, v.VentaMostradorId, v.CostoTotalSnapshot })
                .ToDictionaryAsync(v => (v.VentaMostradorId!.Value, v.CelularId), v => v.CostoTotalSnapshot, ct);
        decimal? CostoDe(VentaDeMostrador venta, ItemDeVentaDeMostrador celular) =>
            costosDeCelulares.GetValueOrDefault((venta.Id, celular.CelularId!.Value));

        return registradas.Select(v => new VentaDelPeriodo(
            OrigenesDeMovimientoDeDinero.Mostrador,
            v.RegistradaEn,
            v.Total,
            v.EstaAnulada,
            v.Items.Select(i => new LineaDeCosto(i.Cantidad, i.EsCelular ? CostoDe(v, i) : i.CostoUnitario, i.Subtotal)).ToList())
        {
            Detalle = conDetalle
                ? new DetalleDeVenta(
                    v.Id,
                    v.Numero,
                    DescripcionDeVenta.De(
                        v.Celulares.Select(i => i.NombreCompleto), v.Accesorios.Select(i => (i.ProductoNombre, i.Cantidad))),
                    null)
                {
                    CelularesSinCosto = v.Celulares
                        .Where(i => CostoDe(v, i) is null)
                        .Select(i => new CelularSinCosto(i.CelularId!.Value, i.NombreCompleto))
                        .ToList(),
                }
                : null,
        });
    }

    /// <summary>
    /// Pedidos web entregados en el período: venta = monto cobrado al entregar (el ingreso <c>pedido_web</c> del libro) o,
    /// si se entregó antes de S31 y no tiene cobro registrado, el total del pedido. Costo = el costo unitario copiado en
    /// cada línea al entregar más el costo total copiado en la venta de cada celular del pedido (null = sin costo: queda
    /// aparte por su importe en el pedido, aunque se haya cobrado de más o de menos).
    /// </summary>
    private async Task<IEnumerable<VentaDelPeriodo>> PedidosWebEntregadosAsync(
        DateTimeOffset desde, DateTimeOffset hasta, bool conDetalle, CancellationToken ct)
    {
        var entregados = await db.PedidosTienda.AsNoTracking()
            .Where(p => p.Estado == EstadosDePedido.Entregado && p.EntregadoEn >= desde && p.EntregadoEn < hasta)
            .ToListAsync(ct);
        if (entregados.Count == 0)
        {
            return [];
        }

        var ids = entregados.Select(p => p.Id).ToList();
        var origenesDelCobro = entregados.Select(p => p.OrigenDelCobro).ToList();
        var cobros = await db.MovimientosDeDinero.AsNoTracking()
            .Where(m => m.Origen == OrigenesDeMovimientoDeDinero.PedidoWeb
                        && m.Tipo == TiposDeMovimientoDeDinero.Ingreso
                        && origenesDelCobro.Contains(m.OrigenId))
            .ToDictionaryAsync(m => m.OrigenId, m => m.Monto, ct);
        var celulares = (await db.VentasCelular.AsNoTracking()
                .Where(v => v.AnuladaEn == null && v.PedidoId != null && ids.Contains(v.PedidoId.Value))
                .Select(v => new { PedidoId = v.PedidoId!.Value, v.CelularId, v.PrecioFinal, v.CostoTotalSnapshot })
                .ToListAsync(ct))
            .ToLookup(v => v.PedidoId);
        return entregados.Select(p => new VentaDelPeriodo(
            OrigenesDeMovimientoDeDinero.PedidoWeb,
            p.EntregadoEn!.Value,
            cobros.TryGetValue(p.OrigenDelCobro, out var cobrado) ? cobrado : p.Total,
            false,
            p.Items.Select(i => new LineaDeCosto(i.Cantidad, i.CostoUnitario, i.Subtotal))
                .Concat(celulares[p.Id].Select(v => new LineaDeCosto(1, v.CostoTotalSnapshot, v.PrecioFinal)))
                .ToList())
        {
            Detalle = conDetalle
                ? new DetalleDeVenta(
                    p.Id,
                    p.Numero,
                    DescripcionDeVenta.De(p.Celulares.Select(NombreDe), p.Items.Select(i => (i.ProductoNombre, i.Cantidad))),
                    null)
                {
                    CelularesSinCosto = p.Celulares
                        .Where(c => celulares[p.Id].Any(v => v.CelularId == c.CelularId && v.CostoTotalSnapshot is null))
                        .Select(c => new CelularSinCosto(c.CelularId, NombreDe(c)))
                        .ToList(),
                }
                : null,
        });
    }

    private static string NombreDe(CelularDePedido c) =>
        CelularEnVenta.NombreComercialDe(c.Marca, c.Modelo, c.Almacenamiento, c.Color);
}
