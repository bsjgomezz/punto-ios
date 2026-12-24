using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.UnitTests.Clientes;

internal sealed class ClienteRepoEnMemoria : IClienteRepositorio
{
    public List<Cliente> Clientes { get; } = [];

    public int Guardados { get; private set; }

    public Task<Cliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Clientes.FirstOrDefault(c => c.Id == id));

    public Task<IReadOnlyList<Cliente>> ObtenerPorIdsAsync(IEnumerable<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Cliente>>(Clientes.Where(c => ids.Contains(c.Id)).ToList());

    public Task<Cliente?> ObtenerPorHuellaDeCodigoAsync(string huella, CancellationToken ct) =>
        Task.FromResult(Clientes.FirstOrDefault(c => c.CodigoSeguimientoHuella == huella && !c.EstaAnulada));

    public Task<IReadOnlyList<Cliente>> BuscarPorTelefonoAsync(string telefonoNormalizado, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Cliente>>(
            Clientes.Where(c => c.TelefonoNormalizado == telefonoNormalizado && !c.EstaAnulada).ToList());

    /// <summary>Sin búsqueda real: devuelve las fichas no anuladas (como el repositorio de EF).</summary>
    public Task<PagedResult<Cliente>> BuscarAsync(string? texto, PageRequest pagina, CancellationToken ct)
    {
        var vigentes = Clientes.Where(c => !c.EstaAnulada).ToList();
        return Task.FromResult(new PagedResult<Cliente>(vigentes, pagina.Page, pagina.PageSize, vigentes.Count));
    }

    /// <summary>Fichas y cuentas pedidas en cada ejecución con bloqueo (en memoria no hay concurrencia: solo se registra).</summary>
    public List<(IReadOnlyCollection<Guid> Clientes, IReadOnlyCollection<Guid> Cuentas)> Bloqueos { get; } = [];

    public Task<T> EjecutarConFichasBloqueadasAsync<T>(
        IReadOnlyCollection<Guid> clienteIds,
        IReadOnlyCollection<Guid> cuentaIds,
        Func<CancellationToken, Task<T>> operacion,
        CancellationToken ct)
    {
        Bloqueos.Add((clienteIds, cuentaIds));
        return operacion(ct);
    }

    public Task CompartirFichaAsync(Guid clienteId, CancellationToken ct) => Task.CompletedTask;

    public void Agregar(Cliente cliente) => Clientes.Add(cliente);

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }
}

internal sealed class AuditoriaRepoEnMemoria : IAuditoriaRepositorio
{
    public List<RegistroAuditoria> Registros { get; } = [];

    public void Agregar(RegistroAuditoria registro) => Registros.Add(registro);

    public Task<PagedResult<RegistroAuditoria>> ListarAsync(string entidad, Guid entidadId, PageRequest pagina, CancellationToken ct)
    {
        var items = Registros
            .Where(r => r.Entidad == entidad && r.EntidadId == entidadId)
            .OrderByDescending(r => r.Fecha)
            .ToList();
        return Task.FromResult(new PagedResult<RegistroAuditoria>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }
}

internal sealed class DirectorioFijo(Dictionary<Guid, string> nombres, IReadOnlyList<UsuarioResumen>? conPermiso = null)
    : IDirectorioDeUsuarios
{
    public Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresAsync(IEnumerable<Guid> usuarioIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(nombres);

    public Task<IReadOnlyList<UsuarioResumen>> ListarActivosConPermisoAsync(string permiso, CancellationToken ct) =>
        Task.FromResult(conPermiso ?? []);
}

internal sealed class LocalFijo(Guid localId) : ILocalActual
{
    public Guid LocalId => localId;
}

/// <summary>Usuario autenticado que solo tiene el permiso de poner precios.</summary>
internal sealed class UsuarioFijo(Guid usuarioId) : ICurrentUserAccessor
{
    public CurrentUser? GetCurrentUser() =>
        new("uid", "a@b.com", true, null, usuarioId, Permisos: [Domain.Identidad.Permisos.PreciosDefinir, Domain.Identidad.Permisos.PresupuestosManoDeObra]);
}

internal sealed class DispositivoRepoEnMemoria : PuntoIOS.Application.Features.Dispositivos.Puertos.IDispositivoRepositorio
{
    public List<Dispositivo> Dispositivos { get; } = [];

    public int Guardados { get; private set; }

    public Task<Dispositivo?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Dispositivos.FirstOrDefault(d => d.Id == id));

    public Task<IReadOnlyList<Dispositivo>> ObtenerPorIdsAsync(IEnumerable<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Dispositivo>>(Dispositivos.Where(d => ids.Contains(d.Id)).ToList());

    public Task<IReadOnlyList<Dispositivo>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Dispositivo>>(
            Dispositivos.Where(d => d.ClienteId == clienteId).OrderByDescending(d => d.CreadoEn).ToList());

    public Task<Dispositivo?> ObtenerPorImeiAsync(string imeiNormalizado, CancellationToken ct) =>
        Task.FromResult(Dispositivos.FirstOrDefault(d => d.ImeiSerie == imeiNormalizado));

    /// <summary>Simula el UPDATE directo del repositorio de EF (el setter de ClienteId es privado).</summary>
    public Task<int> ReasignarClienteAsync(Guid desdeClienteId, Guid haciaClienteId, CancellationToken ct)
    {
        var movidos = Dispositivos.Where(d => d.ClienteId == desdeClienteId).ToList();
        foreach (var dispositivo in movidos)
        {
            typeof(Dispositivo).GetProperty(nameof(Dispositivo.ClienteId))!.SetValue(dispositivo, haciaClienteId);
        }

        return Task.FromResult(movidos.Count);
    }

    public void Agregar(Dispositivo dispositivo) => Dispositivos.Add(dispositivo);

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }
}

internal sealed class OrdenRepoEnMemoria : PuntoIOS.Application.Features.Reparaciones.Puertos.IOrdenReparacionRepositorio
{
    public List<PuntoIOS.Domain.Reparaciones.OrdenReparacion> Ordenes { get; } = [];

    public int Guardados { get; private set; }

    public Task<PuntoIOS.Domain.Reparaciones.OrdenReparacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Ordenes.FirstOrDefault(o => o.Id == id));

    public async Task<int> ContarAsync(
        PuntoIOS.Application.Features.Reparaciones.Puertos.FiltroDeOrdenes filtro, CancellationToken ct) =>
        (await ListarAsync(filtro, new PageRequest(), ct)).TotalCount;

    public Task<PagedResult<PuntoIOS.Domain.Reparaciones.OrdenReparacion>> ListarAsync(
        PuntoIOS.Application.Features.Reparaciones.Puertos.FiltroDeOrdenes filtro, PageRequest pagina, CancellationToken ct)
    {
        var items = Ordenes
            .Where(o => filtro.ClienteId is null || o.ClienteId == filtro.ClienteId)
            .Where(o => filtro.TecnicoId is null || o.TecnicoUsuarioId == filtro.TecnicoId)
            .Where(o => !filtro.SoloActivas
                || (o.Estado != PuntoIOS.Domain.Reparaciones.EstadosDeReparacion.Entregado
                    && o.Estado != PuntoIOS.Domain.Reparaciones.EstadosDeReparacion.Cancelado))
            .Where(o => !filtro.PlazoVencido
                || PuntoIOS.Domain.Reparaciones.PlazoDeRetiro.Vencido(o.PlazoRetiroDesde, filtro.Corte ?? DateTimeOffset.UtcNow))
            .Where(o => !filtro.ParaEntregar || PuntoIOS.Domain.Reparaciones.EstadosDeReparacion.ConPlazoDeRetiro.Contains(o.Estado))
            .ToList();
        return Task.FromResult(new PagedResult<PuntoIOS.Domain.Reparaciones.OrdenReparacion>(items, pagina.Page, pagina.PageSize, items.Count));
    }

    public int ListadosPorCliente { get; private set; }

    public Task<IReadOnlyList<PuntoIOS.Domain.Reparaciones.OrdenReparacion>> ListarPorClienteAsync(
        Guid clienteId, int maximo, CancellationToken ct)
    {
        ListadosPorCliente++;
        return Task.FromResult<IReadOnlyList<PuntoIOS.Domain.Reparaciones.OrdenReparacion>>(
            Ordenes
                .Where(o => o.ClienteId == clienteId)
                .OrderByDescending(o => o.CreadoEn).ThenByDescending(o => o.Numero)
                .Take(maximo)
                .ToList());
    }

    public Task<int> ContarPendientesDeRecepcionAsync(IEnumerable<Guid> clienteIds, CancellationToken ct)
    {
        var ids = clienteIds.ToHashSet();
        return Task.FromResult(Ordenes.Count(o =>
            ids.Contains(o.ClienteId)
            && o.Estado == PuntoIOS.Domain.Reparaciones.EstadosDeReparacion.EsperandoRecepcion));
    }

    public Task<long> ReservarNumeroOrdenAsync(CancellationToken ct) =>
        Task.FromResult(Ordenes.Count == 0 ? 1 : Ordenes.Max(o => o.Numero) + 1);

    public Task<IReadOnlyList<PuntoIOS.Domain.Reparaciones.OrdenReparacion>> ListarPlazosVencidosSinNotificarAsync(
        DateTimeOffset corte, int limite, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PuntoIOS.Domain.Reparaciones.OrdenReparacion>>(
            Ordenes
                .Where(o => o.PlazoVencidoNotificadoEn is null
                    && o.PlazoRetiroDesde <= corte
                    && (o.Estado == PuntoIOS.Domain.Reparaciones.EstadosDeReparacion.ListoParaRetirar
                        || o.Estado == PuntoIOS.Domain.Reparaciones.EstadosDeReparacion.DevolucionSinReparar))
                .OrderBy(o => o.PlazoRetiroDesde)
                .Take(limite)
                .ToList());

    public Task<IReadOnlyList<Guid>> ReclamarPlazosVencidosAsync(
        IEnumerable<Guid> ordenIds, DateTimeOffset corte, DateTimeOffset ahora, CancellationToken ct)
    {
        var reclamadas = Ordenes
            .Where(o => ordenIds.Contains(o.Id)
                && o.PlazoVencidoNotificadoEn is null
                && o.PlazoRetiroDesde <= corte
                && (o.Estado == PuntoIOS.Domain.Reparaciones.EstadosDeReparacion.ListoParaRetirar
                    || o.Estado == PuntoIOS.Domain.Reparaciones.EstadosDeReparacion.DevolucionSinReparar))
            .ToList();
        foreach (var orden in reclamadas)
        {
            orden.MarcarPlazoVencidoNotificado(ahora);
        }

        return Task.FromResult<IReadOnlyList<Guid>>(reclamadas.Select(o => o.Id).ToList());
    }

    public Task<Guid?> ObtenerIdPorNumeroDeClienteAsync(Guid clienteId, long numero, CancellationToken ct) =>
        Task.FromResult(Ordenes.Where(o => o.ClienteId == clienteId && o.Numero == numero).Select(o => (Guid?)o.Id).FirstOrDefault());

    /// <summary>Cuántas veces se pidió ejecutar con una orden bloqueada (en memoria no hay concurrencia: solo se cuenta).</summary>
    public int EjecucionesBloqueadas { get; private set; }

    public Task<T> EjecutarConOrdenBloqueadaAsync<T>(Guid ordenId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        EjecucionesBloqueadas++;
        return operacion(ct);
    }

    public Task<T> EjecutarConOrdenBloqueadaAsync<T>(
        Guid ordenId,
        Func<CancellationToken, Task<T>> operacion,
        Func<Func<CancellationToken, Task<T>>, CancellationToken, Task<T>> antes,
        CancellationToken ct) =>
        antes(token => EjecutarConOrdenBloqueadaAsync(ordenId, operacion, token), ct);

    /// <summary>Cuántas veces se pidió ejecutar dentro de una transacción (en memoria no hay transacciones: solo se cuenta).</summary>
    public int EjecucionesEnTransaccion { get; private set; }

    public Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        EjecucionesEnTransaccion++;
        return operacion(ct);
    }

    /// <summary>Simula el UPDATE directo del repositorio de EF (el setter de ClienteId es privado).</summary>
    public Task<int> ReasignarClienteAsync(Guid desdeClienteId, Guid haciaClienteId, CancellationToken ct)
    {
        var movidas = Ordenes.Where(o => o.ClienteId == desdeClienteId).ToList();
        foreach (var orden in movidas)
        {
            typeof(PuntoIOS.Domain.Reparaciones.OrdenReparacion)
                .GetProperty(nameof(PuntoIOS.Domain.Reparaciones.OrdenReparacion.ClienteId))!
                .SetValue(orden, haciaClienteId);
        }

        return Task.FromResult(movidas.Count);
    }

    public void Agregar(PuntoIOS.Domain.Reparaciones.OrdenReparacion orden) => Ordenes.Add(orden);

    public List<PuntoIOS.Domain.Reparaciones.FotoOrden> Fotos { get; } = [];

    public void AgregarFoto(PuntoIOS.Domain.Reparaciones.FotoOrden foto) => Fotos.Add(foto);

    public Task<IReadOnlyList<PuntoIOS.Domain.Reparaciones.FotoOrden>> ListarFotosAsync(Guid ordenId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PuntoIOS.Domain.Reparaciones.FotoOrden>>(Fotos.Where(f => f.OrdenId == ordenId && !f.EstaEliminada).ToList());

    public Task<PuntoIOS.Domain.Reparaciones.FotoOrden?> ObtenerFotoAsync(Guid ordenId, Guid fotoId, CancellationToken ct) =>
        Task.FromResult(Fotos.FirstOrDefault(f => f.OrdenId == ordenId && f.Id == fotoId && !f.EstaEliminada));

    public List<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto> VersionesPresupuesto { get; } = [];

    public void AgregarVersionPresupuesto(PuntoIOS.Domain.Reparaciones.VersionDePresupuesto version) =>
        VersionesPresupuesto.Add(version);

    public Task<IReadOnlyList<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto>> ListarVersionesPresupuestoAsync(
        Guid ordenId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto>>(
            VersionesPresupuesto.Where(v => v.OrdenId == ordenId).OrderByDescending(v => v.Numero).ToList());

    public Task<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto?> ObtenerVersionVigentePresupuestoAsync(
        Guid ordenId, CancellationToken ct) =>
        Task.FromResult(PuntoIOS.Domain.Reparaciones.VersionDePresupuesto.VigenteEntre(VersionesPresupuesto.Where(v => v.OrdenId == ordenId)));

    public Task<IReadOnlyList<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto>> ObtenerVersionesVigentesPresupuestoAsync(
        IEnumerable<Guid> ordenIds, CancellationToken ct)
    {
        var ids = ordenIds.ToHashSet();
        return Task.FromResult<IReadOnlyList<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto>>(
            VersionesPresupuesto
                .Where(v => ids.Contains(v.OrdenId))
                .GroupBy(v => v.OrdenId)
                .Select(g => PuntoIOS.Domain.Reparaciones.VersionDePresupuesto.VigenteEntre(g))
                .OfType<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto>()
                .ToList());
    }

    public Task<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto?> ObtenerVersionEnviadaVigenteAsync(
        Guid ordenId, CancellationToken ct) =>
        Task.FromResult(PuntoIOS.Domain.Reparaciones.VersionDePresupuesto.EnviadaVigenteEntre(VersionesPresupuesto.Where(v => v.OrdenId == ordenId)));

    public Task<IReadOnlyList<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto>> ObtenerVersionesEnviadasVigentesAsync(
        IEnumerable<Guid> ordenIds, CancellationToken ct)
    {
        var ids = ordenIds.ToHashSet();
        return Task.FromResult<IReadOnlyList<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto>>(
            VersionesPresupuesto
                .Where(v => ids.Contains(v.OrdenId))
                .GroupBy(v => v.OrdenId)
                .Select(g => PuntoIOS.Domain.Reparaciones.VersionDePresupuesto.EnviadaVigenteEntre(g))
                .OfType<PuntoIOS.Domain.Reparaciones.VersionDePresupuesto>()
                .ToList());
    }

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }

    // Reservas de repuestos del stock (S30a).

    public List<PuntoIOS.Domain.Reparaciones.ReservaDeRepuesto> Reservas { get; } = [];

    public void AgregarReserva(PuntoIOS.Domain.Reparaciones.ReservaDeRepuesto reserva) => Reservas.Add(reserva);

    public Task<IReadOnlyList<PuntoIOS.Domain.Reparaciones.ReservaDeRepuesto>> ListarReservasReservadasAsync(
        Guid ordenId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PuntoIOS.Domain.Reparaciones.ReservaDeRepuesto>>(
            Reservas
                .Where(r => r.OrdenId == ordenId && r.Estado == PuntoIOS.Domain.Reparaciones.EstadosDeReservaDeRepuesto.Reservada)
                .OrderBy(r => r.CreadaEn).ThenBy(r => r.Id)
                .ToList());

    public Task<IReadOnlyList<PuntoIOS.Domain.Reparaciones.ReservaDeRepuesto>> ListarReservasDeAsync(
        IEnumerable<Guid> ordenIds, CancellationToken ct)
    {
        var ids = ordenIds.ToHashSet();
        return Task.FromResult<IReadOnlyList<PuntoIOS.Domain.Reparaciones.ReservaDeRepuesto>>(
            Reservas
                .Where(r => ids.Contains(r.OrdenId))
                .OrderBy(r => r.CreadaEn).ThenBy(r => r.Id)
                .ToList());
    }

    // Ajustes de precio del presupuesto por local (S30a-bis).

    public PuntoIOS.Domain.Reparaciones.AjustesDePresupuesto? AjustesPresupuesto { get; set; }

    public Task<PuntoIOS.Domain.Reparaciones.AjustesDePresupuesto?> ObtenerAjustesPresupuestoAsync(CancellationToken ct) =>
        Task.FromResult(AjustesPresupuesto);

    public void GuardarAjustesPresupuesto(PuntoIOS.Domain.Reparaciones.AjustesDePresupuesto ajustes) =>
        AjustesPresupuesto = ajustes;
}

internal sealed class AlmacenEnMemoria : PuntoIOS.Application.Common.Archivos.IAlmacenDeArchivos
{
    public Dictionary<string, byte[]> Archivos { get; } = [];

    public async Task GuardarAsync(string ruta, Stream contenido, CancellationToken ct)
    {
        using var copia = new MemoryStream();
        await contenido.CopyToAsync(copia, ct);
        Archivos[ruta] = copia.ToArray();
    }

    public Task<Stream?> AbrirAsync(string ruta, CancellationToken ct) =>
        Task.FromResult<Stream?>(Archivos.TryGetValue(ruta, out var bytes) ? new MemoryStream(bytes) : null);

    /// <summary>Rutas borradas, en orden (para verificar que se borra el archivo anterior).</summary>
    public List<string> Eliminados { get; } = [];

    public Task EliminarAsync(string ruta, CancellationToken ct)
    {
        Eliminados.Add(ruta);
        Archivos.Remove(ruta);
        return Task.CompletedTask;
    }
}
