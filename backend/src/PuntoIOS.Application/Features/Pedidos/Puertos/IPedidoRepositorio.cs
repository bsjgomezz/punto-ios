using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos.Puertos;

/// <summary>
/// Una variante con su producto y la portada del producto (su primera foto sin quitar, o null), para el carrito y el
/// pedido. <see cref="SeVende"/>: la variante está activa, el producto publicado y es de la tienda (no un repuesto).
/// </summary>
public sealed record VarianteEnVenta(VarianteDeProducto Variante, Producto Producto, Guid? PortadaFotoId)
{
    /// <summary>El producto puede verse en la tienda: los repuestos nunca (S29a), para el cliente es como si no existieran.</summary>
    public bool EsDeTienda => TiposDeAccesorio.SeVeEnTienda(Producto.Tipo);

    public bool SeVende => EsDeTienda && Variante.Activa && Producto.Estado == EstadosDeProducto.Publicado;
}

/// <summary>
/// Un celular con su portada (su primera foto sin quitar, o null), para el carrito y el pedido. <see cref="SeVende"/>: está
/// disponible y tiene precio. <see cref="SePuedeNombrar"/>: estuvo en la tienda, así que se le puede decir al cliente cuál
/// es aunque ya no se venda (un borrador o un archivado, no).
/// </summary>
public sealed record CelularEnTienda(CelularEnVenta Celular, Guid? PortadaFotoId)
{
    public bool SeVende => Celular.Estado == EstadosDeCelular.Disponible && Celular.PrecioVenta is not null;

    public bool SePuedeNombrar => Celular.Estado is not (EstadosDeCelular.Borrador or EstadosDeCelular.Archivado);
}

/// <summary>
/// Filtros del listado del panel. <c>Estados</c>: solo esos códigos (null = todos). <c>Texto</c>: cada palabra tiene que
/// aparecer (sin distinguir mayúsculas ni tildes) en el número, el nombre o el teléfono del cliente. <c>EstadosDePago</c>:
/// solo esos códigos (null = todos). <c>PorEntregar</c>: solo los pagados que siguen pendientes o preparados.
/// </summary>
public sealed record FiltroDePedidos(
    IReadOnlyCollection<string>? Estados,
    string? Texto,
    IReadOnlyCollection<string>? EstadosDePago = null,
    bool PorEntregar = false);

/// <summary>
/// Puerto de persistencia de los pedidos de la tienda y del carrito de las cuentas de cliente (S23.10). Los pedidos, las
/// variantes y los celulares son del local actual (filtro global); el carrito es de la cuenta. Comparte la unidad de
/// trabajo con los demás repositorios (auditoría, notificaciones). Orden fijo de los bloqueos: cuenta, pedido, celulares
/// (por id) y variantes (por id).
/// </summary>
public interface IPedidoRepositorio
{
    /// <summary>Carrito de la cuenta, en el orden en que se agregaron las variantes.</summary>
    Task<IReadOnlyList<ItemDeCarrito>> ListarCarritoAsync(Guid cuentaClienteId, CancellationToken ct);

    void AgregarAlCarrito(ItemDeCarrito item);

    void QuitarDelCarrito(ItemDeCarrito item);

    /// <summary>Celulares del carrito de la cuenta, en el orden en que se agregaron.</summary>
    Task<IReadOnlyList<CelularDeCarrito>> ListarCelularesDelCarritoAsync(Guid cuentaClienteId, CancellationToken ct);

    void AgregarAlCarrito(CelularDeCarrito celular);

    void QuitarDelCarrito(CelularDeCarrito celular);

    /// <summary>
    /// Las variantes del local que existen entre las indicadas (activas o no), con su producto y su portada, en una sola
    /// vuelta. Las inexistentes no figuran. Quedan seguidas: con la fila bloqueada se pueden reservar o mover.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, VarianteEnVenta>> ObtenerVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    /// <summary>
    /// Los celulares del local que existen entre los indicados (en cualquier estado), con su portada. Los inexistentes no
    /// figuran. Quedan seguidos: para reservarlos o venderlos hay que leerlos después de <see cref="BloquearCelularesAsync"/>.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, CelularEnTienda>> ObtenerCelularesAsync(IEnumerable<Guid> celularIds, CancellationToken ct);

    /// <summary>
    /// Celulares reservados por pedidos activos de la cuenta con el pago sin confirmar (también si está informado). No
    /// cuenta los del carrito.
    /// </summary>
    Task<int> ContarCelularesSinPagarAsync(Guid cuentaClienteId, CancellationToken ct);

    /// <summary>
    /// Cuándo se hicieron, desde <paramref name="desde"/>, los pedidos con celulares (en cualquier estado) que dieron ese
    /// teléfono, del más viejo al más nuevo. Dentro de la transacción toma el turno del teléfono: dos cuentas que piden a la vez
    /// con el mismo se atienden de a una. Va después de la cuenta y antes que los celulares.
    /// </summary>
    Task<IReadOnlyList<DateTimeOffset>> ListarPedidosConCelularesDelTelefonoAsync(
        string telefono, DateTimeOffset desde, CancellationToken ct);

    /// <summary>
    /// La foto del celular, también si ya la quitaron de la ficha: el archivo no se borra y el pedido guarda la portada que
    /// tenía al comprar. Null si no existe o es de otro celular.
    /// </summary>
    Task<FotoCelular?> ObtenerFotoDeCelularAsync(Guid celularId, Guid fotoId, CancellationToken ct);

    /// <summary>Próximo número de la secuencia de pedidos (no se reutiliza aunque la operación falle).</summary>
    Task<long> ReservarNumeroAsync(CancellationToken ct);

    /// <summary>El local, seguido (para leer o editar sus datos para transferir); null si no existe.</summary>
    Task<Local?> ObtenerLocalAsync(Guid localId, CancellationToken ct);

    void Agregar(PedidoDeTienda pedido);

    /// <summary>Movimiento de stock (la venta de un pedido entregado).</summary>
    void AgregarMovimiento(MovimientoDeStock movimiento);

    Task<PedidoDeTienda?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>El pedido solo si es de esa cuenta: uno ajeno se ve igual que uno inexistente (null).</summary>
    Task<PedidoDeTienda?> ObtenerDeLaCuentaAsync(Guid id, Guid cuentaClienteId, CancellationToken ct);

    /// <summary>Pedidos pendientes o preparados de la cuenta.</summary>
    Task<int> ContarActivosAsync(Guid cuentaClienteId, CancellationToken ct);

    /// <summary>Pedidos de la cuenta, del más nuevo al más viejo.</summary>
    Task<PagedResult<PedidoDeTienda>> ListarDeLaCuentaAsync(Guid cuentaClienteId, PageRequest pagina, CancellationToken ct);

    /// <summary>
    /// Pedidos del panel: primero los pendientes (el que vence antes primero), después los preparados (el más viejo
    /// primero) y después el resto, del más nuevo al más viejo.
    /// </summary>
    Task<PagedResult<PedidoDeTienda>> ListarAsync(FiltroDePedidos filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>El total de <see cref="ListarAsync"/> con ese filtro, sin traer los pedidos.</summary>
    Task<int> ContarAsync(FiltroDePedidos filtro, CancellationToken ct);

    /// <summary>
    /// Ids de hasta <paramref name="maximo"/> pedidos pendientes con la reserva vencida y el pago sin pagar o rechazado, el
    /// más viejo primero.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListarVencidosAsync(DateTimeOffset ahora, int maximo, CancellationToken ct);

    /// <summary>
    /// Ids de hasta <paramref name="maximo"/> pedidos activos con el pago informado, cuyo último comprobante se subió hasta
    /// <paramref name="subidosHasta"/> y todavía no se recordó. El más viejo primero.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListarConComprobanteSinRecordarAsync(DateTimeOffset subidosHasta, int maximo, CancellationToken ct);

    /// <summary>
    /// Ids de hasta <paramref name="maximo"/> pedidos pendientes con celulares apartados y el pago informado, recordados hasta
    /// <paramref name="recordadosHasta"/>. El recordado hace más tiempo, primero.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListarConCelularesPorLiberarAsync(DateTimeOffset recordadosHasta, int maximo, CancellationToken ct);

    /// <summary>
    /// Ejecuta <paramref name="operacion"/> en una transacción, con el seguimiento de cambios limpio al empezar: lo leído
    /// antes deja de estar seguido. Lo que se guarde adentro se confirma junto al final.
    /// </summary>
    Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary>
    /// <c>SELECT … FOR UPDATE</c> sobre la cuenta de cliente (dentro de la transacción): los cambios del carrito y la
    /// creación de pedidos de una misma cuenta se atienden de a uno.
    /// </summary>
    Task BloquearCuentaAsync(Guid cuentaClienteId, CancellationToken ct);

    /// <summary><c>SELECT … FOR UPDATE</c> sobre el pedido (dentro de la transacción). Orden fijo: pedido, celulares, variantes.</summary>
    Task BloquearPedidoAsync(Guid pedidoId, CancellationToken ct);

    /// <summary>
    /// <c>SELECT … FOR NO KEY UPDATE</c> sobre cada celular, SIEMPRE ordenados por id (dentro de la transacción) y antes
    /// que las variantes: dos pedidos con los mismos celulares nunca se bloquean cruzados, y guardarlos en un carrito no
    /// espera ni se traba con un pedido.
    /// </summary>
    Task BloquearCelularesAsync(IEnumerable<Guid> celularIds, CancellationToken ct);

    /// <summary>
    /// <c>SELECT … FOR NO KEY UPDATE</c> sobre cada variante, SIEMPRE ordenadas por id (dentro de la transacción): dos
    /// pedidos con las mismas variantes nunca se bloquean cruzados, y guardarlas en un carrito no espera ni se traba.
    /// </summary>
    Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}
