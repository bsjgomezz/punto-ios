using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.IdentificarUsuario;

public enum EstadoIdentificacion
{
    Autorizado,
    NoRegistrado,
    Desactivado,
}

/// <summary>Usuario local habilitado. <c>Nombre</c>: el que le dio el administrador al registrarlo.</summary>
public sealed record UsuarioAutorizado(Guid Id, string Rol, IReadOnlyList<string> Permisos, string? Nombre = null);

public sealed record ResultadoIdentificacion(EstadoIdentificacion Estado, UsuarioAutorizado? Usuario)
{
    public static ResultadoIdentificacion NoRegistrado { get; } = new(EstadoIdentificacion.NoRegistrado, null);

    public static ResultadoIdentificacion Desactivado { get; } = new(EstadoIdentificacion.Desactivado, null);
}

/// <summary>
/// Caso de uso: relaciona la identidad de Firebase con un usuario local registrado.
/// Primero busca por uid; si no está vinculado todavía, busca por email (solo si Firebase lo verificó)
/// y lo vincula. Quien no está registrado o está desactivado no obtiene permisos.
/// <para>
/// Si la cuenta no está registrada y Firebase informa un email (verificado o no), queda una solicitud de acceso
/// para que un administrador la habilite. Es un efecto secundario de mejor esfuerzo: si falla, la respuesta sigue
/// siendo "no registrado".
/// </para>
/// </summary>
public sealed class IdentificarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    ISolicitudAccesoRepositorio solicitudes,
    TimeProvider reloj)
{
    /// <summary>
    /// Tope de solicitudes guardadas: cualquiera puede crear cuentas de Firebase, así que no se acumulan sin límite.
    /// Alcanzado el tope no se registran cuentas nuevas (las existentes se siguen actualizando).
    /// </summary>
    public const int MaximoSolicitudesGuardadas = 200;

    private static readonly TimeSpan IntervaloRegistroIngreso = TimeSpan.FromMinutes(15);

    public async Task<ResultadoIdentificacion> HandleAsync(CurrentUser identidad, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorFirebaseUidAsync(identidad.Uid, ct);

        if (usuario is null)
        {
            if (!identidad.EmailVerified || string.IsNullOrWhiteSpace(identidad.Email))
            {
                return await NoRegistradoAsync(identidad, ct);
            }

            usuario = await usuarios.ObtenerPorEmailAsync(Usuario.NormalizarEmail(identidad.Email), ct);

            // Si ese email ya está vinculado a otro uid de Firebase, no se reasigna.
            if (usuario is null || usuario.FirebaseUid is not null)
            {
                return await NoRegistradoAsync(identidad, ct);
            }

            if (!usuario.Activo)
            {
                return ResultadoIdentificacion.Desactivado;
            }

            usuario.VincularFirebase(identidad.Uid, reloj.GetUtcNow());
            await usuarios.GuardarCambiosAsync(ct);
        }
        else
        {
            if (!usuario.Activo)
            {
                return ResultadoIdentificacion.Desactivado;
            }

            // Se identifica en cada solicitud: el último ingreso se actualiza como mucho cada 15 minutos.
            var ahora = reloj.GetUtcNow();
            if (usuario.UltimoIngresoEn is null || ahora - usuario.UltimoIngresoEn > IntervaloRegistroIngreso)
            {
                usuario.RegistrarIngreso(ahora);
                await usuarios.GuardarCambiosAsync(ct);
            }
        }

        return new ResultadoIdentificacion(
            EstadoIdentificacion.Autorizado,
            new UsuarioAutorizado(usuario.Id, usuario.Rol.Nombre, usuario.Rol.CodigosDePermisos(), usuario.Nombre));
    }

    private async Task<ResultadoIdentificacion> NoRegistradoAsync(CurrentUser identidad, CancellationToken ct)
    {
        await RegistrarSolicitudAsync(identidad, ct);
        return ResultadoIdentificacion.NoRegistrado;
    }

    /// <summary>
    /// Crea o actualiza (por uid) la solicitud de acceso de la cuenta. Para no escribir en cada solicitud HTTP, una
    /// existente solo se actualiza si cambiaron sus datos (p. ej. ya verificó el email) o pasaron 15 minutos.
    /// </summary>
    private async Task RegistrarSolicitudAsync(CurrentUser identidad, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identidad.Email))
        {
            return;
        }

        var email = Usuario.NormalizarEmail(identidad.Email);
        if (email.Length > SolicitudAcceso.LargoMaximoEmail || identidad.Uid.Length > SolicitudAcceso.LargoMaximoFirebaseUid)
        {
            return;
        }

        try
        {
            var ahora = reloj.GetUtcNow();
            var solicitud = await solicitudes.ObtenerPorFirebaseUidAsync(identidad.Uid, ct);
            if (solicitud is null)
            {
                if (await solicitudes.ContarAsync(ct) >= MaximoSolicitudesGuardadas)
                {
                    return;
                }

                solicitudes.Agregar(SolicitudAcceso.Registrar(identidad.Uid, email, identidad.EmailVerified, identidad.Name, ahora));
            }
            else if (solicitud.Difiere(email, identidad.EmailVerified, identidad.Name)
                     || ahora - solicitud.UltimaVezEn > IntervaloRegistroIngreso)
            {
                solicitud.Refrescar(email, identidad.EmailVerified, identidad.Name, ahora);
            }
            else
            {
                return;
            }

            await solicitudes.GuardarCambiosAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Mejor esfuerzo: el adaptador de persistencia ya registró la falla en el log. Una solicitud de acceso que
            // no se pudo guardar no puede convertir el 403 de "no registrado" en un error del servidor.
        }
    }
}
