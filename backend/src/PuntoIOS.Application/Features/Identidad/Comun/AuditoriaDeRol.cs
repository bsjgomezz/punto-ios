using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.Identidad.Comun;

/// <summary>Deja constancia de quién creó, cambió o eliminó un rol y qué permisos se movieron.</summary>
internal static class AuditoriaDeRol
{
    public static void Registrar(
        IAuditoriaRepositorio auditoria,
        ILocalActual local,
        ICurrentUserAccessor usuarioActual,
        TimeProvider reloj,
        Guid rolId,
        string accion,
        string? nombreAntes,
        string? descripcionAntes,
        IReadOnlyCollection<string> permisosAntes,
        string? nombreDespues,
        string? descripcionDespues,
        IReadOnlyCollection<string> permisosDespues)
    {
        var agregados = permisosDespues.Except(permisosAntes, StringComparer.Ordinal).Order(StringComparer.Ordinal);
        var quitados = permisosAntes.Except(permisosDespues, StringComparer.Ordinal).Order(StringComparer.Ordinal);

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Rol,
            rolId,
            accion,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow(),
            [
                new CambioDeCampo("nombre", nombreAntes, nombreDespues),
                new CambioDeCampo("descripcion", descripcionAntes, descripcionDespues),
                new CambioDeCampo("permisos_agregados", null, Unir(agregados)),
                new CambioDeCampo("permisos_quitados", null, Unir(quitados)),
            ]));
    }

    private static string? Unir(IEnumerable<string> codigos)
    {
        var lista = codigos.ToList();
        return lista.Count == 0 ? null : string.Join(',', lista);
    }
}
