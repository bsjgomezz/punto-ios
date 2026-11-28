using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Application.Features.Identidad.ActualizarUsuario;
using PuntoIOS.Application.Features.Identidad.DescartarSolicitudAcceso;
using PuntoIOS.Application.Features.Identidad.EliminarUsuario;
using PuntoIOS.Application.Features.Identidad.ListarSolicitudesAcceso;
using PuntoIOS.Application.Features.Identidad.ListarUsuarios;
using PuntoIOS.Application.Features.Identidad.RegistrarUsuario;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

public sealed record RegistrarUsuarioRequest(string Email, string Nombre, Guid RolId);

public sealed record ActualizarUsuarioRequest(Guid? RolId, bool? Activo);

[ApiController]
[Route("api/v1/usuarios")]
public sealed class UsuariosController(
    ListarUsuariosHandler listar,
    RegistrarUsuarioHandler registrar,
    ActualizarUsuarioHandler actualizar,
    EliminarUsuarioHandler eliminar,
    ListarSolicitudesAccesoHandler listarSolicitudes,
    DescartarSolicitudAccesoHandler descartarSolicitud) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permisos.UsuariosVer)]
    public async Task<ActionResult<PagedResult<UsuarioDto>>> Listar(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        Ok(await listar.HandleAsync(new PageRequest(page, pageSize), ct));

    [HttpPost]
    [Authorize(Policy = Permisos.UsuariosGestionar)]
    public async Task<ActionResult<UsuarioDto>> Registrar(RegistrarUsuarioRequest request, CancellationToken ct)
    {
        var resultado = await registrar.HandleAsync(
            new RegistrarUsuarioCommand(request.Email, request.Nombre, request.RolId), ct);

        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = Permisos.UsuariosGestionar)]
    public async Task<ActionResult<UsuarioDto>> Actualizar(Guid id, ActualizarUsuarioRequest request, CancellationToken ct)
    {
        var resultado = await actualizar.HandleAsync(new ActualizarUsuarioCommand(id, request.RolId, request.Activo), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Borra la cuenta de un usuario sin actividad (204). Libera su email para registrarlo de nuevo.
    /// 404 si no existe; 409 si es la propia cuenta, si es el último administrador o si ya tiene actividad registrada.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permisos.UsuariosGestionar)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        var resultado = await eliminar.HandleAsync(new EliminarUsuarioCommand(id), ct);
        return resultado.EsExitoso ? NoContent() : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Cuentas pendientes de habilitar: quienes iniciaron sesión con Firebase y no están registrados (las más recientes
    /// primero, como mucho 100). No incluye las que ya tienen un usuario con ese email.
    /// </summary>
    [HttpGet("solicitudes")]
    [Authorize(Policy = Permisos.UsuariosGestionar)]
    public async Task<ActionResult<IReadOnlyList<SolicitudAccesoDto>>> ListarSolicitudes(CancellationToken ct) =>
        Ok(await listarSolicitudes.HandleAsync(ct));

    /// <summary>Descarta una solicitud de acceso (204); 404 si no existe.</summary>
    [HttpDelete("solicitudes/{id:guid}")]
    [Authorize(Policy = Permisos.UsuariosGestionar)]
    public async Task<IActionResult> DescartarSolicitud(Guid id, CancellationToken ct)
    {
        var resultado = await descartarSolicitud.HandleAsync(new DescartarSolicitudAccesoCommand(id), ct);
        return resultado.EsExitoso ? NoContent() : resultado.Error!.ToProblem();
    }
}
