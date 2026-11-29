using PuntoIOS.Application.Common.Security;

namespace PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual;

/// <summary>
/// Caso de uso: devuelve la identidad y el rol del usuario autenticado en la solicitud actual. El nombre es el que le
/// dio el administrador al registrarlo; si no está registrado, el de su cuenta de Firebase (si tiene).
/// </summary>
public sealed class ObtenerUsuarioActualHandler(ICurrentUserAccessor currentUser)
{
    public UsuarioActualDto? Handle()
    {
        var user = currentUser.GetCurrentUser();
        return user is null
            ? null
            : new UsuarioActualDto(
                user.Uid,
                user.Email,
                user.EmailVerified,
                user.NombreUsuario ?? user.Name,
                user.UsuarioId,
                user.Rol,
                user.Permisos ?? []);
    }
}
