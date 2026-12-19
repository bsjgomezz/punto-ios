using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.UnitTests.Finanzas;

/// <summary>Repositorio de finanzas en memoria, sembrado como la migración S31 (cuentas y mapa método → cuenta por defecto).</summary>
internal sealed class FinanzasRepoEnMemoria : IFinanzasRepositorio
{
    public readonly List<CuentaDeDinero> Cuentas = [];
    public readonly List<CuentaMetodoDePago> Mapeos = [];
    public readonly List<MovimientoDeDinero> Movimientos = [];

    /// <summary>Caja abierta (id y cuenta) que ve el registrador; null = no hay caja abierta.</summary>
    public (Guid CajaId, Guid CuentaId)? CajaAbierta;

    public int Guardados;

    public FinanzasRepoEnMemoria(Guid localId)
    {
        foreach (var (codigo, (nombre, esEfectivo)) in CuentasDeDineroPorDefecto.Cuentas)
        {
            Cuentas.Add(CuentaDeDinero.Crear(localId, nombre, codigo, esEfectivo));
        }

        foreach (var (metodo, codigo) in CuentasDeDineroPorDefecto.CuentaPorMetodo)
        {
            Mapeos.Add(CuentaMetodoDePago.Crear(localId, metodo, Cuenta(codigo).Id));
        }
    }

    public CuentaDeDinero Cuenta(string codigo) => Cuentas.Single(c => c.Codigo == codigo);

    public Task<CuentaDeDinero?> ObtenerCuentaPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Cuentas.FirstOrDefault(c => c.Id == id));

    public Task<CuentaDeDinero?> ObtenerCuentaPorMetodoPagoAsync(string metodoPago, CancellationToken ct)
    {
        var m = Mapeos.FirstOrDefault(x => x.MetodoPago == metodoPago);
        return Task.FromResult(m is null ? null : Cuentas.FirstOrDefault(c => c.Id == m.CuentaId));
    }

    public Task<CuentaDeDinero?> ObtenerCuentaEfectivoAsync(CancellationToken ct) =>
        Task.FromResult(Cuentas.FirstOrDefault(c => c.EsEfectivo && c.Activa));

    public Task<IReadOnlyList<CuentaDeDinero>> ListarCuentasAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CuentaDeDinero>>(Cuentas.ToList());

    public Task<IReadOnlyDictionary<Guid, decimal>> SaldosPorCuentaAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, decimal>>(
            Movimientos.GroupBy(m => m.CuentaId).ToDictionary(g => g.Key, g => g.Sum(m => m.EfectoSobreSaldo)));

    public Task<MovimientoDeDinero?> ObtenerMovimientoAsync(string origen, Guid origenId, string tipo, CancellationToken ct) =>
        Task.FromResult(Movimientos.FirstOrDefault(m => m.Origen == origen && m.OrigenId == origenId && m.Tipo == tipo));

    public void AgregarMovimiento(MovimientoDeDinero movimiento) => Movimientos.Add(movimiento);

    public Task<PagedResult<MovimientoDeDinero>> ListarMovimientosAsync(
        FiltroDeMovimientos filtro, PageRequest pagina, CancellationToken ct)
    {
        var items = Movimientos
            .Where(m => filtro.CuentaId is null || m.CuentaId == filtro.CuentaId)
            .Where(m => filtro.Origen is null || m.Origen == filtro.Origen)
            .OrderByDescending(m => m.Fecha)
            .ToList();
        return Task.FromResult(new PagedResult<MovimientoDeDinero>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public Task<Guid?> ObtenerCajaAbiertaDeCuentaAsync(Guid cuentaId, CancellationToken ct) =>
        Task.FromResult(CajaAbierta is { } caja && caja.CuentaId == cuentaId ? caja.CajaId : (Guid?)null);

    public Task BloquearMovimientoAsync(string origen, Guid origenId, string tipo, CancellationToken ct) => Task.CompletedTask;

    public Task<PagedResult<EgresoManualConAnulacion>> ListarEgresosManualesAsync(
        FiltroDeEgresosManuales filtro, PageRequest pagina, CancellationToken ct)
    {
        var items = Movimientos
            .Where(m => m.Origen == filtro.Origen && m.Tipo == TiposDeMovimientoDeDinero.Egreso)
            .Where(m => filtro.Categoria is null || m.Categoria == filtro.Categoria)
            .Where(m => filtro.CuentaId is null || m.CuentaId == filtro.CuentaId)
            .OrderByDescending(m => m.Fecha)
            .Select(e => new EgresoManualConAnulacion(
                e,
                Movimientos.FirstOrDefault(a => a.Origen == e.Origen && a.OrigenId == e.OrigenId && a.Tipo == TiposDeMovimientoDeDinero.Ingreso)))
            .ToList();
        return Task.FromResult(new PagedResult<EgresoManualConAnulacion>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct) => operacion(ct);

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }
}
