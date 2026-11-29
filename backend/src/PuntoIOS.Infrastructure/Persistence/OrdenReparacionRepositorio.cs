using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Infrastructure.Persistence;

internal sealed class OrdenReparacionRepositorio(PuntoIosDbContext db) : IOrdenReparacionRepositorio
{
    public Task<OrdenReparacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.OrdenesReparacion.FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<PagedResult<OrdenReparacion>> ListarAsync(FiltroDeOrdenes filtro, PageRequest pagina, CancellationToken ct)
    {
        IQueryable<OrdenReparacion> consulta = db.OrdenesReparacion;
        if (filtro.ClienteId is { } clienteId)
        {
            consulta = consulta.Where(o => o.ClienteId == clienteId);
        }

        if (filtro.TecnicoId is { } tecnicoId)
        {
            consulta = consulta.Where(o => o.TecnicoUsuarioId == tecnicoId);
        }

        if (filtro.SoloActivas)
        {
            consulta = consulta.Where(o => o.Estado != EstadosDeReparacion.Entregado && o.Estado != EstadosDeReparacion.Cancelado);
        }

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(o => o.Numero)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<OrdenReparacion>(items, pagina.Page, pagina.PageSize, total);
    }

    public async Task<IReadOnlyList<OrdenReparacion>> ListarPorClienteAsync(Guid clienteId, int maximo, CancellationToken ct) =>
        await db.OrdenesReparacion
            .Where(o => o.ClienteId == clienteId)
            .OrderByDescending(o => o.CreadoEn).ThenByDescending(o => o.Numero)
            .Take(maximo)
            .ToListAsync(ct);

    public async Task<Guid?> ObtenerIdPorNumeroDeClienteAsync(Guid clienteId, long numero, CancellationToken ct) =>
        await db.OrdenesReparacion
            .Where(o => o.ClienteId == clienteId && o.Numero == numero)
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// Transacción explícita que empieza con <c>SELECT ... FOR UPDATE</c> sobre la fila de la orden. En PostgreSQL ese
    /// bloqueo de fila dura hasta el COMMIT o ROLLBACK, así que otra solicitud que intente lo mismo con la misma orden
    /// espera ahí. Con el nivel de aislamiento por defecto (READ COMMITTED) cada sentencia toma una foto nueva de los
    /// datos: cuando la que esperaba consigue el bloqueo, sus lecturas siguientes ya ven lo que confirmó la primera.
    /// <para>
    /// Antes de bloquear se limpia el seguimiento de entidades: si una orden o versión ya estuviera cargada en el contexto,
    /// EF devolvería esa copia (posiblemente vieja) en lugar de la fila recién leída, y se validaría contra datos viejos.
    /// </para>
    /// <para>
    /// Se usa la estrategia de ejecución del contexto, como exige EF para transacciones manuales si algún día se activan
    /// los reintentos de Npgsql. Hoy no hay reintentos (estrategia por defecto, ejecuta una sola vez); si se activaran, cada
    /// intento vuelve a limpiar el contexto y a leer todo, así que un reintento no arrastra cambios del intento fallido.
    /// </para>
    /// Si la operación lanza una excepción, la transacción se descarta sin confirmar (rollback) y nada queda guardado.
    /// </summary>
    public Task<T> EjecutarConOrdenBloqueadaAsync<T>(Guid ordenId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);

            // Si la orden no existe no se bloquea nada y la operación la verá como inexistente (no hay borrado de órdenes).
            await db.Database.ExecuteSqlAsync($"SELECT id FROM ordenes_reparacion WHERE id = {ordenId} FOR UPDATE", ct);

            var resultado = await operacion(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }

    /// <summary>
    /// Transacción explícita sin bloqueo de filas. NO limpia el seguimiento de entidades (a diferencia de
    /// <see cref="EjecutarConOrdenBloqueadaAsync{T}"/>): lo agregado antes de llamar sigue pendiente y se guarda adentro.
    /// Misma estrategia de ejecución que el bloqueo (hoy sin reintentos). Si la operación lanza una excepción, la
    /// transacción se descarta sin confirmar (rollback) y nada queda guardado.
    /// </summary>
    public Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            var resultado = await operacion(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }

    public void Agregar(OrdenReparacion orden) => db.OrdenesReparacion.Add(orden);

    public void AgregarFoto(FotoOrden foto) => db.FotosOrden.Add(foto);

    public async Task<IReadOnlyList<FotoOrden>> ListarFotosAsync(Guid ordenId, CancellationToken ct) =>
        await db.FotosOrden
            .Where(f => f.OrdenId == ordenId && f.EliminadaEn == null)
            .OrderBy(f => f.CreadoEn).ThenBy(f => f.Id)
            .ToListAsync(ct);

    public Task<FotoOrden?> ObtenerFotoAsync(Guid ordenId, Guid fotoId, CancellationToken ct) =>
        db.FotosOrden.FirstOrDefaultAsync(f => f.OrdenId == ordenId && f.Id == fotoId && f.EliminadaEn == null, ct);

    public void AgregarVersionPresupuesto(VersionDePresupuesto version) => db.VersionesPresupuesto.Add(version);

    public async Task<IReadOnlyList<VersionDePresupuesto>> ListarVersionesPresupuestoAsync(Guid ordenId, CancellationToken ct) =>
        await db.VersionesPresupuesto.Where(v => v.OrdenId == ordenId).OrderByDescending(v => v.Numero).ToListAsync(ct);

    /// <summary>Vigente = la de número más alto entre las no eliminadas (<see cref="VersionDePresupuesto.NoEliminada"/>).</summary>
    public Task<VersionDePresupuesto?> ObtenerVersionVigentePresupuestoAsync(Guid ordenId, CancellationToken ct) =>
        db.VersionesPresupuesto
            .Where(v => v.OrdenId == ordenId)
            .Where(VersionDePresupuesto.NoEliminada)
            .OrderByDescending(v => v.Numero)
            .FirstOrDefaultAsync(ct);

    public Task<IReadOnlyList<VersionDePresupuesto>> ObtenerVersionesVigentesPresupuestoAsync(
        IEnumerable<Guid> ordenIds, CancellationToken ct) =>
        VigentesAsync(ordenIds, VersionDePresupuesto.NoEliminada, ct);

    /// <summary>Enviada vigente = la de número más alto entre las no eliminadas y enviadas (<see cref="VersionDePresupuesto.NoEliminadaYEnviada"/>).</summary>
    public Task<VersionDePresupuesto?> ObtenerVersionEnviadaVigenteAsync(Guid ordenId, CancellationToken ct) =>
        db.VersionesPresupuesto
            .Where(v => v.OrdenId == ordenId)
            .Where(VersionDePresupuesto.NoEliminadaYEnviada)
            .OrderByDescending(v => v.Numero)
            .FirstOrDefaultAsync(ct);

    public Task<IReadOnlyList<VersionDePresupuesto>> ObtenerVersionesEnviadasVigentesAsync(
        IEnumerable<Guid> ordenIds, CancellationToken ct) =>
        VigentesAsync(ordenIds, VersionDePresupuesto.NoEliminadaYEnviada, ct);

    /// <summary>
    /// La de número más alto de cada orden entre las que cumplen <paramref name="candidata"/>: cumple y no hay otra de la
    /// misma orden que también cumpla con número mayor (las que no cumplen no cuentan: si se elimina la última, vuelve a
    /// ser vigente la anterior; un borrador no tapa a la enviada anterior).
    /// </summary>
    private async Task<IReadOnlyList<VersionDePresupuesto>> VigentesAsync(
        IEnumerable<Guid> ordenIds, System.Linq.Expressions.Expression<Func<VersionDePresupuesto, bool>> candidata, CancellationToken ct)
    {
        var ids = ordenIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var candidatas = db.VersionesPresupuesto.Where(candidata);
        return await candidatas
            .Where(v => ids.Contains(v.OrdenId)
                && !candidatas.Any(otra => otra.OrdenId == v.OrdenId && otra.Numero > v.Numero))
            .ToListAsync(ct);
    }

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
