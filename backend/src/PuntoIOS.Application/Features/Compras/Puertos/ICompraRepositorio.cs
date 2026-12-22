using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Compras;

namespace PuntoIOS.Application.Features.Compras.Puertos;

/// <summary>Una variante con su producto (para comprar o anular: la variante queda seguida para moverle el stock).</summary>
public sealed record VarianteConProducto(VarianteDeProducto Variante, Producto Producto);

/// <summary>
/// Filtros del listado de compras. <c>ProveedorId</c>, <c>Estado</c>: solo esos (null = todos). <c>Desde</c> y
/// <c>Hasta</c>: días de la compra, inclusive (null = sin límite).
/// </summary>
public sealed record FiltroDeCompras(Guid? ProveedorId, DateOnly? Desde, DateOnly? Hasta, string? Estado);

/// <summary>
/// Puerto de persistencia de las compras a proveedores (S29b). Las compras, variantes y productos son del local actual
/// (filtro global). Comparte la unidad de trabajo con los demás repositorios (proveedores, auditoría, notificaciones). Los
/// bloqueos van dentro de <see cref="EjecutarEnTransaccionAsync{T}"/>, con orden fijo: primero la compra (al anular),
/// después las variantes ordenadas por id.
/// </summary>
public interface ICompraRepositorio
{
    /// <summary>Próximo número de la secuencia de compras (no se reutiliza aunque la operación falle).</summary>
    Task<long> ReservarNumeroAsync(CancellationToken ct);

    void Agregar(CompraAProveedor compra);

    void AgregarMovimiento(MovimientoDeStock movimiento);

    Task<CompraAProveedor?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Compras del día más nuevo al más viejo (a igual día, la registrada después primero).</summary>
    Task<PagedResult<CompraAProveedor>> ListarAsync(FiltroDeCompras filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>Las variantes del local que existen entre las indicadas, con su producto. Quedan seguidas.</summary>
    Task<IReadOnlyDictionary<Guid, VarianteConProducto>> ObtenerVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    /// <summary>
    /// Ejecuta <paramref name="operacion"/> en una transacción, con el seguimiento de cambios limpio al empezar: lo leído
    /// antes deja de estar seguido. Lo que se guarde adentro se confirma junto al final.
    /// </summary>
    Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary><c>SELECT … FOR UPDATE</c> sobre la compra (dentro de la transacción). Orden fijo: compra, después variantes.</summary>
    Task BloquearCompraAsync(Guid compraId, CancellationToken ct);

    /// <summary>
    /// <c>SELECT … FOR NO KEY UPDATE</c> sobre cada variante, SIEMPRE ordenadas por id (dentro de la transacción): dos
    /// compras (o una compra y un pedido) con las mismas variantes nunca se bloquean cruzadas, y guardarlas en un carrito no
    /// espera ni se traba.
    /// </summary>
    Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}
