using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Features.TiendaPublica.Puertos;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Lecturas de la tienda pública de accesorios (S23.9). Solo lectura (sin seguimiento de cambios). Además del filtro
/// global por local, cada consulta filtra explícitamente por el <c>localId</c> recibido, sin IgnoreQueryFilters. Visible =
/// publicado, con al menos una variante activa y que no sea un repuesto (S29a: los repuestos nunca se ven en la tienda).
/// </summary>
internal sealed class TiendaPublicaRepositorio(PuntoIosDbContext db) : ITiendaPublicaRepositorio
{
    public async Task<IReadOnlyList<ProductoEnTienda>> ListarAsync(
        Guid localId, string? tipo, string? modelo, int maximo, CancellationToken ct)
    {
        var consulta = Visibles(localId);
        if (tipo is not null)
        {
            consulta = consulta.Where(p => p.Tipo == tipo);
        }

        if (modelo is not null)
        {
            // Los compatibles con ese modelo y los universales (sin modelos).
            consulta = consulta.Where(p => p.ModelosCompatibles.Count == 0 || p.ModelosCompatibles.Contains(modelo));
        }

        // Con stock primero (alguna variante activa con algo disponible, es decir stock sin reservar en pedidos: la suma
        // es mayor a cero), después por nombre.
        var productos = await consulta
            .OrderBy(p => db.VariantesProducto.Any(v =>
                v.ProductoId == p.Id && v.LocalId == localId && v.Activa && v.StockActual - v.StockReservado > 0) ? 0 : 1)
            .ThenBy(p => p.Nombre)
            .ThenBy(p => p.Id)
            .Take(maximo)
            .ToListAsync(ct);

        return await ArmarAsync(localId, productos, ct);
    }

    public async Task<ProductoEnTienda?> ObtenerAsync(Guid localId, Guid productoId, CancellationToken ct)
    {
        var producto = await Visibles(localId).FirstOrDefaultAsync(p => p.Id == productoId, ct);
        return producto is null ? null : (await ArmarAsync(localId, [producto], ct)).Single();
    }

    public Task<FotoProducto?> ObtenerFotoAsync(Guid localId, Guid productoId, Guid fotoId, CancellationToken ct)
    {
        var visibles = Visibles(localId);
        return db.FotosProducto.AsNoTracking()
            .Where(f => f.Id == fotoId && f.ProductoId == productoId && f.LocalId == localId && f.EliminadaEn == null)
            .Where(f => visibles.Any(p => p.Id == f.ProductoId))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<string>> ListarModelosAsync(Guid localId, CancellationToken ct)
    {
        var listas = await Visibles(localId).Select(p => p.ModelosCompatibles).ToListAsync(ct);
        return listas.SelectMany(m => m).ToList();
    }

    private IQueryable<Producto> Visibles(Guid localId) =>
        db.Productos.AsNoTracking()
            .Where(p => p.LocalId == localId
                && p.Estado == EstadosDeProducto.Publicado
                && p.Tipo != TiposDeAccesorio.Repuesto
                && db.VariantesProducto.Any(v => v.ProductoId == p.Id && v.LocalId == localId && v.Activa));

    /// <summary>Variantes activas y fotos sin quitar de los productos, en dos consultas, en el orden de <paramref name="productos"/>.</summary>
    private async Task<IReadOnlyList<ProductoEnTienda>> ArmarAsync(Guid localId, List<Producto> productos, CancellationToken ct)
    {
        if (productos.Count == 0)
        {
            return [];
        }

        var ids = productos.Select(p => p.Id).ToList();
        var variantes = await db.VariantesProducto.AsNoTracking()
            .Where(v => v.LocalId == localId && ids.Contains(v.ProductoId) && v.Activa)
            .OrderBy(v => v.CreadoEn).ThenBy(v => v.Id)
            .ToListAsync(ct);
        var fotos = await db.FotosProducto.AsNoTracking()
            .Where(f => f.LocalId == localId && ids.Contains(f.ProductoId) && f.EliminadaEn == null)
            .OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ThenBy(f => f.Id)
            .Select(f => new { f.ProductoId, f.Id })
            .ToListAsync(ct);

        var variantesPorProducto = variantes.ToLookup(v => v.ProductoId);
        var fotosPorProducto = fotos.ToLookup(f => f.ProductoId, f => f.Id);
        return productos
            .Select(p => new ProductoEnTienda(p, variantesPorProducto[p.Id].ToList(), fotosPorProducto[p.Id].ToList()))
            .ToList();
    }
}
