using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Puertos;

/// <summary>
/// Un renglón de la venta: unidades, costo unitario registrado (null = no hay costo registrado) y su
/// <paramref name="Importe"/>, lo que vale el renglón entero en la venta (null = el cobro no se reparte por renglón: los
/// repuestos de una reparación).
/// </summary>
public sealed record LineaDeCosto(int Cantidad, decimal? CostoUnitario, decimal? Importe);

/// <summary>
/// Una venta del período tal como la guarda su origen (S33). <paramref name="Fuente"/> es el código de origen del libro
/// (<c>reparacion</c>, <c>venta_celular</c>, <c>mostrador</c>, <c>pedido_web</c>). <paramref name="Monto"/> es lo vendido
/// (monto cobrado, precio final o total). <paramref name="Anulada"/> solo aplica al mostrador. <paramref name="Costos"/>
/// son sus renglones con el costo de lo vendido (vacía = la venta no tiene costo de mercadería, p. ej. una reparación sin
/// repuestos del stock).
/// </summary>
public sealed record VentaDelPeriodo(
    string Fuente, DateTimeOffset Fecha, decimal Monto, bool Anulada, IReadOnlyList<LineaDeCosto> Costos)
{
    /// <summary>Qué venta es y qué se vendió; null si no se pidió (el resumen y los totales no lo necesitan).</summary>
    public DetalleDeVenta? Detalle { get; init; }
}

/// <summary>
/// Datos para mostrar una venta en la lista del día. <paramref name="Id"/>: el de la venta de mostrador, la venta de celular
/// o el pedido. <paramref name="Numero"/>: "V-000045" o "PED-000012", null en un celular. <paramref name="CelularId"/>: solo
/// en la venta de un celular. Nunca lleva IMEI, número de serie ni datos del cliente.
/// </summary>
public sealed record DetalleDeVenta(Guid Id, string? Numero, string Descripcion, Guid? CelularId)
{
    /// <summary>Los celulares de la venta que no tienen costo (vacío si no hay): el suyo, los del pedido o los de la venta de mostrador.</summary>
    public IReadOnlyList<CelularSinCosto> CelularesSinCosto { get; init; } = [];
}

/// <summary>Un celular vendido sin costo: el id de su ficha y el nombre comercial, sin IMEI ni montos.</summary>
public sealed record CelularSinCosto(Guid Id, string Nombre);

/// <summary>
/// Lo que el resumen necesita leer de la base para un período: las ventas de cada origen, los movimientos del libro del
/// período y los ids de los gastos, retiros y pagos de equipos dados vuelta (su contraasiento puede caer fuera del período).
/// </summary>
public sealed record DatosDelResumen(
    IReadOnlyList<VentaDelPeriodo> Ventas,
    IReadOnlyList<MovimientoDeDinero> Movimientos,
    IReadOnlySet<Guid> EgresosManualesAnulados);

/// <summary>Lecturas del resumen financiero y de la exportación del libro (S33/S34), del local actual.</summary>
public interface IResumenFinancieroRepositorio
{
    /// <summary>Datos del resumen entre <paramref name="desde"/> (incluido) y <paramref name="hasta"/> (excluido), en UTC.</summary>
    Task<DatosDelResumen> ObtenerDatosAsync(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken ct);

    /// <summary>
    /// Solo las ventas de esas <paramref name="fuentes"/> (las mismas del resumen: una sola definición de venta y costo) entre
    /// <paramref name="desde"/> (incluido) y <paramref name="hasta"/> (excluido), en UTC, con las de mostrador anuladas
    /// marcadas. <paramref name="conDetalle"/>: completa <see cref="VentaDelPeriodo.Detalle"/> (no vale para reparaciones).
    /// </summary>
    Task<IReadOnlyList<VentaDelPeriodo>> ObtenerVentasAsync(
        DateTimeOffset desde, DateTimeOffset hasta, IReadOnlyCollection<string> fuentes, bool conDetalle, CancellationToken ct);

    /// <summary>Movimientos del libro del período (y de la cuenta, si se indica), del más viejo al más nuevo.</summary>
    Task<IReadOnlyList<MovimientoDeDinero>> ListarMovimientosAsync(
        DateTimeOffset desde, DateTimeOffset hasta, Guid? cuentaId, CancellationToken ct);
}
