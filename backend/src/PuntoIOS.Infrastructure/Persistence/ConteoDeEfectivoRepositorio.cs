using System.Data;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Conteos de efectivo, con filtro global por local. Movimientos y conteos toman su <c>orden</c> de una misma secuencia, y
/// siempre con la fila de la cuenta tomada (compartida los movimientos, en exclusiva el conteo): por eso todo movimiento que el
/// conteo ya vio tiene un orden menor y todo el que llega después, uno mayor, sin mirar fechas ni relojes.
/// </summary>
internal sealed class ConteoDeEfectivoRepositorio(PuntoIosDbContext db, ILocalActual local) : IConteoDeEfectivoRepositorio
{
    public Task BloquearCuentaAsync(Guid cuentaId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT id FROM cuentas_dinero WHERE local_id = {local.LocalId} AND id = {cuentaId} FOR UPDATE", ct);

    public Task<ConteoDeEfectivo?> ObtenerUltimoAsync(Guid cuentaId, CancellationToken ct) =>
        db.ConteosDeEfectivo.AsNoTracking()
            .Where(c => c.CuentaId == cuentaId)
            .OrderByDescending(c => c.Orden)
            .FirstOrDefaultAsync(ct);

    public async Task<TotalesDeEfectivo> TotalesDesdeAsync(
        Guid cuentaId, ConteoDeEfectivo? conteo, IReadOnlyCollection<string> ocultos, CancellationToken ct) =>
        await Desde(cuentaId, conteo, ocultos)
            .GroupBy(_ => 1)
            .Select(g => new TotalesDeEfectivo(
                // Mismo signo que MovimientoDeDinero.EfectoSobreSaldo, como el saldo.
                g.Sum(m => m.Tipo == TiposDeMovimientoDeDinero.Ingreso || m.Tipo == TiposDeMovimientoDeDinero.AjusteCierre ? m.Monto : 0m),
                g.Sum(m => m.Tipo == TiposDeMovimientoDeDinero.Egreso || m.Tipo == TiposDeMovimientoDeDinero.Transferencia ? m.Monto : 0m),
                g.Count()))
            .FirstOrDefaultAsync(ct)
        ?? new TotalesDeEfectivo(0m, 0m, 0);

    public async Task<IReadOnlyList<MovimientoDeDinero>> MovimientosDesdeAsync(
        Guid cuentaId, ConteoDeEfectivo? conteo, IReadOnlyCollection<string> ocultos, int maximo, CancellationToken ct) =>
        await Desde(cuentaId, conteo, ocultos).OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Orden).Take(maximo).ToListAsync(ct);

    public void Agregar(ConteoDeEfectivo conteo) => db.ConteosDeEfectivo.Add(conteo);

    public async Task<PagedResult<ConteoDeEfectivo>> ListarAsync(PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.ConteosDeEfectivo.AsNoTracking();
        var total = await consulta.CountAsync(ct);
        var items = await consulta.OrderByDescending(c => c.Orden).Skip(pagina.Skip).Take(pagina.PageSize).ToListAsync(ct);
        return new PagedResult<ConteoDeEfectivo>(items, pagina.Page, pagina.PageSize, total);
    }

    /// <summary>Con <c>REPEATABLE READ</c> todas las consultas de la transacción leen la misma foto.</summary>
    public Task<T> LeerJuntoAsync<T>(Func<CancellationToken, Task<T>> lectura, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            await using var transaccion = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            var resultado = await lectura(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }

    /// <summary>Lo registrado después del conteo, sin su ajuste (que toma su orden junto con él).</summary>
    private IQueryable<MovimientoDeDinero> Desde(Guid cuentaId, ConteoDeEfectivo? conteo, IReadOnlyCollection<string> ocultos)
    {
        var origenesOcultos = ocultos.ToList();
        var movimientos = db.MovimientosDeDinero.AsNoTracking()
            .Where(m => m.CuentaId == cuentaId && !origenesOcultos.Contains(m.Origen));
        if (conteo is null)
        {
            return movimientos;
        }

        var (orden, conteoId) = (conteo.Orden, conteo.Id);
        return movimientos.Where(m => m.Orden > orden && m.OrigenId != conteoId);
    }
}
