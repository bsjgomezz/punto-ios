using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Puertos;

/// <summary>
/// Filtro del libro de movimientos. <paramref name="Desde"/> incluido y <paramref name="Hasta"/> excluido (instantes UTC);
/// null = sin límite. <paramref name="OrdenarPorMonto"/> false = por fecha. <paramref name="Ocultos"/>: orígenes que no ve quien
/// consulta (<see cref="MovimientosOcultos"/>): quedan afuera de la lista y del total.
/// </summary>
public sealed record FiltroDeMovimientos(
    Guid? CuentaId,
    string? Origen,
    DateTimeOffset? Desde,
    DateTimeOffset? Hasta,
    bool OrdenarPorMonto,
    bool Ascendente,
    IReadOnlyCollection<string> Ocultos);

/// <summary>
/// Filtro de los gastos o retiros (S32): los egresos de <paramref name="Origen"/> (<c>gasto</c> o <c>retiro</c>).
/// <paramref name="Desde"/> incluido y <paramref name="Hasta"/> excluido (instantes UTC); null = sin límite.
/// </summary>
public sealed record FiltroDeEgresosManuales(
    string Origen, DateTimeOffset? Desde, DateTimeOffset? Hasta, string? Categoria, Guid? CuentaId);

/// <summary>Un gasto o retiro (el egreso original) con su anulación (el ingreso contrario), si la tiene.</summary>
public sealed record EgresoManualConAnulacion(MovimientoDeDinero Egreso, MovimientoDeDinero? Anulacion);

/// <summary>Cuentas de dinero y libro único de movimientos del local actual (filtrados por local en la base).</summary>
public interface IFinanzasRepositorio
{
    Task<CuentaDeDinero?> ObtenerCuentaPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>La cuenta que el mapa método → cuenta del local asigna a <paramref name="metodoPago"/>, o null.</summary>
    Task<CuentaDeDinero?> ObtenerCuentaPorMetodoPagoAsync(string metodoPago, CancellationToken ct);

    Task<CuentaDeDinero?> ObtenerCuentaEfectivoAsync(CancellationToken ct);

    /// <summary>Cuentas del local: Efectivo primero, después por nombre.</summary>
    Task<IReadOnlyList<CuentaDeDinero>> ListarCuentasAsync(CancellationToken ct);

    /// <summary>Saldo de cada cuenta del local (ingresos − egresos); las cuentas sin movimientos no aparecen.</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> SaldosPorCuentaAsync(CancellationToken ct);

    /// <summary>
    /// El movimiento con esa clave de idempotencia (origen, id del origen, tipo), ya guardado o agregado en esta misma
    /// unidad de trabajo sin guardar todavía; null si no hay.
    /// </summary>
    Task<MovimientoDeDinero?> ObtenerMovimientoAsync(string origen, Guid origenId, string tipo, CancellationToken ct);

    /// <summary>Agrega el movimiento a la unidad de trabajo: lo guarda el <c>SaveChanges</c> del caso de uso que cobra.</summary>
    void AgregarMovimiento(MovimientoDeDinero movimiento);

    Task<PagedResult<MovimientoDeDinero>> ListarMovimientosAsync(FiltroDeMovimientos filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>Si el filtro dejó afuera algún movimiento por ser de un origen oculto.</summary>
    Task<bool> HayOcultosAsync(FiltroDeMovimientos filtro, CancellationToken ct);

    /// <summary>
    /// Toma las filas de las cuentas en modo compartido (<c>FOR KEY SHARE</c>, el mismo de la clave foránea del movimiento),
    /// siempre ordenadas por id y hasta el fin de la transacción, que es obligatoria. Va antes de agregar un movimiento y
    /// después de los demás bloqueos (la caja siempre al final). Los movimientos no se esperan entre sí; contar la plata
    /// (<see cref="IConteoDeEfectivoRepositorio.BloquearCuentaAsync"/>) espera a los que están en curso y frena a los nuevos.
    /// </summary>
    Task CompartirCuentasAsync(IReadOnlyCollection<Guid> cuentaIds, CancellationToken ct);

    /// <summary>Bloquea en exclusiva (<c>FOR UPDATE</c>) el movimiento con esa clave, si existe en el local.</summary>
    Task BloquearMovimientoAsync(string origen, Guid origenId, string tipo, CancellationToken ct);

    /// <summary>Gastos o retiros paginados, el más nuevo primero, con su anulación.</summary>
    Task<PagedResult<EgresoManualConAnulacion>> ListarEgresosManualesAsync(
        FiltroDeEgresosManuales filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>Ejecuta la operación en una transacción explícita (estrategia de ejecución y seguimiento limpio).</summary>
    Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}
