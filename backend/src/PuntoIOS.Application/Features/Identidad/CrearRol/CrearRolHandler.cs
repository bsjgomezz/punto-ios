using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Comun;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.CrearRol;

public sealed record CrearRolCommand(string Nombre, string Descripcion, IReadOnlyList<string> Permisos);

/// <summary>
/// Alta de roles configurables. El Administrador de sistema nunca se crea por acá. Quien lo crea solo puede poner permisos
/// que tiene (403 <c>permiso_que_no_tenes</c>).
/// </summary>
public sealed class CrearRolHandler(
    IRolRepositorio roles,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<RolDto>> HandleAsync(CrearRolCommand comando, CancellationToken ct)
    {
        var error = ValidadorDeRol.Validar(comando.Nombre, comando.Descripcion, comando.Permisos);
        if (error is not null)
        {
            return Resultado<RolDto>.Falla(error);
        }

        if (ReglasDeAcceso.ExigirPermisos(comando.Permisos, usuarioActual) is { } prohibido)
        {
            return Resultado<RolDto>.Falla(prohibido);
        }

        var nombreNormalizado = Rol.NormalizarNombre(comando.Nombre);
        if (await roles.ExisteNombreNormalizadoAsync(nombreNormalizado, null, ct))
        {
            return Resultado<RolDto>.Falla(
                TipoError.Conflicto, "rol_duplicado", "Ya existe un rol con ese nombre.");
        }

        var rol = new Rol(Guid.CreateVersion7(), comando.Nombre.Trim(), comando.Descripcion.Trim(), false);
        rol.ReemplazarPermisos(comando.Permisos);
        roles.Agregar(rol);

        AuditoriaDeRol.Registrar(
            auditoria,
            local,
            usuarioActual,
            reloj,
            rol.Id,
            AccionesAuditadas.Creado,
            null,
            null,
            [],
            rol.Nombre,
            rol.Descripcion,
            rol.CodigosDePermisos());

        try
        {
            await roles.GuardarCambiosAsync(ct);
        }
        catch (ConflictoDeNombreDeRolException)
        {
            return Resultado<RolDto>.Falla(
                TipoError.Conflicto, "rol_duplicado", "Ya existe un rol con ese nombre.");
        }

        return Resultado<RolDto>.Ok(RolDto.Desde(rol, 0));
    }
}
