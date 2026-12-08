using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Infrastructure.Persistence;

internal sealed class ProveedorRepositorio(PuntoIosDbContext db) : IProveedorRepositorio
{
    public async Task<IReadOnlyList<Proveedor>> ObtenerPorIdsAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var lista = ids.ToList();
        return await db.Proveedores.Where(p => lista.Contains(p.Id)).ToListAsync(ct);
    }

    public Task<Proveedor?> ObtenerPorNombreNormalizadoAsync(string nombreNormalizado, CancellationToken ct) =>
        db.Proveedores.FirstOrDefaultAsync(p => p.NombreNormalizado == nombreNormalizado, ct);

    public Task<Proveedor?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.Proveedores.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<Proveedor>> BuscarAsync(string nombreNormalizado, int maximo, CancellationToken ct)
    {
        IQueryable<Proveedor> consulta = db.Proveedores.Where(p => p.Activo);
        if (nombreNormalizado.Length > 0)
        {
            // Contains se traduce sin comodines: un "%" o "_" escrito se busca literal.
            consulta = consulta.Where(p => p.NombreNormalizado.Contains(nombreNormalizado));
        }

        return await consulta
            .OrderBy(p => p.NombreNormalizado).ThenBy(p => p.Id)
            .Take(maximo)
            .ToListAsync(ct);
    }

    public async Task<PagedResult<Proveedor>> ListarAsync(
        string nombreNormalizado, bool incluirInactivos, PageRequest pagina, CancellationToken ct)
    {
        IQueryable<Proveedor> consulta = db.Proveedores.AsNoTracking();
        if (!incluirInactivos)
        {
            consulta = consulta.Where(p => p.Activo);
        }

        if (nombreNormalizado.Length > 0)
        {
            consulta = consulta.Where(p => p.NombreNormalizado.Contains(nombreNormalizado));
        }

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderBy(p => p.NombreNormalizado).ThenBy(p => p.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<Proveedor>(items, pagina.Page, pagina.PageSize, total);
    }

    public void Agregar(Proveedor proveedor) => db.Proveedores.Add(proveedor);

    public async Task<bool> IntentarGuardarAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Otra alta (o edición) en paralelo ganó con el mismo nombre normalizado: que lo pendiente (el proveedor y su
            // registro de auditoría) no quede en el contexto.
            foreach (var entrada in db.ChangeTracker.Entries<Proveedor>()
                         .Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
            {
                entrada.State = EntityState.Detached;
            }

            foreach (var entrada in db.ChangeTracker.Entries<RegistroAuditoria>().Where(e => e.State == EntityState.Added).ToList())
            {
                entrada.State = EntityState.Detached;
            }

            return false;
        }
    }
}
