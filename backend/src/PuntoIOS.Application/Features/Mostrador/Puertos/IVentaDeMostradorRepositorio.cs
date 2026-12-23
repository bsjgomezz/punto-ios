using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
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
/// <see cref="EjecutarEnTransaccionAsync{T}"/>, con orden fijo: la venta primero (al anular), después los celulares
/// ordenados por id y al final las variantes ordenadas por id (el mismo orden que compras y pedidos).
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
    /// Variantes activas de accesorios no archivados (nunca repuestos) cuyo SKU es igual al texto (primero) o cuyo producto o
    /// SKU contiene cada palabra. Hasta <paramref name="limite"/>. Sin seguimiento.
    /// </summary>
    Task<IReadOnlyList<VarianteParaVender>> BuscarParaVenderAsync(string texto, int limite, CancellationToken ct);

    /// <summary>
    /// Las mismas variantes, paginadas y con el texto opcional (vacío = todas): un SKU igual al texto primero, después las que
    /// tienen unidades disponibles y después por nombre. Sin seguimiento.
    /// </summary>
    Task<PagedResult<VarianteParaVender>> ListarParaVenderAsync(string texto, PageRequest pagina, CancellationToken ct);

    /// <summary>Los celulares del local que existen entre los indicados. Quedan seguidos.</summary>
    Task<IReadOnlyDictionary<Guid, CelularEnVenta>> ObtenerCelularesAsync(IEnumerable<Guid> celularIds, CancellationToken ct);

    /// <summary>
    /// De esos celulares vendidos, los que volvieron al local: tienen otra ficha con el mismo IMEI en stock, o una posterior que
    /// ya se vendió de nuevo. Una ficha archivada no cuenta.
    /// </summary>
    Task<IReadOnlySet<Guid>> ObtenerRecompradosAsync(IReadOnlyCollection<Guid> celularIds, CancellationToken ct);

    /// <summary>
    /// Las ventas de celulares que se hicieron con esas ventas de mostrador, también las anuladas: es el detalle propio de cada
    /// venta (comprobante y anulación). No sirve para sumar ni para saber si un celular está vendido. Quedan seguidas.
    /// </summary>
    Task<IReadOnlyList<VentaDeCelular>> ListarVentasDeCelularesAsync(IReadOnlyCollection<Guid> ventaMostradorIds, CancellationToken ct);

    /// <summary>Las variantes del local que existen entre las indicadas, con su producto. Quedan seguidas.</summary>
    Task<IReadOnlyDictionary<Guid, VarianteParaVender>> ObtenerVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary><c>SELECT … FOR UPDATE</c> sobre la venta.</summary>
    Task BloquearVentaAsync(Guid ventaId, CancellationToken ct);

    /// <summary>
    /// <c>SELECT … FOR NO KEY UPDATE</c> sobre cada celular, SIEMPRE ordenados por id y antes que las variantes, como los
    /// pedidos de la tienda.
    /// </summary>
    Task BloquearCelularesAsync(IEnumerable<Guid> celularIds, CancellationToken ct);

    /// <summary>
    /// <c>SELECT … FOR NO KEY UPDATE</c> sobre cada variante, SIEMPRE ordenadas por id: guardarlas en un carrito no espera ni
    /// se traba con una venta.
    /// </summary>
    Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    /// <summary>Lanza <see cref="Common.Exceptions.ConflictoDeImeiException"/> si un celular vuelve al stock con un IMEI que ya está.</summary>
    Task GuardarCambiosAsync(CancellationToken ct);
}
