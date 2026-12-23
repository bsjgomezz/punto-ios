using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.Puertos;

/// <summary>Puerto de persistencia de órdenes de reparación. Siempre opera sobre el local actual.</summary>
public interface IOrdenReparacionRepositorio
{
    Task<OrdenReparacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Órdenes de la más nueva a la más vieja, filtradas según <paramref name="filtro"/>.</summary>
    Task<PagedResult<OrdenReparacion>> ListarAsync(FiltroDeOrdenes filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>El total de <see cref="ListarAsync"/> con ese filtro, sin traer las órdenes.</summary>
    Task<int> ContarAsync(FiltroDeOrdenes filtro, CancellationToken ct);

    /// <summary>
    /// Hasta <paramref name="maximo"/> órdenes del cliente, de la más reciente a la más vieja (por fecha de ingreso).
    /// Sin paginación: lo usa el portal público, que muestra un tope fijo de órdenes.
    /// </summary>
    Task<IReadOnlyList<OrdenReparacion>> ListarPorClienteAsync(Guid clienteId, int maximo, CancellationToken ct);

    /// <summary>
    /// Cantidad de órdenes "a la espera de recibir" de los clientes indicados. Lo usa el pedido web para limitar por
    /// teléfono (S23.4): se buscan primero los clientes por teléfono normalizado y después se cuentan sus órdenes.
    /// </summary>
    Task<int> ContarPendientesDeRecepcionAsync(IEnumerable<Guid> clienteIds, CancellationToken ct);

    /// <summary>
    /// Toma el próximo número de la secuencia de órdenes SIN crear una orden. El pedido web descartado por anti-spam
    /// devuelve un número igual que un pedido aceptado, pero no guarda nada (S23.4).
    /// </summary>
    Task<long> ReservarNumeroOrdenAsync(CancellationToken ct);

    /// <summary>
    /// Órdenes en un estado con plazo de retiro cuyo plazo venció antes del corte y todavía no se notificó (S23.5),
    /// de la más vieja a la más nueva. <paramref name="limite"/> evita procesar un lote enorme en una sola corrida.
    /// </summary>
    Task<IReadOnlyList<OrdenReparacion>> ListarPlazosVencidosSinNotificarAsync(
        DateTimeOffset corte, int limite, CancellationToken ct);

    /// <summary>
    /// Marca condicionalmente (<c>UPDATE ... WHERE ... IS NULL</c>) las órdenes indicadas como notificadas. Devuelve los ids
    /// que esta corrida reclamó: dos vigilantes simultáneos no pueden reclamar la misma orden. Los estados y el plazo se
    /// vuelven a verificar en la base, con el mismo corte que se usó para listar.
    /// </summary>
    Task<IReadOnlyList<Guid>> ReclamarPlazosVencidosAsync(
        IEnumerable<Guid> ordenIds, DateTimeOffset corte, DateTimeOffset ahora, CancellationToken ct);

    /// <summary>
    /// Id de la orden con ese número, buscándola SOLO entre las órdenes del cliente indicado: si el número existe pero es
    /// de otro cliente, devuelve null igual que si no existiera (el portal público no debe revelar qué números existen).
    /// Devuelve solo el id, sin cargar la orden: la orden se lee después, dentro de <see cref="EjecutarConOrdenBloqueadaAsync{T}"/>.
    /// </summary>
    Task<Guid?> ObtenerIdPorNumeroDeClienteAsync(Guid clienteId, long numero, CancellationToken ct);

    /// <summary>
    /// Ejecuta <paramref name="operacion"/> con la orden bloqueada en exclusiva: dos llamadas simultáneas sobre la misma
    /// orden se ejecutan una después de la otra, nunca a la vez. La operación ve todo lo que guardó la anterior y lo que
    /// guarde con <see cref="GuardarCambiosAsync"/> se confirma junto al final (todo o nada).
    /// <para>
    /// Contrato: todo lo que la operación necesite de la orden (la orden, su presupuesto vigente) se lee ADENTRO, porque lo
    /// leído antes de bloquear puede estar desactualizado. Por eso, al empezar, lo leído antes deja de estar seguido y no
    /// debe quedar nada pendiente de guardar.
    /// </para>
    /// </summary>
    Task<T> EjecutarConOrdenBloqueadaAsync<T>(Guid ordenId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary>
    /// Igual que la anterior, pero <paramref name="antes"/> corre primero, en la misma transacción y sin nada bloqueado: es donde
    /// se reserva el id de operación. Recibe lo que tiene que correr con la orden ya bloqueada.
    /// </summary>
    Task<T> EjecutarConOrdenBloqueadaAsync<T>(
        Guid ordenId,
        Func<CancellationToken, Task<T>> operacion,
        Func<Func<CancellationToken, Task<T>>, CancellationToken, Task<T>> antes,
        CancellationToken ct);

    /// <summary>
    /// Ejecuta <paramref name="operacion"/> dentro de una transacción: todo lo que guarde con <see cref="GuardarCambiosAsync"/>
    /// (aunque sean varios guardados) se confirma junto al final, o nada si algo falla. A diferencia de
    /// <see cref="EjecutarConOrdenBloqueadaAsync{T}"/> no bloquea ninguna fila ni descarta lo pendiente de guardar: sirve
    /// para guardar algo nuevo en dos pasos (p. ej. la orden, para que la base le asigne el número, y después lo que
    /// necesita ese número) sin que pueda quedar guardado solo el primero.
    /// </summary>
    Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary>
    /// Pasa todas las órdenes de una ficha a otra en la base (sin cargarlas) y devuelve cuántas movió (S23.8b, anular una
    /// ficha duplicada). Las dos fichas tienen que existir ya guardadas.
    /// </summary>
    Task<int> ReasignarClienteAsync(Guid desdeClienteId, Guid haciaClienteId, CancellationToken ct);

    void Agregar(OrdenReparacion orden);

    void AgregarFoto(FotoOrden foto);

    /// <summary>Fotos sin quitar de la orden, en el orden en que se cargaron.</summary>
    Task<IReadOnlyList<FotoOrden>> ListarFotosAsync(Guid ordenId, CancellationToken ct);

    /// <summary>Foto sin quitar de la orden, o null.</summary>
    Task<FotoOrden?> ObtenerFotoAsync(Guid ordenId, Guid fotoId, CancellationToken ct);

    void AgregarVersionPresupuesto(VersionDePresupuesto version);

    /// <summary>Todas las versiones de presupuesto de la orden (también las eliminadas), de la más nueva a la más vieja.</summary>
    Task<IReadOnlyList<VersionDePresupuesto>> ListarVersionesPresupuestoAsync(Guid ordenId, CancellationToken ct);

    /// <summary>
    /// La versión vigente (número más alto entre las no eliminadas, ver <see cref="VersionDePresupuesto.VigenteEntre"/>),
    /// o null si la orden no tiene ninguna sin eliminar. Puede ser un borrador: es la vista del personal.
    /// </summary>
    Task<VersionDePresupuesto?> ObtenerVersionVigentePresupuestoAsync(Guid ordenId, CancellationToken ct);

    /// <summary>
    /// La versión vigente de cada orden indicada (misma regla: la de número más alto entre las no eliminadas), en una sola
    /// consulta. Las órdenes sin presupuesto, o con todas sus versiones eliminadas, no figuran.
    /// </summary>
    Task<IReadOnlyList<VersionDePresupuesto>> ObtenerVersionesVigentesPresupuestoAsync(IEnumerable<Guid> ordenIds, CancellationToken ct);

    /// <summary>
    /// La versión enviada vigente (número más alto entre las no eliminadas y enviadas, ver
    /// <see cref="VersionDePresupuesto.EnviadaVigenteEntre"/>): la que ve y responde el cliente. Null si no hay ninguna
    /// enviada sin eliminar (los borradores nunca cuentan).
    /// </summary>
    Task<VersionDePresupuesto?> ObtenerVersionEnviadaVigenteAsync(Guid ordenId, CancellationToken ct);

    /// <summary>La enviada vigente de cada orden indicada, en una sola consulta (para el portal). Sin enviadas, no figura.</summary>
    Task<IReadOnlyList<VersionDePresupuesto>> ObtenerVersionesEnviadasVigentesAsync(IEnumerable<Guid> ordenIds, CancellationToken ct);

    /// <summary>Guarda los cambios. Al guardar una orden nueva, la base le asigna el número.</summary>
    Task GuardarCambiosAsync(CancellationToken ct);

    // Reservas de repuestos (S30a).

    void AgregarReserva(ReservaDeRepuesto reserva);

    /// <summary>Reservas de la orden que siguen reservadas (de las que hay que liberar o consumir el stock).</summary>
    Task<IReadOnlyList<ReservaDeRepuesto>> ListarReservasReservadasAsync(Guid ordenId, CancellationToken ct);

    /// <summary>Todas las reservas de las órdenes indicadas, para mostrarlas en la ficha (todas las versiones y estados).</summary>
    Task<IReadOnlyList<ReservaDeRepuesto>> ListarReservasDeAsync(IEnumerable<Guid> ordenIds, CancellationToken ct);

    // Ajustes de precio del presupuesto por local (S30a-bis).

    /// <summary>Los ajustes del local, o null si todavía no se guardaron nunca (se usan los valores por defecto).</summary>
    Task<AjustesDePresupuesto?> ObtenerAjustesPresupuestoAsync(CancellationToken ct);

    /// <summary>Agrega los ajustes del local si no existen; si ya existen, se actualizan por seguimiento de EF.</summary>
    void GuardarAjustesPresupuesto(AjustesDePresupuesto ajustes);
}
