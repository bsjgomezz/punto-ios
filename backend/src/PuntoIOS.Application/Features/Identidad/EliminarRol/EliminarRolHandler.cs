using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Comun;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.EliminarRol;

public sealed record EliminarRolCommand(Guid RolId);

/// <summary>Baja de roles configurables. Nunca se eliminan los roles de sistema ni roles con usuarios asignados.</summary>
public sealed class EliminarRolHandler(
    IRolRepositorio roles,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<Guid>> HandleAsync(EliminarRolCommand comando, CancellationToken ct)
    {
        var rol = await roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
        {
            return Resultado<Guid>.Falla(TipoError.NoEncontrado, "rol_inexistente", "El rol no existe.");
        }

        if (rol.EsAdministrador)
        {
            return Resultado<Guid>.Falla(
                TipoError.Conflicto,
                "rol_administrador_protegido",
                "El rol Administrador no se puede eliminar.");
        }

        if (rol.EsDeSistema)
        {
            return Resultado<Guid>.Falla(
                TipoError.Conflicto, "rol_de_sistema", "Los roles del sistema no se pueden eliminar.");
        }

        var cantidadUsuarios = await roles.ContarUsuariosAsync(rol.Id, ct);
        if (cantidadUsuarios > 0)
        {
            return Resultado<Guid>.Falla(new Error(
                TipoError.Conflicto,
                "rol_con_usuarios",
                "El rol tiene personas asignadas. Cambiales el rol antes de eliminarlo.",
                new Dictionary<string, object?> { ["cantidadUsuarios"] = cantidadUsuarios }));
        }

        var permisosAntes = rol.CodigosDePermisos();
        AuditoriaDeRol.Registrar(
            auditoria,
            local,
            usuarioActual,
            reloj,
            rol.Id,
            AccionesAuditadas.Eliminado,
            rol.Nombre,
            rol.Descripcion,
            permisosAntes,
            null,
            null,
            []);

        roles.Eliminar(rol);
        try
        {
            await roles.GuardarCambiosAsync(ct);
        }
        catch (ConflictoDeConcurrenciaException)
        {
            return Resultado<Guid>.Falla(
                TipoError.Conflicto, "rol_modificado", "Otra persona cambió este rol mientras lo editabas.");
        }

        return Resultado<Guid>.Ok(rol.Id);
    }
}
