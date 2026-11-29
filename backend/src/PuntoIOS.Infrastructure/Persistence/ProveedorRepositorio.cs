using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Application.Features.Proveedores.Puertos;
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

    public async Task<IReadOnlyList<Proveedor>> BuscarAsync(string nombreNormalizado, int maximo, CancellationToken ct)
    {
        IQueryable<Proveedor> consulta = db.Proveedores;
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
            // Otra alta en paralelo ganó con el mismo nombre normalizado: que el alta no quede pendiente en el contexto.
            foreach (var entrada in db.ChangeTracker.Entries<Proveedor>().Where(e => e.State == EntityState.Added).ToList())
            {
                entrada.State = EntityState.Detached;
            }

            return false;
        }
    }
}
