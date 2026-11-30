using System.Globalization;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad;

public sealed record UsuarioDto(
    Guid Id,
    string Email,
    string Nombre,
    bool Activo,
    Guid RolId,
    string Rol,
    bool Vinculado,
    DateTimeOffset CreadoEn,
    DateTimeOffset? UltimoIngresoEn)
{
    public static UsuarioDto Desde(Usuario u) =>
        new(u.Id, u.Email, u.Nombre, u.Activo, u.RolId, u.Rol.Nombre, u.FirebaseUid is not null, u.CreadoEn, u.UltimoIngresoEn);
}

/// <summary>Rol que ve el panel. <c>Version</c> es el valor de <c>xmin</c> y viaja como texto en JSON.</summary>
public sealed record RolDto(
    Guid Id,
    string Nombre,
    string Descripcion,
    bool EsDeSistema,
    bool EsAdministrador,
    IReadOnlyList<string> Permisos,
    int CantidadUsuarios,
    string Version)
{
    public static RolDto Desde(Rol r, int cantidadUsuarios) =>
        new(
            r.Id,
            r.Nombre,
            r.Descripcion,
            r.EsDeSistema,
            r.EsAdministrador,
            r.CodigosDePermisos(),
            cantidadUsuarios,
            r.Version.ToString(CultureInfo.InvariantCulture));
}
