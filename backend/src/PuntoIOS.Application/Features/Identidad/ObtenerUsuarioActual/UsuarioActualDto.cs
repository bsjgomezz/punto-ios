namespace PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual;

/// <summary>
/// Quién está usando la app. <c>Nombre</c>: el que le dio el administrador (o, si la cuenta no está registrada, el de
/// Firebase). <c>Rol</c>: nombre del rol; null si la cuenta no está habilitada.
/// </summary>
public sealed record UsuarioActualDto(
    string Uid,
    string? Email,
    bool EmailVerificado,
    string? Nombre,
    Guid? UsuarioId,
    string? Rol,
    IReadOnlyList<string> Permisos);
