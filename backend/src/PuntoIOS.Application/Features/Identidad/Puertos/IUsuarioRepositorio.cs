using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.Puertos;

/// <summary>Puerto de persistencia de usuarios. Los usuarios se devuelven con su rol y permisos cargados.</summary>
public interface IUsuarioRepositorio
{
    Task<Usuario?> ObtenerPorFirebaseUidAsync(string uid, CancellationToken ct);

    Task<Usuario?> ObtenerPorEmailAsync(string emailNormalizado, CancellationToken ct);

    Task<Usuario?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    Task<PagedResult<Usuario>> ListarAsync(PageRequest pagina, CancellationToken ct);

    /// <summary>Cantidad de usuarios activos cuyo rol concede el permiso indicado.</summary>
    Task<int> ContarActivosConPermisoAsync(string permiso, CancellationToken ct);

    /// <summary>Cantidad de usuarios activos que tienen asignado el rol indicado (ID fijo de roles de sistema).</summary>
    Task<int> ContarActivosConRolAsync(Guid rolId, CancellationToken ct);

    void Agregar(Usuario usuario);

    /// <summary>
    /// Indica si el id del usuario figura en algún registro del negocio (órdenes, clientes, equipos, fotos,
    /// presupuestos, auditoría…), en cualquier local. Su propia bandeja de notificaciones no cuenta.
    /// </summary>
    Task<bool> TieneActividadAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>Prepara el borrado del usuario y de sus notificaciones; se aplica en <see cref="GuardarCambiosAsync"/>.</summary>
    Task EliminarAsync(Usuario usuario, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);

    /// <summary>
    /// Ejecuta el cambio en una transacción que atiende de a uno las altas, cambios y bajas de personal, con el seguimiento
    /// limpio al empezar (lo leído antes se vuelve a leer). Así dos Administradores que se sacan a la vez nunca dejan el
    /// sistema sin ninguno.
    /// </summary>
    Task<T> EjecutarConAccesosBloqueadosAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct);
}
