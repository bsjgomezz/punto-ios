using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.EliminarUsuario;

public sealed record EliminarUsuarioCommand(Guid UsuarioId);

/// <summary>
/// Borra la cuenta de acceso de un usuario que nunca operó (p. ej. se registró con un email equivocado).
/// Al borrarlo se libera su email: se puede registrar de nuevo y quedará vinculado a la cuenta de Firebase con
/// la que ingrese, porque el vínculo uid→usuario, una vez hecho, no se puede cambiar de otra forma.
/// <para>
/// Reglas: nadie puede borrar su propia cuenta, nunca se deja el sistema sin un usuario activo que gestione
/// usuarios, y si el usuario ya figura en algún registro del negocio no se borra (hay que desactivarlo, para
/// no perder quién hizo qué). Su bandeja de notificaciones se borra junto con él.
/// </para>
/// </summary>
public sealed class EliminarUsuarioHandler(IUsuarioRepositorio usuarios, ICurrentUserAccessor usuarioActual)
{
    /// <returns>El id del usuario eliminado.</returns>
    public async Task<Resultado<Guid>> HandleAsync(EliminarUsuarioCommand comando, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorIdAsync(comando.UsuarioId, ct);
        if (usuario is null)
        {
            return Resultado<Guid>.Falla(TipoError.NoEncontrado, "usuario_inexistente", "El usuario no existe.");
        }

        if (usuarioActual.GetCurrentUser()?.UsuarioId == usuario.Id)
        {
            return Resultado<Guid>.Falla(TipoError.Conflicto, "no_podes_eliminarte", "No podés eliminar tu propia cuenta.");
        }

        // Misma regla que al desactivar o degradar. Por HTTP no se llega acá (quien llama gestiona usuarios, está
        // activo y no es el usuario a borrar, así que hay al menos dos), pero el caso de uso no depende de eso.
        if (usuario.Activo && usuario.Rol.Concede(Permisos.UsuariosGestionar)
            && await usuarios.ContarActivosConPermisoAsync(Permisos.UsuariosGestionar, ct) <= 1)
        {
            return Resultado<Guid>.Falla(
                TipoError.Conflicto,
                "ultimo_administrador",
                "No se puede dejar el sistema sin un administrador activo.");
        }

        if (await usuarios.TieneActividadAsync(usuario.Id, ct))
        {
            return Resultado<Guid>.Falla(
                TipoError.Conflicto,
                "usuario_con_historial",
                "Este usuario ya tiene actividad registrada. Desactivalo en lugar de eliminarlo.");
        }

        await usuarios.EliminarAsync(usuario, ct);
        await usuarios.GuardarCambiosAsync(ct);
        return Resultado<Guid>.Ok(usuario.Id);
    }
}
