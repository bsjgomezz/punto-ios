using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad.ObtenerSesion;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.UnitTests.Identidad;

internal sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = ahora;

    public override DateTimeOffset GetUtcNow() => Ahora;
}

internal sealed class UsuarioRepositorioEnMemoria : IUsuarioRepositorio
{
    public List<Usuario> Usuarios { get; } = [];

    public int Guardados { get; private set; }

    /// <summary>Ids que figuran en algún registro del negocio (simula <see cref="TieneActividadAsync"/>).</summary>
    public HashSet<Guid> ConActividad { get; } = [];

    public Task<Usuario?> ObtenerPorFirebaseUidAsync(string uid, CancellationToken ct) =>
        Task.FromResult(Usuarios.FirstOrDefault(u => u.FirebaseUid == uid));

    /// <summary>Se ejecuta antes de buscar por email: simula otra solicitud que escribe entre las dos lecturas.</summary>
    public Action? AntesDeBuscarPorEmail { get; set; }

    public Task<Usuario?> ObtenerPorEmailAsync(string emailNormalizado, CancellationToken ct)
    {
        AntesDeBuscarPorEmail?.Invoke();
        return Task.FromResult(Usuarios.FirstOrDefault(u => u.Email == emailNormalizado));
    }

    public Task<Usuario?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Usuarios.FirstOrDefault(u => u.Id == id));

    public Task<PagedResult<Usuario>> ListarAsync(PageRequest pagina, CancellationToken ct) =>
        Task.FromResult(new PagedResult<Usuario>(
            Usuarios.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, Usuarios.Count));

    public Task<int> ContarActivosConPermisoAsync(string permiso, CancellationToken ct) =>
        Task.FromResult(Usuarios.Count(u => u.Activo && u.Rol.Concede(permiso)));

    public Task<int> ContarActivosConRolAsync(Guid rolId, CancellationToken ct) =>
        Task.FromResult(Usuarios.Count(u => u.Activo && u.RolId == rolId));

    public void Agregar(Usuario usuario) => Usuarios.Add(usuario);

    public Task<bool> TieneActividadAsync(Guid usuarioId, CancellationToken ct) =>
        Task.FromResult(ConActividad.Contains(usuarioId));

    public Task EliminarAsync(Usuario usuario, CancellationToken ct)
    {
        Usuarios.Remove(usuario);
        return Task.CompletedTask;
    }

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }

    public Task<T> EjecutarConAccesosBloqueadosAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct) =>
        operacion(ct);
}

/// <summary>
/// Fake de cuentas de cliente. <see cref="FallaAlGuardar"/> simula la violación del índice único (carrera de creación)
/// y <see cref="UidGanador"/> la cuenta que ya guardó otra solicitud.
/// </summary>
internal sealed class CuentaClienteRepositorioEnMemoria : ICuentaClienteRepositorio
{
    public List<CuentaCliente> Cuentas { get; } = [];

    public int Guardados { get; private set; }

    public bool FallaAlGuardar { get; set; }

    public CuentaCliente? UidGanador { get; set; }

    /// <summary>Simula que otra cuenta vinculó la misma ficha justo antes de guardar (índice único de cliente_id).</summary>
    public bool FallaPorClienteVinculado { get; set; }

    public Task<CuentaCliente?> ObtenerPorFirebaseUidAsync(string uid, CancellationToken ct)
    {
        if (UidGanador is { } ganador && ganador.FirebaseUid == uid && !Cuentas.Contains(ganador))
        {
            Cuentas.Add(ganador);
        }

        return Task.FromResult(Cuentas.FirstOrDefault(c => c.FirebaseUid == uid));
    }

    public Task<CuentaCliente?> ObtenerPorEmailAsync(string emailNormalizado, CancellationToken ct) =>
        Task.FromResult(Cuentas.FirstOrDefault(c => c.Email == emailNormalizado));

    public Task<CuentaCliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Cuentas.FirstOrDefault(c => c.Id == id));

    public Task<CuentaCliente?> ObtenerPorClienteIdAsync(Guid clienteId, CancellationToken ct) =>
        Task.FromResult(Cuentas.FirstOrDefault(c => c.ClienteId == clienteId));

    /// <summary>Emails del personal: simulan la exclusión <c>SinPersonal</c> del repositorio de EF (S23.8b).</summary>
    public HashSet<string> EmailsDelPersonal { get; } = [];

    public Task<IReadOnlyList<CuentaCliente>> ListarPorClienteIdsAsync(IEnumerable<Guid> clienteIds, CancellationToken ct)
    {
        var ids = clienteIds.ToHashSet();
        return Task.FromResult<IReadOnlyList<CuentaCliente>>(
            Cuentas.Where(c => c.ClienteId is { } id && ids.Contains(id)).ToList());
    }

    public Task<CuentaCliente?> ObtenerCuentaWebAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Cuentas.FirstOrDefault(c => c.Id == id && !EmailsDelPersonal.Contains(c.Email)));

    /// <summary>Búsqueda simplificada: cada palabra en email, nombre, apellido o teléfono (sin distinguir mayúsculas).</summary>
    public Task<PagedResult<CuentaCliente>> ListarSinFichaAsync(string? buscar, PageRequest pagina, CancellationToken ct)
    {
        var consulta = Cuentas.Where(c => c.ClienteId is null && !EmailsDelPersonal.Contains(c.Email));
        foreach (var palabra in (buscar ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            consulta = consulta.Where(c =>
                c.Email.Contains(palabra, StringComparison.OrdinalIgnoreCase)
                || (c.Nombre?.Contains(palabra, StringComparison.OrdinalIgnoreCase) ?? false)
                || (c.Apellido?.Contains(palabra, StringComparison.OrdinalIgnoreCase) ?? false)
                || (c.Telefono?.Contains(palabra, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var lista = consulta.OrderByDescending(c => c.CreadaEn).ThenBy(c => c.Id).ToList();
        return Task.FromResult(new PagedResult<CuentaCliente>(
            lista.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, lista.Count));
    }

    public Task<PagedResult<CuentaCliente>> ListarAsync(
        string buscar,
        PageRequest pagina,
        OrdenCuentasCliente.OpcionesOrden orden,
        CancellationToken ct)
    {
        var consulta = Cuentas.AsQueryable();
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var texto = buscar.Trim().ToLowerInvariant();
            consulta = consulta.Where(c => c.Email.Contains(texto) || c.Nombre != null && c.Nombre.ToLower().Contains(texto));
        }

        consulta = orden.Campo switch
        {
            OrdenCuentasCliente.Email => consulta.OrderBy(c => c.Email),
            OrdenCuentasCliente.Nombre => consulta.OrderBy(c => c.Nombre),
            OrdenCuentasCliente.UltimoIngreso => consulta.OrderBy(c => c.UltimoIngresoEn),
            _ => consulta.OrderBy(c => c.CreadaEn),
        };
        if (orden.Descendente)
        {
            consulta = consulta.Reverse();
        }

        return Task.FromResult(new PagedResult<CuentaCliente>(
            consulta.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, consulta.Count()));
    }

    public void Agregar(CuentaCliente cuenta) => Cuentas.Add(cuenta);

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        if (FallaAlGuardar)
        {
            throw new ConflictoDeCuentaException();
        }

        if (FallaPorClienteVinculado)
        {
            throw new ConflictoDeClienteVinculadoException();
        }

        Guardados++;
        return Task.CompletedTask;
    }
}

internal sealed class RolRepositorioEnMemoria(params Rol[] roles) : IRolRepositorio
{
    private readonly List<Rol> _roles = [.. roles];

    public List<Rol> Roles => _roles;

    public int Guardados { get; private set; }

    public bool FallaPorConcurrencia { get; set; }

    public bool FallaPorNombreDuplicado { get; set; }

    public Dictionary<Guid, int> CantidadesDeUsuarios { get; } = [];

    public Task<IReadOnlyList<Rol>> ListarAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Rol>>(_roles.OrderBy(r => r.Nombre).ToList());

    public Task<Rol?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(_roles.FirstOrDefault(r => r.Id == id));

    public Task<bool> ExisteNombreNormalizadoAsync(string nombreNormalizado, Guid? excluirId, CancellationToken ct) =>
        Task.FromResult(_roles.Any(r =>
            r.NombreNormalizado == nombreNormalizado && (!excluirId.HasValue || r.Id != excluirId.Value)));

    public Task<int> ContarUsuariosAsync(Guid rolId, CancellationToken ct) =>
        Task.FromResult(CantidadesDeUsuarios.GetValueOrDefault(rolId));

    public void Agregar(Rol rol) => _roles.Add(rol);

    public void Eliminar(Rol rol) => _roles.Remove(rol);

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        if (FallaPorConcurrencia)
        {
            throw new ConflictoDeConcurrenciaException();
        }

        if (FallaPorNombreDuplicado)
        {
            throw new ConflictoDeNombreDeRolException();
        }

        Guardados++;
        return Task.CompletedTask;
    }
}

internal static class Roles
{
    public static Rol Administrador()
    {
        var rol = new Rol(RolesDeSistema.AdministradorId, RolesDeSistema.Administrador, "Todo", true);
        foreach (var permiso in Permisos.Catalogo.Keys)
        {
            rol.Conceder(permiso);
        }

        return rol;
    }

    public static Rol Tecnico() => new(RolesDeSistema.TecnicoId, RolesDeSistema.Tecnico, "Repara", true);
}
