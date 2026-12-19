using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Cajas diarias (F11), con filtro global por local. Una sola abierta por local: lo garantiza el índice único parcial
/// <see cref="CajaDiariaConfiguration.IndiceUnaAbiertaPorLocal"/>; una apertura que pierde la carrera se traduce a false.
/// </summary>
internal sealed class CajaRepositorio(PuntoIosDbContext db, ILocalActual local) : ICajaRepositorio
{
    public Task<CajaDiaria?> ObtenerAbiertaAsync(CancellationToken ct) =>
        db.CajasDiarias.FirstOrDefaultAsync(c => c.Estado == EstadosDeCajaDiaria.Abierta, ct);

    public Task<CajaDiaria?> ObtenerUltimaCerradaAsync(CancellationToken ct) =>
        db.CajasDiarias.AsNoTracking()
            .Where(c => c.Estado == EstadosDeCajaDiaria.Cerrada)
            .OrderByDescending(c => c.CerradaEn).ThenByDescending(c => c.Id)
            .FirstOrDefaultAsync(ct);

    public async Task<bool> IntentarAbrirAsync(CajaDiaria caja, CancellationToken ct)
    {
        db.CajasDiarias.Add(caja);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: CajaDiariaConfiguration.IndiceUnaAbiertaPorLocal,
        })
        {
            db.Entry(caja).State = EntityState.Detached;
            return false;
        }
    }

    public Task BloquearAbiertaAsync(CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT id FROM cajas_diarias WHERE local_id = {local.LocalId} AND estado = 'abierta' FOR UPDATE", ct);

    public async Task<TotalesDeCaja> TotalesAsync(Guid cajaId, CancellationToken ct) =>
        (await TotalesPorCajaAsync([cajaId], ct)).GetValueOrDefault(cajaId, TotalesDeCaja.Cero);

    public async Task<IReadOnlyDictionary<Guid, TotalesDeCaja>> TotalesPorCajaAsync(
        IReadOnlyCollection<Guid> cajaIds, CancellationToken ct)
    {
        if (cajaIds.Count == 0)
        {
            return new Dictionary<Guid, TotalesDeCaja>();
        }

        var ids = cajaIds.ToList();
        // El ajuste del cierre (origen cierre) no cuenta: es la consecuencia de comparar, no parte de lo esperado.
        var totales = await db.MovimientosDeDinero.AsNoTracking()
            .Where(m => m.CajaId != null && ids.Contains(m.CajaId.Value) && m.Origen != OrigenesDeMovimientoDeDinero.Cierre)
            .GroupBy(m => m.CajaId!.Value)
            .Select(g => new
            {
                CajaId = g.Key,
                Ingresos = g.Sum(m => m.Tipo == TiposDeMovimientoDeDinero.Ingreso ? m.Monto : 0m),
                Egresos = g.Sum(m => m.Tipo == TiposDeMovimientoDeDinero.Egreso ? m.Monto : 0m),
            })
            .ToListAsync(ct);
        return totales.ToDictionary(t => t.CajaId, t => new TotalesDeCaja(t.Ingresos, t.Egresos));
    }

    public async Task<(IReadOnlyList<MovimientoDeDinero> Items, int Total)> MovimientosAsync(
        Guid cajaId, int maximo, CancellationToken ct)
    {
        var consulta = db.MovimientosDeDinero.AsNoTracking().Where(m => m.CajaId == cajaId);
        var total = await consulta.CountAsync(ct);
        var items = await consulta.OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id).Take(maximo).ToListAsync(ct);
        return (items, total);
    }

    public async Task<PagedResult<CajaDiaria>> ListarAsync(PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.CajasDiarias.AsNoTracking();
        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(c => c.AbiertaEn).ThenByDescending(c => c.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<CajaDiaria>(items, pagina.Page, pagina.PageSize, total);
    }
}
