using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Comun;
using PuntoIOS.Application.Features.Identidad.Puertos;

namespace PuntoIOS.Application.Features.Identidad.EliminarUsuario;

public sealed record EliminarUsuarioCommand(Guid UsuarioId);

/// <summary>
/// Borra la cuenta de acceso de un usuario que nunca operó (p. ej. se registró con un email equivocado).
/// Al borrarlo se libera su email: se puede registrar de nuevo y quedará vinculado a la cuenta de Firebase con
/// la que ingrese, porque el vínculo uid→usuario, una vez hecho, no se puede cambiar de otra forma.
/// <para>
/// Reglas: nadie puede borrar su propia cuenta, a un Administrador solo lo borra otro (403 <c>solo_administrador</c>), nunca
/// se deja el sistema sin un Administrador activo, y si el usuario ya figura en algún registro del negocio no se borra (hay que desactivarlo, para
/// no perder quién hizo qué). Su bandeja de notificaciones se borra junto con él;
/// en la auditoría queda quién lo eliminó.
/// </para>
/// </summary>
public sealed class EliminarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    /// <returns>El id del usuario eliminado.</returns>
    public Task<Resultado<Guid>> HandleAsync(EliminarUsuarioCommand comando, CancellationToken ct) =>
        usuarios.EjecutarConAccesosBloqueadosAsync(token => EliminarAsync(comando, token), ct);

    private async Task<Resultado<Guid>> EliminarAsync(EliminarUsuarioCommand comando, CancellationToken ct)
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

        // Mismas reglas que al desactivar o degradar.
        var quien = await ReglasDeAcceso.QuienCambiaAsync(usuarios, usuarioActual, ct);
        var prohibido = ReglasDeAcceso.ExigirParaTocarA(usuario, quien)
            ?? await ReglasDeAcceso.ExigirQueQuedeAlguienAsync(
                usuarios, usuario, sigueSiendoAdministrador: false, sigueGestionando: false, ct);
        if (prohibido is not null)
        {
            return Resultado<Guid>.Falla(prohibido);
        }

        if (await usuarios.TieneActividadAsync(usuario.Id, ct))
        {
            return Resultado<Guid>.Falla(
                TipoError.Conflicto,
                "usuario_con_historial",
                "Este usuario ya tiene actividad registrada. Desactivalo en lugar de eliminarlo.");
        }

        new AuditoriaDeUsuario(auditoria, local, usuarioActual, reloj)
            .Registrar(usuario.Id, AuditoriaDeUsuario.Foto.De(usuario), null);
        await usuarios.EliminarAsync(usuario, ct);
        await usuarios.GuardarCambiosAsync(ct);
        return Resultado<Guid>.Ok(usuario.Id);
    }
}
