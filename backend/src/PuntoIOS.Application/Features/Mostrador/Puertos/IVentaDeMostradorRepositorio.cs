using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Mostrador;

namespace PuntoIOS.Application.Features.Mostrador.Puertos;

/// <summary>Una variante con su producto (al vender o anular la variante queda seguida para moverle el stock).</summary>
public sealed record VarianteParaVender(VarianteDeProducto Variante, Producto Producto);

/// <summary>Ventas registradas en <c>[Desde, Hasta)</c> (instantes).</summary>
public sealed record FiltroDeVentas(DateTimeOffset Desde, DateTimeOffset Hasta, string? Estado);

/// <summary>Totales del período por método de pago (solo registradas) y la cantidad de anuladas.</summary>
public sealed record TotalesDeVentas(IReadOnlyList<(string Metodo, int Ventas, decimal Total)> PorMetodo, int Anuladas);

/// <summary>
/// Puerto de persistencia de las ventas de mostrador (S30b). Ventas, variantes y productos son del local actual (filtro
/// global). Comparte la unidad de trabajo con auditoría y notificaciones. Los bloqueos van dentro de
/// <see cref="EjecutarEnTransaccionAsync{T}"/>, con orden fijo: la venta primero (al anular), después las variantes
/// ordenadas por id (el mismo orden que compras y pedidos).
/// </summary>
public interface IVentaDeMostradorRepositorio
{
    /// <summary>Próximo número de la secuencia de ventas (no se reutiliza aunque la operación falle).</summary>
    Task<long> ReservarNumeroAsync(CancellationToken ct);

    void Agregar(VentaDeMostrador venta);

    void AgregarMovimiento(MovimientoDeStock movimiento);

    Task<VentaDeMostrador?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Ventas del período, la más nueva primero.</summary>
    Task<PagedResult<VentaDeMostrador>> ListarAsync(FiltroDeVentas filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>Totales de todo el período (sin paginar).</summary>
    Task<TotalesDeVentas> TotalesAsync(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken ct);

    /// <summary>
    /// Variantes activas de productos no archivados (accesorios y repuestos) cuyo SKU es igual al texto (primero) o cuyo
    /// producto o SKU contiene cada palabra. Hasta <paramref name="limite"/>. Sin seguimiento.
    /// </summary>
    Task<IReadOnlyList<VarianteParaVender>> BuscarParaVenderAsync(string texto, int limite, CancellationToken ct);

    /// <summary>Las variantes del local que existen entre las indicadas, con su producto. Quedan seguidas.</summary>
    Task<IReadOnlyDictionary<Guid, VarianteParaVender>> ObtenerVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary><c>SELECT … FOR UPDATE</c> sobre la venta.</summary>
    Task BloquearVentaAsync(Guid ventaId, CancellationToken ct);

    /// <summary>
    /// <c>SELECT … FOR NO KEY UPDATE</c> sobre cada variante, SIEMPRE ordenadas por id: guardarlas en un carrito no espera ni
    /// se traba con una venta.
    /// </summary>
    Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}
