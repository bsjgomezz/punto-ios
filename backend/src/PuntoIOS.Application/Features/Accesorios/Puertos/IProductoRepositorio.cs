using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Application.Features.Accesorios.Puertos;

/// <summary>
/// Filtros del listado de accesorios del panel. <c>Texto</c>: cada palabra tiene que aparecer (sin distinguir mayúsculas
/// ni tildes) en el nombre, la marca o los modelos compatibles, o en el SKU de alguna variante. <c>Tipo</c> y
/// <c>Estado</c>: solo ese código (null = todos). <c>StockBajo</c> en verdadero: solo los que tienen alguna variante
/// activa con stock igual o menor a su mínimo, sin los archivados salvo que <c>Estado</c> los pida. <c>ExcluirRepuestos</c> en verdadero: nunca los de tipo repuesto (el listado
/// de la sección Accesorios, S29b).
/// </summary>
public sealed record FiltroDeProductos(string? Texto, string? Tipo, string? Estado, bool StockBajo, bool ExcluirRepuestos = false);

/// <summary>Portada de un producto (su primera foto sin quitar, según el orden) y cuántas fotos tiene.</summary>
public sealed record PortadaDeProducto(Guid ProductoId, Guid FotoId, int CantidadFotos);

/// <summary>
/// Puerto de persistencia de los accesorios (productos, variantes, movimientos de stock y fotos). Siempre opera sobre el
/// local actual. Comparte la unidad de trabajo con los demás repositorios (auditoría, notificaciones).
/// </summary>
public interface IProductoRepositorio
{
    Task<Producto?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Productos del más nuevo al más viejo, según <paramref name="filtro"/>.</summary>
    Task<PagedResult<Producto>> ListarAsync(FiltroDeProductos filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>El total de <see cref="ListarAsync"/> con ese filtro (productos, no variantes), sin traerlos.</summary>
    Task<int> ContarAsync(FiltroDeProductos filtro, CancellationToken ct);

    /// <summary>Variantes del producto (activas e inactivas), en el orden en que se crearon.</summary>
    Task<IReadOnlyList<VarianteDeProducto>> ListarVariantesAsync(Guid productoId, CancellationToken ct);

    /// <summary>Variantes de cada producto indicado, en una sola consulta (los que no tienen variantes no figuran).</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<VarianteDeProducto>>> ListarVariantesDeAsync(
        IEnumerable<Guid> productoIds, CancellationToken ct);

    /// <summary>La variante si existe y es de ese producto; si no, null.</summary>
    Task<VarianteDeProducto?> ObtenerVarianteAsync(Guid productoId, Guid varianteId, CancellationToken ct);

    /// <summary>Si el SKU (ya normalizado) está en otra variante del local, sin contar <paramref name="excluirVarianteId"/>.</summary>
    Task<bool> ExisteSkuAsync(string sku, Guid? excluirVarianteId, CancellationToken ct);

    /// <summary>Próximo número de la secuencia de SKU generados (no se reutiliza aunque la operación falle).</summary>
    Task<long> ReservarNumeroSkuAsync(CancellationToken ct);

    /// <summary>
    /// Ejecuta <paramref name="operacion"/> con el producto bloqueado (<c>SELECT … FOR NO KEY UPDATE</c>): dos cambios
    /// simultáneos sobre el mismo producto (estado, datos, variantes, fotos) corren uno después del otro, y lo que se guarde
    /// adentro se confirma junto al final. Contrato: todo se lee ADENTRO; al empezar, lo leído antes deja de estar seguido.
    /// </summary>
    Task<T> EjecutarConProductoBloqueadoAsync<T>(Guid productoId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary>
    /// Igual que <see cref="EjecutarConProductoBloqueadoAsync{T}"/>, pero bloqueando solo la fila de la variante: es como
    /// se registran los movimientos de stock (dos movimientos simultáneos de la misma variante nunca dejan el stock
    /// negativo).
    /// </summary>
    Task<T> EjecutarConVarianteBloqueadaAsync<T>(Guid varianteId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary>
    /// Bloquea además la fila de la variante, dentro de una operación que ya corre con el producto bloqueado (orden fijo:
    /// primero el producto, después la variante). Si la variante no existe no hace nada.
    /// </summary>
    Task BloquearVarianteAsync(Guid varianteId, CancellationToken ct);

    /// <summary>
    /// Bloquea en exclusiva las filas de las variantes indicadas (<c>SELECT … FOR NO KEY UPDATE</c>), siempre en el mismo orden
    /// (por id) para que dos operaciones simultáneas que tocan varias variantes no se traben entre sí.
    /// </summary>
    Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    /// <summary>Las variantes indicadas (activas e inactivas) de una sola consulta.</summary>
    Task<IReadOnlyList<VarianteDeProducto>> ObtenerVariantesPorIdsAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    /// <summary>Los productos indicados, de una sola consulta (para validar tipo y copiar nombres).</summary>
    Task<IReadOnlyDictionary<Guid, Producto>> ObtenerProductosPorIdsAsync(IEnumerable<Guid> productoIds, CancellationToken ct);

    void Agregar(Producto producto);

    void AgregarVariante(VarianteDeProducto variante);

    void AgregarMovimiento(MovimientoDeStock movimiento);

    /// <summary>Movimientos de la variante, del más nuevo al más viejo.</summary>
    Task<PagedResult<MovimientoDeStock>> ListarMovimientosAsync(Guid varianteId, PageRequest pagina, CancellationToken ct);

    void AgregarFoto(FotoProducto foto);

    /// <summary>Fotos sin quitar del producto, por su orden y, a igual orden, por fecha de carga (la primera es la portada).</summary>
    Task<IReadOnlyList<FotoProducto>> ListarFotosAsync(Guid productoId, CancellationToken ct);

    /// <summary>Foto sin quitar del producto, o null.</summary>
    Task<FotoProducto?> ObtenerFotoAsync(Guid productoId, Guid fotoId, CancellationToken ct);

    /// <summary>Portada y cantidad de fotos de cada producto indicado, en una sola consulta (los que no tienen fotos no figuran).</summary>
    Task<IReadOnlyDictionary<Guid, PortadaDeProducto>> ObtenerPortadasAsync(IEnumerable<Guid> productoIds, CancellationToken ct);

    /// <summary>
    /// Guarda los cambios. Si otra variante del local tomó el mismo SKU al mismo tiempo (índice único), lanza
    /// <c>ConflictoDeSkuException</c>.
    /// </summary>
    Task GuardarCambiosAsync(CancellationToken ct);
}
