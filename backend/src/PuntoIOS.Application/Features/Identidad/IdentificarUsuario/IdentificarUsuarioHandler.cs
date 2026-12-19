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
/// y lo vincula. Si al buscar por email ya aparece vinculado a este mismo uid (otra solicitud simultánea del primer
/// ingreso lo vinculó entre las dos lecturas) se lo autoriza igual: antes eso daba 403. Quien no está registrado o está desactivado no obtiene permisos.
/// Las cuentas que no son personal se atienden en <c>ObtenerSesion</c>; acá no se crea ni se actualiza nada por ellas.
/// </summary>
public sealed class IdentificarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    TimeProvider reloj)
{
    private static readonly TimeSpan IntervaloRegistroIngreso = TimeSpan.FromMinutes(15);

    public async Task<ResultadoIdentificacion> HandleAsync(CurrentUser identidad, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorFirebaseUidAsync(identidad.Uid, ct);

        if (usuario is null)
        {
            if (!identidad.EmailVerified || string.IsNullOrWhiteSpace(identidad.Email))
            {
                return ResultadoIdentificacion.NoRegistrado;
            }

            usuario = await usuarios.ObtenerPorEmailAsync(Usuario.NormalizarEmail(identidad.Email), ct);

            // Si ese email ya está vinculado a OTRO uid de Firebase, no se reasigna. Si está vinculado a ESTE uid es que
            // otra solicitud del mismo usuario lo vinculó entre las dos lecturas (el primer ingreso dispara varias
            // solicitudes a la vez): es el mismo usuario y se lo autoriza, sin volver a escribir.
            if (usuario is null || (usuario.FirebaseUid is not null && usuario.FirebaseUid != identidad.Uid))
            {
                return ResultadoIdentificacion.NoRegistrado;
            }

            if (!usuario.Activo)
            {
                return ResultadoIdentificacion.Desactivado;
            }

            if (usuario.FirebaseUid is null)
            {
                usuario.VincularFirebase(identidad.Uid, reloj.GetUtcNow());
                await usuarios.GuardarCambiosAsync(ct);
            }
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
}
