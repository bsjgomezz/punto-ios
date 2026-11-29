namespace PuntoIOS.Application.Common.Security;

/// <summary>
/// Usuario autenticado de la solicitud actual. Uid, email y nombre (<c>Name</c>) vienen de Firebase;
/// UsuarioId, Rol, Permisos y <c>NombreUsuario</c> (el nombre que le dio el administrador) vienen del usuario local
/// (null si no está registrado).
/// </summary>
public sealed record CurrentUser(
    string Uid,
    string? Email,
    bool EmailVerified,
    string? Name,
    Guid? UsuarioId = null,
    string? Rol = null,
    IReadOnlyList<string>? Permisos = null,
    string? NombreUsuario = null);
