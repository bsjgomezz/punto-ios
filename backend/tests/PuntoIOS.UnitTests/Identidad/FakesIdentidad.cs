using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad.Puertos;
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

    public Task<Usuario?> ObtenerPorEmailAsync(string emailNormalizado, CancellationToken ct) =>
        Task.FromResult(Usuarios.FirstOrDefault(u => u.Email == emailNormalizado));

    public Task<Usuario?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Usuarios.FirstOrDefault(u => u.Id == id));

    public Task<PagedResult<Usuario>> ListarAsync(PageRequest pagina, CancellationToken ct) =>
        Task.FromResult(new PagedResult<Usuario>(
            Usuarios.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, Usuarios.Count));

    public Task<int> ContarActivosConPermisoAsync(string permiso, CancellationToken ct) =>
        Task.FromResult(Usuarios.Count(u => u.Activo && u.Rol.Concede(permiso)));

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
}

internal sealed class SolicitudAccesoRepositorioEnMemoria : ISolicitudAccesoRepositorio
{
    public List<SolicitudAcceso> Solicitudes { get; } = [];

    public int Guardados { get; private set; }

    /// <summary>Si se indica, reemplaza la cantidad real (para probar el tope sin crear cientos de solicitudes).</summary>
    public int? CantidadSimulada { get; set; }

    /// <summary>Si se indica, todas las operaciones fallan con esta excepción (simula una base caída).</summary>
    public Exception? Falla { get; set; }

    /// <summary>Emails de usuarios ya registrados (simula la exclusión de <see cref="ListarPendientesAsync"/>).</summary>
    public HashSet<string> EmailsRegistrados { get; } = [];

    public Task<SolicitudAcceso?> ObtenerPorFirebaseUidAsync(string uid, CancellationToken ct) =>
        Falla is not null
            ? Task.FromException<SolicitudAcceso?>(Falla)
            : Task.FromResult(Solicitudes.FirstOrDefault(s => s.FirebaseUid == uid));

    public Task<SolicitudAcceso?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Solicitudes.FirstOrDefault(s => s.Id == id));

    public Task<int> ContarAsync(CancellationToken ct) => Task.FromResult(CantidadSimulada ?? Solicitudes.Count);

    public Task<IReadOnlyList<SolicitudAcceso>> ListarPendientesAsync(int maximo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<SolicitudAcceso>>(Solicitudes
            .Where(s => !EmailsRegistrados.Contains(s.Email))
            .OrderByDescending(s => s.UltimaVezEn)
            .Take(maximo)
            .ToList());

    public void Agregar(SolicitudAcceso solicitud) => Solicitudes.Add(solicitud);

    public void Eliminar(SolicitudAcceso solicitud) => Solicitudes.Remove(solicitud);

    public Task EliminarPorEmailAsync(string emailNormalizado, CancellationToken ct)
    {
        Solicitudes.RemoveAll(s => s.Email == emailNormalizado);
        return Task.CompletedTask;
    }

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }
}

internal sealed class RolRepositorioEnMemoria(params Rol[] roles) : IRolRepositorio
{
    public Task<IReadOnlyList<Rol>> ListarAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Rol>>(roles);

    public Task<Rol?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(roles.FirstOrDefault(r => r.Id == id));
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
