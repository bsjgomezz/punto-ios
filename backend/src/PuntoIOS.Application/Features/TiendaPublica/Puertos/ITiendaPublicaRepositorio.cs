using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Application.Features.TiendaPublica.Puertos;

/// <summary>
/// Producto visible en la tienda pública: publicado y con al menos una variante activa. Lleva solo sus variantes
/// activas (en el orden en que se crearon) y los ids de sus fotos sin quitar, en orden (la primera es la portada).
/// </summary>
public sealed record ProductoEnTienda(Producto Producto, IReadOnlyList<VarianteDeProducto> VariantesActivas, IReadOnlyList<Guid> FotoIds);

/// <summary>
/// Lectura de la tienda pública de accesorios (S23.9). No hay usuario: cada método recibe el local explícitamente y
/// filtra por él, además del filtro global. Solo devuelve productos publicados con al menos una variante activa.
/// </summary>
public interface ITiendaPublicaRepositorio
{
    /// <summary>
    /// Hasta <paramref name="maximo"/> productos visibles del local: primero los que tienen stock (sumando sus variantes
    /// activas), después por nombre. <paramref name="tipo"/>: solo ese tipo (null = todos). <paramref name="modelo"/>:
    /// solo los compatibles con ese modelo y los universales (sin modelos), null = todos.
    /// </summary>
    Task<IReadOnlyList<ProductoEnTienda>> ListarAsync(
        Guid localId, string? tipo, string? modelo, int maximo, CancellationToken ct);

    /// <summary>El producto si existe, es del local y está visible; si no, null.</summary>
    Task<ProductoEnTienda?> ObtenerAsync(Guid localId, Guid productoId, CancellationToken ct);

    /// <summary>La foto sin quitar de un producto visible del local; si no, null.</summary>
    Task<FotoProducto?> ObtenerFotoAsync(Guid localId, Guid productoId, Guid fotoId, CancellationToken ct);

    /// <summary>Modelos compatibles de los productos visibles del local (con repetidos; el caso de uso los ordena).</summary>
    Task<IReadOnlyList<string>> ListarModelosAsync(Guid localId, CancellationToken ct);
}
