using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.Comun;

/// <summary>
/// Deja constancia de quién dio de alta, cambió o eliminó a alguien del personal. Solo guarda lo que cambió, y el email a
/// medias: alcanza para reconocerlo aunque el usuario ya no exista.
/// </summary>
internal sealed class AuditoriaDeUsuario(
    IAuditoriaRepositorio auditoria, ILocalActual local, ICurrentUserAccessor usuarioActual, TimeProvider reloj)
{
    /// <summary>Cómo estaba el usuario en un momento (los datos que importan para el acceso).</summary>
    public sealed record Foto(string Nombre, string Email, string Rol, bool Activo)
    {
        public static Foto De(Usuario u) => new(u.Nombre, EnmascararEmail(u.Email), u.Rol.Nombre, u.Activo);
    }

    /// <summary>Sin <paramref name="antes"/> es un alta; sin <paramref name="despues"/>, una eliminación. Si nada cambió, no anota.</summary>
    public void Registrar(Guid usuarioId, Foto? antes, Foto? despues)
    {
        var cambios = new List<CambioDeCampo>
        {
            new("nombre", antes?.Nombre, despues?.Nombre),
            new("email", antes?.Email, despues?.Email),
            new("rol", antes?.Rol, despues?.Rol),
            new("activo", SiONo(antes?.Activo), SiONo(despues?.Activo)),
        }.Where(c => c.Anterior != c.Nuevo).ToList();
        if (cambios.Count == 0)
        {
            return;
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Usuario,
            usuarioId,
            antes is null ? AccionesAuditadas.Creado : despues is null ? AccionesAuditadas.Eliminado : AccionesAuditadas.Editado,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow(),
            cambios));
    }

    /// <summary>"ana.perez@gmail.com" → "an***@gmail.com".</summary>
    public static string EnmascararEmail(string email)
    {
        var arroba = email.LastIndexOf('@');
        return arroba <= 0 ? "***" : $"{email[..Math.Min(2, arroba)]}***{email[arroba..]}";
    }

    private static string? SiONo(bool? valor) => valor is { } v ? (v ? "si" : "no") : null;
}
