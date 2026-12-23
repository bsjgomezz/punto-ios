using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Common.Validation;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Comun;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.RegistrarUsuario;

public sealed record RegistrarUsuarioCommand(string Email, string Nombre, Guid RolId);

/// <summary>
/// Da de alta un usuario por email. Podrá ingresar cuando inicie sesión con ese email verificado.
/// Las cuentas de cliente con ese email siguen existiendo; solo dejan de figurar en el listado al ser personal.
/// El rol lo limita <see cref="ReglasDeAcceso"/> (403 <c>solo_administrador</c> o <c>rol_con_mas_permisos</c>) y el alta queda
/// en la auditoría.
/// </summary>
public sealed class RegistrarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<UsuarioDto>> HandleAsync(RegistrarUsuarioCommand comando, CancellationToken ct) =>
        usuarios.EjecutarConAccesosBloqueadosAsync(token => RegistrarAsync(comando, token), ct);

    private async Task<Resultado<UsuarioDto>> RegistrarAsync(RegistrarUsuarioCommand comando, CancellationToken ct)
    {
        var email = Usuario.NormalizarEmail(comando.Email);
        if (!EmailValidator.EsValido(email))
        {
            return Resultado<UsuarioDto>.Falla(TipoError.Validacion, "email_invalido", "El email no es válido.");
        }

        if (string.IsNullOrWhiteSpace(comando.Nombre))
        {
            return Resultado<UsuarioDto>.Falla(TipoError.Validacion, "nombre_obligatorio", "El nombre es obligatorio.");
        }

        var rol = await roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
        {
            return Resultado<UsuarioDto>.Falla(TipoError.Validacion, "rol_inexistente", "El rol indicado no existe.");
        }

        var quien = await ReglasDeAcceso.QuienCambiaAsync(usuarios, usuarioActual, ct);
        if (ReglasDeAcceso.ExigirParaDar(rol, quien) is { } prohibido)
        {
            return Resultado<UsuarioDto>.Falla(prohibido);
        }

        if (await usuarios.ObtenerPorEmailAsync(email, ct) is not null)
        {
            return Resultado<UsuarioDto>.Falla(TipoError.Conflicto, "email_duplicado", "Ya existe un usuario con ese email.");
        }

        var usuario = Usuario.Registrar(email, comando.Nombre, rol, reloj.GetUtcNow());
        usuarios.Agregar(usuario);
        new AuditoriaDeUsuario(auditoria, local, usuarioActual, reloj)
            .Registrar(usuario.Id, null, AuditoriaDeUsuario.Foto.De(usuario));
        await usuarios.GuardarCambiosAsync(ct);

        return Resultado<UsuarioDto>.Ok(UsuarioDto.Desde(usuario));
    }
}
