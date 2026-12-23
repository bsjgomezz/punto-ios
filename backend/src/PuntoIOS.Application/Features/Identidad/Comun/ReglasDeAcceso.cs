using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.Comun;

/// <summary>
/// Quién puede dar o quitar accesos. Al Administrador (el rol de fábrica, por id) solo lo maneja otro Administrador, y nadie
/// da un rol ni un permiso que no tiene: así, quien gestiona personal no puede subirse a sí mismo pasando por otra cuenta.
/// </summary>
internal static class ReglasDeAcceso
{
    public const string SoloAdministrador = "solo_administrador";
    public const string RolConMasPermisos = "rol_con_mas_permisos";
    public const string PermisoQueNoTenes = "permiso_que_no_tenes";
    public const string UltimoAdministrador = "ultimo_administrador";

    /// <summary>
    /// Quien hace el cambio, leído de la base y no de su sesión: si otro pedido le sacó el rol recién, ya no puede. Null si no
    /// se lo encuentra o está desactivado (y entonces no puede dar nada).
    /// </summary>
    public static async Task<Usuario?> QuienCambiaAsync(
        IUsuarioRepositorio usuarios, ICurrentUserAccessor usuarioActual, CancellationToken ct) =>
        usuarioActual.GetCurrentUser()?.UsuarioId is { } id
        && await usuarios.ObtenerPorIdAsync(id, ct) is { Activo: true } usuario
            ? usuario
            : null;

    /// <summary>403 si el usuario es Administrador y quien lo cambia no.</summary>
    public static Error? ExigirParaTocarA(Usuario usuario, Usuario? quien) =>
        usuario.Rol.EsAdministrador && quien?.Rol.EsAdministrador != true ? FaltaSerAdministrador() : null;

    /// <summary>403 si el rol es Administrador y quien lo da no, o si trae permisos que quien lo da no tiene.</summary>
    public static Error? ExigirParaDar(Rol rol, Usuario? quien)
    {
        if (quien?.Rol.EsAdministrador == true)
        {
            return null;
        }

        if (rol.EsAdministrador)
        {
            return FaltaSerAdministrador();
        }

        return rol.CodigosDePermisos().Any(p => quien?.Rol.Concede(p) != true)
            ? new Error(TipoError.Prohibido, RolConMasPermisos, "No podés dar un rol con permisos que vos no tenés.")
            : null;
    }

    /// <summary>403 si alguno de los permisos que se agregan a un rol no lo tiene quien lo edita.</summary>
    public static Error? ExigirPermisos(IEnumerable<string> agregados, ICurrentUserAccessor usuarioActual)
    {
        var propios = usuarioActual.GetCurrentUser()?.Permisos ?? [];
        var ajeno = agregados.Except(propios, StringComparer.Ordinal).Order(StringComparer.Ordinal).FirstOrDefault();
        return ajeno is null
            ? null
            : new Error(
                TipoError.Prohibido,
                PermisoQueNoTenes,
                "No podés dar permisos que vos no tenés.",
                new Dictionary<string, object?> { ["permiso"] = ajeno });
    }

    /// <summary>
    /// 409 si sacar a este usuario (o su acceso) deja el sistema sin un Administrador activo o sin nadie que gestione usuarios.
    /// Va con los accesos bloqueados: dos pedidos a la vez no se cuentan mutuamente.
    /// </summary>
    public static async Task<Error?> ExigirQueQuedeAlguienAsync(
        IUsuarioRepositorio usuarios, Usuario usuario, bool sigueSiendoAdministrador, bool sigueGestionando, CancellationToken ct)
    {
        if (!usuario.Activo)
        {
            return null;
        }

        var seVaElUltimoAdministrador = usuario.Rol.EsAdministrador && !sigueSiendoAdministrador
            && await usuarios.ContarActivosConRolAsync(RolesDeSistema.AdministradorId, ct) <= 1;
        var seVaElUltimoQueGestiona = usuario.Rol.Concede(Permisos.UsuariosGestionar) && !sigueGestionando
            && await usuarios.ContarActivosConPermisoAsync(Permisos.UsuariosGestionar, ct) <= 1;
        return seVaElUltimoAdministrador || seVaElUltimoQueGestiona
            ? new Error(TipoError.Conflicto, UltimoAdministrador, "No se puede dejar el sistema sin un Administrador activo.")
            : null;
    }

    private static Error FaltaSerAdministrador() =>
        new(TipoError.Prohibido, SoloAdministrador, "Solo un Administrador puede dar, cambiar o quitar el acceso de otro Administrador.");
}
