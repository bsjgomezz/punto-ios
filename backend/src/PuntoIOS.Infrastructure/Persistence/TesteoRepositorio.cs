using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Testeos.Puertos;
using PuntoIOS.Domain.Testeos;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>Testeos de equipos, del local actual por el filtro global.</summary>
internal sealed class TesteoRepositorio(PuntoIosDbContext db) : ITesteoRepositorio
{
    public async Task<string?> DescribirEquipoAsync(string origen, Guid origenId, CancellationToken ct)
    {
        switch (origen)
        {
            case OrigenesDeTesteo.Reparacion:
                var equipo = await db.OrdenesReparacion.AsNoTracking()
                    .Where(o => o.Id == origenId)
                    .Join(db.Dispositivos, o => o.DispositivoId, d => d.Id, (_, d) => new { d.Marca, d.Modelo, d.Almacenamiento })
                    .FirstOrDefaultAsync(ct);
                return equipo is null ? null : Describir(equipo.Marca, equipo.Modelo, equipo.Almacenamiento);
            case OrigenesDeTesteo.Canje:
                var canje = await db.SolicitudesCanje.AsNoTracking().FirstOrDefaultAsync(s => s.Id == origenId, ct);
                return canje is null ? null : Describir(canje.ModeloNombre, canje.Almacenamiento);
            case OrigenesDeTesteo.Celular:
                var celular = await db.CelularesEnVenta.AsNoTracking()
                    .Where(c => c.Id == origenId)
                    .Select(c => new { c.Marca, c.Modelo, c.Almacenamiento })
                    .FirstOrDefaultAsync(ct);
                return celular is null ? null : Describir(celular.Marca, celular.Modelo, celular.Almacenamiento);
            default:
                throw new ArgumentException($"No existe el origen \"{origen}\".", nameof(origen));
        }
    }

    public void Agregar(Testeo testeo) => db.Testeos.Add(testeo);

    public Task DescartarPendientesAsync(string origen, Guid origenId, CancellationToken ct) =>
        db.Testeos.Where(t => t.Origen == origen && t.OrigenId == origenId && t.CompletadoEn == null).ExecuteDeleteAsync(ct);

    public async Task<PagedResult<TesteoConAutor>> ListarCompletadosAsync(
        string origen, Guid origenId, PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.Testeos.AsNoTracking()
            .Where(t => t.Origen == origen && t.OrigenId == origenId && t.CompletadoEn != null);
        var total = await consulta.CountAsync(ct);
        var testeos = await consulta
            .OrderByDescending(t => t.CompletadoEn).ThenByDescending(t => t.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        var ids = testeos.Select(t => t.IniciadoPorUsuarioId).OfType<Guid>().Distinct().ToList();
        var nombres = await db.Usuarios.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nombre, ct);
        return new PagedResult<TesteoConAutor>(
            testeos.Select(t => new TesteoConAutor(
                t, t.IniciadoPorUsuarioId is { } id ? nombres.GetValueOrDefault(id) : null)).ToList(),
            pagina.Page, pagina.PageSize, total);
    }

    public Task<Testeo?> ObtenerPorHuellaAsync(string huella, CancellationToken ct) =>
        db.Testeos.FirstOrDefaultAsync(t => t.Huella == huella, ct);

    /// <summary>Estrategia de ejecución, seguimiento limpio y transacción explícita (como los canjes).</summary>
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

    public Task BloquearPorHuellaAsync(string huella, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM testeos WHERE huella = {huella} FOR UPDATE", ct);

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    private static string Describir(params string?[] partes) =>
        string.Join(' ', partes.Where(p => !string.IsNullOrWhiteSpace(p)));
}
