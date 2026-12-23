using System.Globalization;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Comun;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.ActualizarRol;

public sealed record ActualizarRolCommand(
    Guid RolId,
    string Nombre,
    string Descripcion,
    IReadOnlyList<string> Permisos,
    string Version);

/// <summary>
/// Renombra un rol y reemplaza sus permisos. La versión viene del <c>xmin</c> leído por quien edita: si la fila
/// cambió entre la lectura y el guardado, se rechaza con <c>rol_modificado</c>. Quien edita solo puede agregar permisos que
/// tiene (403 <c>permiso_que_no_tenes</c>); los que el rol ya tenía se pueden conservar.
/// </summary>
public sealed class ActualizarRolHandler(
    IRolRepositorio roles,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<RolDto>> HandleAsync(ActualizarRolCommand comando, CancellationToken ct)
    {
        var rol = await roles.ObtenerPorIdAsync(comando.RolId, ct);
        if (rol is null)
        {
            return Resultado<RolDto>.Falla(
                TipoError.NoEncontrado, "rol_inexistente", "El rol no existe.");
        }

        if (!uint.TryParse(comando.Version, NumberStyles.None, CultureInfo.InvariantCulture, out var versionRecibida)
            || rol.Version != versionRecibida)
        {
            return Resultado<RolDto>.Falla(
                TipoError.Conflicto, "rol_modificado", "Otra persona cambió este rol mientras lo editabas.");
        }

        var error = ValidadorDeRol.Validar(comando.Nombre, comando.Descripcion, comando.Permisos);
        if (error is not null)
        {
            return Resultado<RolDto>.Falla(error);
        }

        var codigos = comando.Permisos.ToList();
        if (rol.EsAdministrador)
        {
            var nombreCambia = !string.Equals(comando.Nombre.Trim(), rol.Nombre, StringComparison.Ordinal);
            if (nombreCambia || Permisos.Catalogo.Keys.Except(codigos, StringComparer.Ordinal).Any())
            {
                return Resultado<RolDto>.Falla(
                    TipoError.EntidadNoProcesable,
                    "rol_administrador_protegido",
                    "El rol Administrador siempre tiene todos los permisos y no se puede renombrar.");
            }
        }

        if (!rol.EsAdministrador
            && ReglasDeAcceso.ExigirPermisos(codigos.Except(rol.CodigosDePermisos(), StringComparer.Ordinal), usuarioActual) is { } prohibido)
        {
            return Resultado<RolDto>.Falla(prohibido);
        }

        var nombreNormalizado = Rol.NormalizarNombre(comando.Nombre);
        if (await roles.ExisteNombreNormalizadoAsync(nombreNormalizado, rol.Id, ct))
        {
            return Resultado<RolDto>.Falla(
                TipoError.Conflicto, "rol_duplicado", "Ya existe un rol con ese nombre.");
        }

        var nombreAntes = rol.Nombre;
        var descripcionAntes = rol.Descripcion;
        var permisosAntes = rol.CodigosDePermisos();

        rol.Renombrar(comando.Nombre, comando.Descripcion);
        rol.ReemplazarPermisos(rol.EsAdministrador ? Permisos.Catalogo.Keys : codigos);

        AuditoriaDeRol.Registrar(
            auditoria,
            local,
            usuarioActual,
            reloj,
            rol.Id,
            AccionesAuditadas.Editado,
            nombreAntes,
            descripcionAntes,
            permisosAntes,
            rol.Nombre,
            rol.Descripcion,
            rol.CodigosDePermisos());

        try
        {
            await roles.GuardarCambiosAsync(ct);
        }
        catch (ConflictoDeConcurrenciaException)
        {
            return Resultado<RolDto>.Falla(
                TipoError.Conflicto, "rol_modificado", "Otra persona cambió este rol mientras lo editabas.");
        }
        catch (ConflictoDeNombreDeRolException)
        {
            return Resultado<RolDto>.Falla(
                TipoError.Conflicto, "rol_duplicado", "Ya existe un rol con ese nombre.");
        }

        return Resultado<RolDto>.Ok(RolDto.Desde(rol, await roles.ContarUsuariosAsync(rol.Id, ct)));
    }
}
