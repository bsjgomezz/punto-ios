using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Puertos;

/// <summary>Una línea de costo de lo vendido: unidades y costo unitario registrado (null = no hay costo registrado).</summary>
public sealed record LineaDeCosto(int Cantidad, decimal? CostoUnitario);

/// <summary>
/// Una venta del período tal como la guarda su origen (S33). <paramref name="Fuente"/> es el código de origen del libro
/// (<c>reparacion</c>, <c>venta_celular</c>, <c>mostrador</c>, <c>pedido_web</c>). <paramref name="Monto"/> es lo vendido
/// (monto cobrado, precio final o total). <paramref name="Anulada"/> solo aplica al mostrador. <paramref name="Costos"/>
/// son las líneas del costo de lo vendido (vacía = la venta no tiene costo de mercadería, p. ej. una reparación sin
/// repuestos del stock).
/// </summary>
public sealed record VentaDelPeriodo(
    string Fuente, DateTimeOffset Fecha, decimal Monto, bool Anulada, IReadOnlyList<LineaDeCosto> Costos);

/// <summary>
/// Lo que el resumen necesita leer de la base para un período: las ventas de cada origen, los movimientos del libro del
/// período y los ids de los gastos y retiros anulados (su contraasiento puede caer fuera del período).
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

    /// <summary>Movimientos del libro del período (y de la cuenta, si se indica), del más viejo al más nuevo.</summary>
    Task<IReadOnlyList<MovimientoDeDinero>> ListarMovimientosAsync(
        DateTimeOffset desde, DateTimeOffset hasta, Guid? cuentaId, CancellationToken ct);
}
