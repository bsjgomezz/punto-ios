using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

internal sealed class OrdenReparacionRepositorio(PuntoIosDbContext db) : IOrdenReparacionRepositorio
{
    public Task<OrdenReparacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.OrdenesReparacion.FirstOrDefaultAsync(o => o.Id == id, ct);

    public Task<int> ContarAsync(FiltroDeOrdenes filtro, CancellationToken ct) => Filtrar(filtro).CountAsync(ct);

    /// <summary>Las órdenes que cumplen el filtro, sin ordenar: la única regla para la lista y para contarlas.</summary>
    private IQueryable<OrdenReparacion> Filtrar(FiltroDeOrdenes filtro)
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

        if (filtro.PlazoVencido && filtro.Corte is { } corte)
        {
            var limite = PlazoDeRetiro.VencidosDesde(corte);
            consulta = consulta.Where(o => o.PlazoRetiroDesde <= limite);
        }

        if (filtro.ParaEntregar)
        {
            var esperanRetiro = EstadosDeReparacion.ConPlazoDeRetiro.ToList();
            consulta = consulta.Where(o => esperanRetiro.Contains(o.Estado));
        }

        return consulta;
    }

    public async Task<PagedResult<OrdenReparacion>> ListarAsync(FiltroDeOrdenes filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta = Filtrar(filtro);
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

    public Task<int> ContarPendientesDeRecepcionAsync(IEnumerable<Guid> clienteIds, CancellationToken ct)
    {
        var ids = clienteIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return Task.FromResult(0);
        }

        return db.OrdenesReparacion.CountAsync(
            o => o.Estado == EstadosDeReparacion.EsperandoRecepcion && ids.Contains(o.ClienteId), ct);
    }

    public Task<long> ReservarNumeroOrdenAsync(CancellationToken ct) =>
        db.Database.SqlQueryRaw<long>(
            $"SELECT nextval('{OrdenReparacionConfiguration.SecuenciaNumero}') AS \"Value\"").SingleAsync(ct);

    public async Task<IReadOnlyList<OrdenReparacion>> ListarPlazosVencidosSinNotificarAsync(
        DateTimeOffset corte, int limite, CancellationToken ct) =>
        await db.OrdenesReparacion
            .Where(o => o.PlazoVencidoNotificadoEn == null
                && o.PlazoRetiroDesde <= corte
                && (o.Estado == EstadosDeReparacion.ListoParaRetirar
                    || o.Estado == EstadosDeReparacion.DevolucionSinReparar))
            .OrderBy(o => o.PlazoRetiroDesde)
            .Take(limite)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ReclamarPlazosVencidosAsync(
        IEnumerable<Guid> ordenIds, DateTimeOffset corte, DateTimeOffset ahora, CancellationToken ct)
    {
        var reclamadas = new List<Guid>();
        foreach (var id in ordenIds.Distinct())
        {
            // UPDATE condicional: solo quien cambia la fila desde NULL se queda con el aviso (dos instancias o dos
            // corridas superpuestas nunca avisan dos veces). La transacción del caso de uso cubre este UPDATE y las
            // notificaciones, así un aviso sin guardar no deja la fila marcada.
            var filas = await db.OrdenesReparacion
                .Where(o => o.Id == id
                    && o.PlazoVencidoNotificadoEn == null
                    && o.PlazoRetiroDesde <= corte
                    && (o.Estado == EstadosDeReparacion.ListoParaRetirar
                    || o.Estado == EstadosDeReparacion.DevolucionSinReparar))
                .ExecuteUpdateAsync(cambios => cambios.SetProperty(o => o.PlazoVencidoNotificadoEn, ahora), ct);
            if (filas == 1)
            {
                reclamadas.Add(id);
            }
        }

        // ExecuteUpdate no actualiza las entidades ya cargadas en el contexto: se descartan para que una lectura posterior
        // dentro de la misma transacción vea la marca recién escrita.
        db.ChangeTracker.Clear();
        return reclamadas;
    }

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
    public Task<T> EjecutarConOrdenBloqueadaAsync<T>(Guid ordenId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct) =>
        EjecutarConOrdenBloqueadaAsync(ordenId, operacion, (conLaOrden, token) => conLaOrden(token), ct);

    public Task<T> EjecutarConOrdenBloqueadaAsync<T>(
        Guid ordenId,
        Func<CancellationToken, Task<T>> operacion,
        Func<Func<CancellationToken, Task<T>>, CancellationToken, Task<T>> antes,
        CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            var resultado = await antes(
                async token =>
                {
                    // Si la orden no existe no se bloquea nada y la operación la verá como inexistente (no hay borrado de órdenes).
                    await db.Database.ExecuteSqlAsync($"SELECT id FROM ordenes_reparacion WHERE id = {ordenId} FOR UPDATE", token);
                    return await operacion(token);
                },
                ct);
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

    // UPDATE directo en la base: no toca las entidades ya cargadas en el contexto (el caso de uso no carga las órdenes).
    public Task<int> ReasignarClienteAsync(Guid desdeClienteId, Guid haciaClienteId, CancellationToken ct) =>
        db.OrdenesReparacion
            .Where(o => o.ClienteId == desdeClienteId)
            .ExecuteUpdateAsync(cambios => cambios.SetProperty(o => o.ClienteId, haciaClienteId), ct);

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

    public void AgregarReserva(ReservaDeRepuesto reserva) => db.ReservasRepuesto.Add(reserva);

    public async Task<IReadOnlyList<ReservaDeRepuesto>> ListarReservasReservadasAsync(Guid ordenId, CancellationToken ct) =>
        await db.ReservasRepuesto
            .Where(r => r.OrdenId == ordenId && r.Estado == EstadosDeReservaDeRepuesto.Reservada)
            .OrderBy(r => r.CreadaEn).ThenBy(r => r.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ReservaDeRepuesto>> ListarReservasDeAsync(
        IEnumerable<Guid> ordenIds, CancellationToken ct)
    {
        var ids = ordenIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.ReservasRepuesto
            .Where(r => ids.Contains(r.OrdenId))
            .OrderBy(r => r.CreadaEn).ThenBy(r => r.Id)
            .ToListAsync(ct);
    }

    public Task<AjustesDePresupuesto?> ObtenerAjustesPresupuestoAsync(CancellationToken ct) =>
        db.AjustesPresupuesto.FirstOrDefaultAsync(ct);

    public void GuardarAjustesPresupuesto(AjustesDePresupuesto ajustes)
    {
        if (db.Entry(ajustes).State == EntityState.Detached)
        {
            // Sin seguimiento = vino de AjustesDePresupuesto.PorDefecto porque el local no tenía fila: se inserta. (Update
            // con la clave cargada manda un UPDATE sobre una fila que no existe y falla con DbUpdateConcurrencyException.)
            db.AjustesPresupuesto.Add(ajustes);
        }
    }

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
