using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Infrastructure.Persistence;

internal sealed class FinanzasRepositorio(PuntoIosDbContext db, ILocalActual local) : IFinanzasRepositorio
{
    public Task<CuentaDeDinero?> ObtenerCuentaPorIdAsync(Guid id, CancellationToken ct) =>
        db.CuentasDeDinero.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<CuentaDeDinero?> ObtenerCuentaPorMetodoPagoAsync(string metodoPago, CancellationToken ct) =>
        (from mapeo in db.CuentasMetodosDePago
         join cuenta in db.CuentasDeDinero on mapeo.CuentaId equals cuenta.Id
         where mapeo.MetodoPago == metodoPago
         select cuenta).FirstOrDefaultAsync(ct);

    public Task<CuentaDeDinero?> ObtenerCuentaEfectivoAsync(CancellationToken ct) =>
        db.CuentasDeDinero.FirstOrDefaultAsync(c => c.EsEfectivo && c.Activa, ct);

    public async Task<IReadOnlyList<CuentaDeDinero>> ListarCuentasAsync(CancellationToken ct) =>
        await db.CuentasDeDinero.AsNoTracking().OrderBy(c => c.EsEfectivo ? 0 : 1).ThenBy(c => c.Nombre).ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, decimal>> SaldosPorCuentaAsync(CancellationToken ct)
    {
        // Mismo signo que MovimientoDeDinero.EfectoSobreSaldo, calculado en la base.
        var saldos = await db.MovimientosDeDinero.AsNoTracking()
            .GroupBy(m => m.CuentaId)
            .Select(g => new
            {
                CuentaId = g.Key,
                Saldo = g.Sum(m => m.Tipo == TiposDeMovimientoDeDinero.Ingreso || m.Tipo == TiposDeMovimientoDeDinero.AjusteCierre
                    ? m.Monto
                    : m.Tipo == TiposDeMovimientoDeDinero.Egreso || m.Tipo == TiposDeMovimientoDeDinero.Transferencia
                        ? -m.Monto
                        : 0m),
            })
            .ToListAsync(ct);
        return saldos.ToDictionary(s => s.CuentaId, s => s.Saldo);
    }

    public async Task<MovimientoDeDinero?> ObtenerMovimientoAsync(string origen, Guid origenId, string tipo, CancellationToken ct)
    {
        // Primero lo agregado en esta unidad de trabajo (todavía sin guardar); después la base, sin el filtro por local:
        // la clave es única en toda la base.
        var local = db.MovimientosDeDinero.Local
            .FirstOrDefault(m => m.Origen == origen && m.OrigenId == origenId && m.Tipo == tipo);
        return local ?? await db.MovimientosDeDinero.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(m => m.Origen == origen && m.OrigenId == origenId && m.Tipo == tipo, ct);
    }

    public void AgregarMovimiento(MovimientoDeDinero movimiento) => db.MovimientosDeDinero.Add(movimiento);

    public async Task<PagedResult<MovimientoDeDinero>> ListarMovimientosAsync(
        FiltroDeMovimientos filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta = Filtrar(filtro, ocultos: false);
        var total = await consulta.CountAsync(ct);
        var ordenada = (filtro.OrdenarPorMonto, filtro.Ascendente) switch
        {
            (true, true) => consulta.OrderBy(m => m.Monto).ThenBy(m => m.Id),
            (true, false) => consulta.OrderByDescending(m => m.Monto).ThenByDescending(m => m.Id),
            (false, true) => consulta.OrderBy(m => m.Fecha).ThenBy(m => m.Id),
            (false, false) => consulta.OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id),
        };
        var items = await ordenada.Skip(pagina.Skip).Take(pagina.PageSize).ToListAsync(ct);
        return new PagedResult<MovimientoDeDinero>(items, pagina.Page, pagina.PageSize, total);
    }

    public async Task<bool> HayOcultosAsync(FiltroDeMovimientos filtro, CancellationToken ct) =>
        filtro.Ocultos.Count > 0 && await Filtrar(filtro, ocultos: true).AnyAsync(ct);

    /// <param name="ocultos">Falso: lo que se ve; verdadero: lo que quedó afuera por ser de un origen oculto.</param>
    private IQueryable<MovimientoDeDinero> Filtrar(FiltroDeMovimientos filtro, bool ocultos)
    {
        var origenesOcultos = filtro.Ocultos.ToList();
        var consulta = db.MovimientosDeDinero.AsNoTracking().Where(m => origenesOcultos.Contains(m.Origen) == ocultos);
        if (filtro.CuentaId is { } cuentaId)
        {
            consulta = consulta.Where(m => m.CuentaId == cuentaId);
        }

        if (filtro.Origen is { } origen)
        {
            consulta = consulta.Where(m => m.Origen == origen);
        }

        if (filtro.Desde is { } desde)
        {
            consulta = consulta.Where(m => m.Fecha >= desde);
        }

        if (filtro.Hasta is { } hasta)
        {
            consulta = consulta.Where(m => m.Fecha < hasta);
        }

        return consulta;
    }

    public Task CompartirCuentasAsync(IReadOnlyCollection<Guid> cuentaIds, CancellationToken ct)
    {
        // Sin transacción el bloqueo se soltaría enseguida y un conteo podría cruzarse con el movimiento.
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Los movimientos de dinero se registran dentro de una transacción.");
        }

        var ids = cuentaIds.ToArray();
        return db.Database.ExecuteSqlAsync(
            $"SELECT id FROM cuentas_dinero WHERE local_id = {local.LocalId} AND id = ANY({ids}) ORDER BY id FOR KEY SHARE", ct);
    }

    public Task BloquearMovimientoAsync(string origen, Guid origenId, string tipo, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT id FROM movimientos_dinero WHERE local_id = {local.LocalId} AND origen = {origen} AND origen_id = {origenId} AND tipo = {tipo} FOR UPDATE",
            ct);

    public async Task<PagedResult<EgresoManualConAnulacion>> ListarEgresosManualesAsync(
        FiltroDeEgresosManuales filtro, PageRequest pagina, CancellationToken ct)
    {
        var egresos = db.MovimientosDeDinero.AsNoTracking()
            .Where(m => m.Origen == filtro.Origen && m.Tipo == TiposDeMovimientoDeDinero.Egreso);
        if (filtro.Desde is { } desde)
        {
            egresos = egresos.Where(m => m.Fecha >= desde);
        }

        if (filtro.Hasta is { } hasta)
        {
            egresos = egresos.Where(m => m.Fecha < hasta);
        }

        if (filtro.Categoria is { } categoria)
        {
            egresos = egresos.Where(m => m.Categoria == categoria);
        }

        if (filtro.CuentaId is { } cuentaId)
        {
            egresos = egresos.Where(m => m.CuentaId == cuentaId);
        }

        var total = await egresos.CountAsync(ct);
        var pagina1 = await egresos
            .OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        var ids = pagina1.Select(m => m.OrigenId).ToList();
        var anulaciones = await db.MovimientosDeDinero.AsNoTracking()
            .Where(m => m.Origen == filtro.Origen && m.Tipo == TiposDeMovimientoDeDinero.Ingreso && ids.Contains(m.OrigenId))
            .ToDictionaryAsync(m => m.OrigenId, ct);
        return new PagedResult<EgresoManualConAnulacion>(
            pagina1.Select(e => new EgresoManualConAnulacion(e, anulaciones.GetValueOrDefault(e.OrigenId))).ToList(),
            pagina.Page,
            pagina.PageSize,
            total);
    }

    /// <summary>Estrategia de ejecución, seguimiento limpio y transacción explícita (como las compras).</summary>
    public Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            var resultado = await operacion(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
