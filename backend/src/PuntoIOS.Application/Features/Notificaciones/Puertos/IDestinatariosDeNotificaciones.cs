namespace PuntoIOS.Application.Features.Notificaciones.Puertos;

/// <summary>
/// Contrato del módulo Identidad para que Notificaciones sepa a quién avisar, sin tocar sus tablas. Solo devuelve usuarios
/// ACTIVOS: a un usuario dado de baja no se le generan avisos.
/// </summary>
public interface IDestinatariosDeNotificaciones
{
    /// <summary>Ids de los usuarios activos cuyo rol tiene el permiso indicado (una sola consulta).</summary>
    Task<IReadOnlyList<Guid>> UsuariosConPermisoAsync(string permiso, CancellationToken ct);

    /// <summary>Ids de los usuarios activos con el rol Administrador (el de fábrica).</summary>
    Task<IReadOnlyList<Guid>> AdministradoresAsync(CancellationToken ct);

    /// <summary>De los ids indicados, los de usuarios que existen y están activos (una sola consulta).</summary>
    Task<IReadOnlyList<Guid>> SoloActivosAsync(IEnumerable<Guid> usuarioIds, CancellationToken ct);
}
