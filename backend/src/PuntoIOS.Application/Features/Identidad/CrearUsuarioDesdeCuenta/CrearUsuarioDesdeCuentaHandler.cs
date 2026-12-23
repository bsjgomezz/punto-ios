using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Comun;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.CrearUsuarioDesdeCuenta;

/// <summary>El nombre para el personal puede venir del formulario, del que informó Firebase o del email.</summary>
public sealed record CrearUsuarioDesdeCuentaCommand(Guid CuentaId, Guid RolId, string? Nombre);

/// <summary>
/// Pasa una cuenta de cliente a personal creando el usuario ya vinculado a su uid de Firebase y su email.
/// La cuenta se conserva: si el usuario se elimina o desactiva, esa persona vuelve a ser cliente.
/// Con el email sin verificar responde 409 <c>email_sin_verificar</c>: cualquiera puede abrir una cuenta con un email ajeno,
/// y acá quedaría adentro sin haber demostrado que es suyo. El rol lo limita <see cref="ReglasDeAcceso"/>.
/// </summary>
public sealed class CrearUsuarioDesdeCuentaHandler(
    ICuentaClienteRepositorio cuentas,
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<UsuarioDto>> HandleAsync(CrearUsuarioDesdeCuentaCommand comando, CancellationToken ct) =>
        usuarios.EjecutarConAccesosBloqueadosAsync(token => CrearAsync(comando, token), ct);

    private async Task<Resultado<UsuarioDto>> CrearAsync(CrearUsuarioDesdeCuentaCommand comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
        {
            return Resultado<UsuarioDto>.Falla(
                TipoError.NoEncontrado, "cuenta_inexistente", "La cuenta de cliente no existe.");
        }

        var rol = await roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
        {
            return Resultado<UsuarioDto>.Falla(
                TipoError.EntidadNoProcesable, "rol_inexistente", "El rol indicado no existe.");
        }

        var quien = await ReglasDeAcceso.QuienCambiaAsync(usuarios, usuarioActual, ct);
        if (ReglasDeAcceso.ExigirParaDar(rol, quien) is { } prohibido)
        {
            return Resultado<UsuarioDto>.Falla(prohibido);
        }

        // Se comprueba otra vez contra la base, aunque la cuenta viniera de un listado que ya excluía al personal.
        if (await usuarios.ObtenerPorFirebaseUidAsync(cuenta.FirebaseUid, ct) is not null
            || (!string.IsNullOrEmpty(cuenta.Email)
                && await usuarios.ObtenerPorEmailAsync(cuenta.Email, ct) is not null))
        {
            return Resultado<UsuarioDto>.Falla(
                TipoError.Conflicto, "ya_es_personal", "Esa cuenta ya pertenece al personal.");
        }

        if (string.IsNullOrWhiteSpace(cuenta.Email))
        {
            return Resultado<UsuarioDto>.Falla(
                TipoError.EntidadNoProcesable, "email_obligatorio", "La cuenta no tiene email y no se puede dar de alta como personal.");
        }

        if (!cuenta.EmailVerificado)
        {
            return Resultado<UsuarioDto>.Falla(
                TipoError.Conflicto,
                "email_sin_verificar",
                "Esa persona todavía no verificó su email. Pedile que lo verifique y vuelva a entrar antes de darle acceso.");
        }

        var nombre = NormalizarNombre(comando.Nombre) ?? NormalizarNombre(cuenta.Nombre) ?? cuenta.Email;
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Resultado<UsuarioDto>.Falla(
                TipoError.EntidadNoProcesable, "nombre_obligatorio", "No hay un nombre para el usuario.");
        }

        var ahora = reloj.GetUtcNow();
        var usuario = Usuario.Registrar(cuenta.Email, nombre, rol, ahora);
        usuario.VincularFirebase(cuenta.FirebaseUid, ahora);
        usuarios.Agregar(usuario);
        new AuditoriaDeUsuario(auditoria, local, usuarioActual, reloj)
            .Registrar(usuario.Id, null, AuditoriaDeUsuario.Foto.De(usuario));

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            "cuenta_cliente",
            cuenta.Id,
            "paso_a_personal",
            usuarioId,
            ahora,
            [
                new CambioDeCampo("cuenta", cuenta.FirebaseUid, usuario.Id.ToString()),
                new CambioDeCampo("email", null, AuditoriaDeUsuario.EnmascararEmail(usuario.Email)),
                new CambioDeCampo("rol", null, rol.Nombre),
                new CambioDeCampo("nombre", cuenta.Nombre, usuario.Nombre),
            ]));
        await usuarios.GuardarCambiosAsync(ct);

        return Resultado<UsuarioDto>.Ok(UsuarioDto.Desde(usuario));
    }

    private static string? NormalizarNombre(string? nombre) =>
        string.IsNullOrWhiteSpace(nombre) ? null : nombre.Trim();
}
