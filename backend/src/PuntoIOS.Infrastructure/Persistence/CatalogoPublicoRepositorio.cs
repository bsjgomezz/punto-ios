using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Features.CatalogoPublico.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Lecturas del catálogo público. Solo lectura (sin seguimiento de cambios). Además del filtro global por local, cada
/// consulta filtra explícitamente por el <c>localId</c> recibido: no se usa IgnoreQueryFilters en ningún caso. La
/// condición de "visible" repite <see cref="EstadosDeCelular.EsVisibleEnCatalogo"/> de forma traducible a SQL.
/// </summary>
internal sealed class CatalogoPublicoRepositorio(PuntoIosDbContext db) : ICatalogoPublicoRepositorio
{
    public async Task<IReadOnlyList<CelularPublicado>> ListarAsync(Guid localId, int maximo, CancellationToken ct)
    {
        var celulares = await Visibles(localId)
            .OrderBy(c => c.Estado == EstadosDeCelular.Disponible ? 0 : 1)
            .ThenByDescending(c => c.CreadoEn)
            .ThenByDescending(c => c.Id)
            .Take(maximo)
            .ToListAsync(ct);

        var fotos = await FotoIdsAsync(localId, celulares.Select(c => c.Id).ToList(), ct);
        return celulares
            .Select(c => new CelularPublicado(c, fotos.TryGetValue(c.Id, out var ids) ? ids : Array.Empty<Guid>()))
            .ToList();
    }

    public async Task<CelularPublicado?> ObtenerAsync(Guid localId, Guid celularId, CancellationToken ct)
    {
        var celular = await Visibles(localId).FirstOrDefaultAsync(c => c.Id == celularId, ct);
        if (celular is null)
        {
            return null;
        }

        var fotos = await FotoIdsAsync(localId, [celular.Id], ct);
        return new CelularPublicado(celular, fotos.TryGetValue(celular.Id, out var ids) ? ids : Array.Empty<Guid>());
    }

    public Task<FotoCelular?> ObtenerFotoAsync(Guid localId, Guid celularId, Guid fotoId, CancellationToken ct)
    {
        var visibles = Visibles(localId);
        return db.FotosCelular.AsNoTracking()
            .Where(f => f.Id == fotoId && f.CelularId == celularId && f.LocalId == localId && f.EliminadaEn == null)
            .Where(f => visibles.Any(c => c.Id == f.CelularId))
            .FirstOrDefaultAsync(ct);
    }

    private IQueryable<CelularEnVenta> Visibles(Guid localId) =>
        db.CelularesEnVenta.AsNoTracking()
            .Where(c => c.LocalId == localId
                && (c.Estado == EstadosDeCelular.Disponible || c.Estado == EstadosDeCelular.Reservado));

    /// <summary>Ids de las fotos sin quitar de cada celular, por orden y, a igual orden, por fecha de carga.</summary>
    private async Task<Dictionary<Guid, IReadOnlyList<Guid>>> FotoIdsAsync(Guid localId, List<Guid> celularIds, CancellationToken ct)
    {
        if (celularIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<Guid>>();
        }

        var fotos = await db.FotosCelular.AsNoTracking()
            .Where(f => f.LocalId == localId && celularIds.Contains(f.CelularId) && f.EliminadaEn == null)
            .OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ThenBy(f => f.Id)
            .Select(f => new { f.CelularId, f.Id })
            .ToListAsync(ct);

        return fotos
            .GroupBy(f => f.CelularId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(f => f.Id).ToList());
    }
}
