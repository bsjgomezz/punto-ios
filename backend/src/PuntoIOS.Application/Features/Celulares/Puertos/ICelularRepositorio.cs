using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Application.Features.Celulares.Puertos;

/// <summary>
/// Filtros del listado de celulares. <c>Texto</c>: cada palabra tiene que aparecer en la marca, el modelo o el color; una
/// palabra de exactamente 4 dígitos también encuentra el celular cuyo IMEI termina así (los mismos 4 que ya muestra el IMEI
/// enmascarado, así la búsqueda no revela nada más). <c>Estado</c>: solo ese estado (null = todos). <c>Pendiente</c>: un
/// código de <see cref="FiltrosDePendienteDeCelular"/> (null = todos). <c>ConPrecio</c>: solo los que tienen precio de venta.
/// <c>Id</c>: solo ese celular, si además cumple el resto (null = todos).
/// </summary>
public sealed record FiltroDeCelulares(
    string? Texto, string? Estado, string? Pendiente = null, bool ConPrecio = false, Guid? Id = null);

/// <summary>
/// Filtro <c>pendiente</c> del listado: <c>publicar</c> (ocultos porque se cayó la venta, los que llevan <c>ventaCaida</c>)
/// o <c>costo</c> (vendidos cuya venta quedó sin costo; exige celulares.ver_costos).
/// </summary>
public static class FiltrosDePendienteDeCelular
{
    public const string Publicar = "publicar";
    public const string Costo = "costo";

    public static bool EsValido(string pendiente) => pendiente is Publicar or Costo;
}

/// <summary>Portada de un celular (su primera foto sin quitar, según el orden de las fotos) y cuántas fotos tiene.</summary>
public sealed record PortadaDeCelular(Guid CelularId, Guid FotoId, int CantidadFotos);

/// <summary>
/// Datos de la ficha de cliente que muestran las reservas y las ventas (Fase 9): nombre y apellido juntos, teléfono y si
/// está anulada (no se puede reservar ni vender a una ficha anulada).
/// </summary>
public sealed record ClienteDeCelular(Guid Id, string Nombre, string Telefono, bool Anulada);

/// <summary>Filtros del listado de reservas (Fase 9): <c>activas</c>, <c>por_decidir</c> o <c>todas</c>.</summary>
public static class FiltrosDeReservas
{
    public const string Activas = "activas";
    public const string PorDecidir = "por_decidir";
    public const string Todas = "todas";

    public static bool EsValido(string? filtro) => filtro is Activas or PorDecidir or Todas;
}

/// <summary>Una reserva con su celular, para el listado.</summary>
public sealed record ReservaConCelular(ReservaDeCelular Reserva, CelularEnVenta Celular);

/// <summary>Una venta con su celular, para el listado.</summary>
public sealed record VentaConCelular(VentaDeCelular Venta, CelularEnVenta Celular);

/// <summary>Reserva activa con el vencimiento pasado (candidata del vigilante) y su celular.</summary>
public sealed record ReservaPorVencer(Guid ReservaId, Guid CelularId);

/// <summary>
/// Puerto de persistencia del catálogo de celulares, sus reservas y sus ventas (Fase 9). Siempre opera sobre el local
/// actual. Orden fijo de los bloqueos: primero el celular (<see cref="EjecutarConCelularBloqueadoAsync{T}"/>), después la
/// reserva (<see cref="BloquearReservaAsync"/>).
/// </summary>
public interface ICelularRepositorio
{
    Task<CelularEnVenta?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Celulares del más nuevo al más viejo, según <paramref name="filtro"/>.</summary>
    Task<PagedResult<CelularEnVenta>> ListarAsync(FiltroDeCelulares filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>El total de <see cref="ListarAsync"/> con ese filtro, sin traer los celulares.</summary>
    Task<int> ContarAsync(FiltroDeCelulares filtro, CancellationToken ct);

    /// <summary>
    /// Celular en stock con ese IMEI normalizado (sin contar <paramref name="excluirId"/>), si existe. Un archivado y un
    /// vendido no cuentan como repetidos: la base lo garantiza con un índice único parcial.
    /// </summary>
    Task<CelularEnVenta?> ObtenerEnStockPorImeiAsync(string imeiNormalizado, Guid? excluirId, CancellationToken ct);

    /// <summary>La última venta vigente de otra ficha con el mismo IMEI, anterior a esta: el equipo ya se vendió antes.</summary>
    Task<VentaDeCelular?> ObtenerVentaAnteriorAsync(CelularEnVenta celular, CancellationToken ct);

    /// <summary>
    /// Ejecuta <paramref name="operacion"/> con el celular bloqueado en exclusiva: dos cambios simultáneos sobre el mismo
    /// celular (estado, fotos, datos) corren uno después del otro, y lo que se guarde adentro se confirma junto al final.
    /// Contrato: el celular y sus fotos se leen ADENTRO; al empezar, lo leído antes deja de estar seguido.
    /// </summary>
    Task<T> EjecutarConCelularBloqueadoAsync<T>(Guid celularId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary>
    /// Igual que <see cref="EjecutarConCelularBloqueadoAsync{T}"/>, pero <paramref name="antes"/> corre primero, en la misma
    /// transacción y sin nada bloqueado: es donde se reserva el id de operación, que va antes que cualquier otro bloqueo.
    /// <paramref name="antes"/> recibe lo que tiene que correr con el celular ya bloqueado.
    /// </summary>
    Task<T> EjecutarConCelularBloqueadoAsync<T>(
        Guid celularId,
        Func<CancellationToken, Task<T>> operacion,
        Func<Func<CancellationToken, Task<T>>, CancellationToken, Task<T>> antes,
        CancellationToken ct);

    void Agregar(CelularEnVenta celular);

    void AgregarFoto(FotoCelular foto);

    /// <summary>
    /// Fotos sin quitar del celular, por su orden y, a igual orden, por fecha de carga (la primera es la foto principal).
    /// </summary>
    Task<IReadOnlyList<FotoCelular>> ListarFotosAsync(Guid celularId, CancellationToken ct);

    /// <summary>Foto sin quitar del celular, o null.</summary>
    Task<FotoCelular?> ObtenerFotoAsync(Guid celularId, Guid fotoId, CancellationToken ct);

    /// <summary>Portada y cantidad de fotos de cada celular indicado, en una sola consulta (los que no tienen fotos no figuran).</summary>
    Task<IReadOnlyDictionary<Guid, PortadaDeCelular>> ObtenerPortadasAsync(IEnumerable<Guid> celularIds, CancellationToken ct);

    void AgregarGasto(GastoReacondicionamiento gasto);

    /// <summary>Borra el gasto (se confirma con <see cref="GuardarCambiosAsync"/>).</summary>
    void QuitarGasto(GastoReacondicionamiento gasto);

    /// <summary>Gastos de reacondicionamiento del celular, del más viejo al más nuevo.</summary>
    Task<IReadOnlyList<GastoReacondicionamiento>> ListarGastosAsync(Guid celularId, CancellationToken ct);

    /// <summary>Gasto del celular, o null.</summary>
    Task<GastoReacondicionamiento?> ObtenerGastoAsync(Guid celularId, Guid gastoId, CancellationToken ct);

    /// <summary>El local con sus ajustes de reservas (seguido: se puede cambiar y guardar), o null si no existe.</summary>
    Task<Local?> ObtenerLocalAsync(Guid localId, CancellationToken ct);

    /// <summary>Datos de las fichas de cliente indicadas (también las anuladas), en una sola consulta. Las inexistentes no figuran.</summary>
    Task<IReadOnlyDictionary<Guid, ClienteDeCelular>> ObtenerClientesAsync(IEnumerable<Guid> clienteIds, CancellationToken ct);

    void AgregarReserva(ReservaDeCelular reserva);

    void AgregarVenta(VentaDeCelular venta);

    /// <summary>La reserva activa del celular (hay a lo sumo una), o null.</summary>
    Task<ReservaDeCelular?> ObtenerReservaActivaAsync(Guid celularId, CancellationToken ct);

    Task<ReservaDeCelular?> ObtenerReservaAsync(Guid reservaId, CancellationToken ct);

    /// <summary>Las últimas <paramref name="maximo"/> reservas del celular, de la más nueva a la más vieja.</summary>
    Task<IReadOnlyList<ReservaDeCelular>> ListarUltimasReservasAsync(Guid celularId, int maximo, CancellationToken ct);

    /// <summary>
    /// De los celulares indicados, los que están ocultos por una venta caída: el último cambio de estado que quedó en la
    /// auditoría fue la cancelación o el vencimiento de su reserva, o la anulación de su venta. Al volver a publicarlo (o al ocultarlo a mano después)
    /// el último cambio pasa a ser otro y deja de figurar.
    /// </summary>
    Task<IReadOnlySet<Guid>> ObtenerConVentaCaidaAsync(IEnumerable<Guid> celularIds, CancellationToken ct);

    /// <summary>
    /// Número ("PED-000012") de cada pedido de la tienda indicado, en una sola consulta y sin bloquearlos. Los inexistentes
    /// no figuran.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> ObtenerNumerosDePedidoAsync(IEnumerable<Guid> pedidoIds, CancellationToken ct);

    /// <summary>La venta vigente del celular (hay a lo sumo una sin anular), o null. Las anuladas no se devuelven.</summary>
    Task<VentaDeCelular?> ObtenerVentaAsync(Guid celularId, CancellationToken ct);

    /// <summary>
    /// De esos celulares vendidos, los que volvieron al local: tienen otra ficha con el mismo IMEI en stock, o una posterior que
    /// ya se vendió de nuevo. Una ficha archivada no cuenta.
    /// </summary>
    Task<IReadOnlySet<Guid>> ObtenerRecompradosAsync(IReadOnlyCollection<Guid> celularIds, CancellationToken ct);

    /// <summary>
    /// Reservas con su celular según <paramref name="filtro"/> (<see cref="FiltrosDeReservas"/>): activas, la que vence
    /// primero adelante; por decidir y todas, de la más reciente a la más vieja.
    /// </summary>
    Task<PagedResult<ReservaConCelular>> ListarReservasAsync(string filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>
    /// Ventas sin anular con su celular vendidas en [<paramref name="desde"/>, <paramref name="hasta"/>), la más nueva primero.
    /// </summary>
    Task<PagedResult<VentaConCelular>> ListarVentasAsync(
        DateTimeOffset? desde, DateTimeOffset? hasta, PageRequest pagina, CancellationToken ct);

    /// <summary>Hasta <paramref name="maximo"/> reservas activas con el vencimiento pasado, la que venció antes primero.</summary>
    Task<IReadOnlyList<ReservaPorVencer>> ListarReservasVencidasAsync(DateTimeOffset ahora, int maximo, CancellationToken ct);

    /// <summary>
    /// <c>SELECT … FOR UPDATE</c> sobre la reserva. Solo adentro de <see cref="EjecutarConCelularBloqueadoAsync{T}"/>, con
    /// el celular ya bloqueado (orden fijo: celular y después reserva).
    /// </summary>
    Task BloquearReservaAsync(Guid reservaId, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}
