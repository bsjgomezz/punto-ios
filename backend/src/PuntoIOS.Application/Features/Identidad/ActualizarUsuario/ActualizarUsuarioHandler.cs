using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.ActualizarUsuario;

/// <summary>Cambios opcionales: solo se aplican los campos informados.</summary>
public sealed record ActualizarUsuarioCommand(Guid UsuarioId, Guid? RolId, bool? Activo);

/// <summary>
/// Cambia el rol de un usuario o lo activa/desactiva. Nunca permite dejar el sistema sin ningún
/// usuario activo que pueda gestionar usuarios ni sin un usuario activo con el rol Administrador.
/// Tampoco permite que un Administrador cambie su propio rol ni se desactive a sí mismo.
/// </summary>
public sealed class ActualizarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles,
    ICurrentUserAccessor usuarioActual)
{
    public async Task<Resultado<UsuarioDto>> HandleAsync(ActualizarUsuarioCommand comando, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
        {
            return Resultado<UsuarioDto>.Falla(TipoError.NoEncontrado, "usuario_inexistente", "El usuario no existe.");
        }

        var rolNuevo = usuario.Rol;
        if (comando.RolId is { } rolId && rolId != usuario.RolId)
        {
            var rol = await roles.ObtenerPorIdAsync(rolId, ct);
            if (rol is null)
            {
                return Resultado<UsuarioDto>.Falla(TipoError.Validacion, "rol_inexistente", "El rol indicado no existe.");
            }

            rolNuevo = rol;
        }

        var activoNuevo = comando.Activo ?? usuario.Activo;

        // El rol Administrador está protegido por ID, no por nombre: se puede renombrar, pero nadie puede dejar
        // el sistema sin una persona activa con ese rol, y él mismo no puede degradarse ni desactivarse.
        var cambiaAdmin = usuario.Activo
            && usuario.RolId == RolesDeSistema.AdministradorId
            && (!activoNuevo || rolNuevo.Id != RolesDeSistema.AdministradorId);

        if (cambiaAdmin)
        {
            if (usuarioActual.GetCurrentUser()?.UsuarioId == usuario.Id)
            {
                return Resultado<UsuarioDto>.Falla(
                    TipoError.Conflicto,
                    "administrador_protegido",
                    "Un Administrador no puede cambiar su propio rol ni desactivarse.");
            }

            if (await usuarios.ContarActivosConRolAsync(RolesDeSistema.AdministradorId, ct) <= 1)
            {
                return Resultado<UsuarioDto>.Falla(
                    TipoError.Conflicto,
                    "ultimo_administrador",
                    "No se puede dejar el sistema sin un Administrador activo.");
            }
        }

        var gestionabaAntes = usuario.Activo && usuario.Rol.Concede(Permisos.UsuariosGestionar);
        var gestionaDespues = activoNuevo && rolNuevo.Concede(Permisos.UsuariosGestionar);

        if (gestionabaAntes && !gestionaDespues
            && await usuarios.ContarActivosConPermisoAsync(Permisos.UsuariosGestionar, ct) <= 1)
        {
            return Resultado<UsuarioDto>.Falla(
                TipoError.Conflicto,
                "ultimo_administrador",
                "No se puede dejar el sistema sin un administrador activo.");
        }

        if (rolNuevo.Id != usuario.RolId)
        {
            usuario.CambiarRol(rolNuevo);
        }

        if (activoNuevo) usuario.Activar(); else usuario.Desactivar();

        await usuarios.GuardarCambiosAsync(ct);
        return Resultado<UsuarioDto>.Ok(UsuarioDto.Desde(usuario));
    }
}
