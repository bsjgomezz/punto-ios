using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Comun;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.ActualizarUsuario;

/// <summary>Cambios opcionales: solo se aplican los campos informados.</summary>
public sealed record ActualizarUsuarioCommand(Guid UsuarioId, Guid? RolId, bool? Activo);

/// <summary>
/// Cambia el rol de un usuario o lo activa/desactiva, y lo deja en la auditoría. Reglas: nadie cambia su propio rol ni se
/// desactiva (409 <c>administrador_protegido</c> si es Administrador, <c>no_podes_cambiarte</c> si no); a un Administrador
/// solo lo toca otro Administrador (403 <c>solo_administrador</c>); nadie da un rol con permisos que no tiene (403
/// <c>rol_con_mas_permisos</c>), y nunca queda el sistema sin un Administrador activo (409 <c>ultimo_administrador</c>). El
/// rol Administrador se reconoce por su id, no por el nombre.
/// </summary>
public sealed class ActualizarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<UsuarioDto>> HandleAsync(ActualizarUsuarioCommand comando, CancellationToken ct) =>
        usuarios.EjecutarConAccesosBloqueadosAsync(token => CambiarAsync(comando, token), ct);

    private async Task<Resultado<UsuarioDto>> CambiarAsync(ActualizarUsuarioCommand comando, CancellationToken ct)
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
        var cambiaElRol = rolNuevo.Id != usuario.RolId;
        if (!cambiaElRol && activoNuevo == usuario.Activo)
        {
            return Resultado<UsuarioDto>.Ok(UsuarioDto.Desde(usuario));
        }

        var quien = await ReglasDeAcceso.QuienCambiaAsync(usuarios, usuarioActual, ct);
        if (quien?.Id == usuario.Id)
        {
            return usuario.Rol.EsAdministrador
                ? Resultado<UsuarioDto>.Falla(
                    TipoError.Conflicto,
                    "administrador_protegido",
                    "Un Administrador no puede cambiar su propio rol ni desactivarse.")
                : Resultado<UsuarioDto>.Falla(
                    TipoError.Conflicto, "no_podes_cambiarte", "No podés cambiar tu propio rol ni desactivarte.");
        }

        var prohibido = ReglasDeAcceso.ExigirParaTocarA(usuario, quien)
            ?? (cambiaElRol ? ReglasDeAcceso.ExigirParaDar(rolNuevo, quien) : null)
            ?? await ReglasDeAcceso.ExigirQueQuedeAlguienAsync(
                usuarios,
                usuario,
                activoNuevo && rolNuevo.EsAdministrador,
                activoNuevo && rolNuevo.Concede(Permisos.UsuariosGestionar),
                ct);
        if (prohibido is not null)
        {
            return Resultado<UsuarioDto>.Falla(prohibido);
        }

        var antes = AuditoriaDeUsuario.Foto.De(usuario);
        if (cambiaElRol)
        {
            usuario.CambiarRol(rolNuevo);
        }

        if (activoNuevo) usuario.Activar(); else usuario.Desactivar();

        new AuditoriaDeUsuario(auditoria, local, usuarioActual, reloj)
            .Registrar(usuario.Id, antes, AuditoriaDeUsuario.Foto.De(usuario));
        await usuarios.GuardarCambiosAsync(ct);
        return Resultado<UsuarioDto>.Ok(UsuarioDto.Desde(usuario));
    }
}
