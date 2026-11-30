using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Application.Features.Identidad.ActualizarRol;
using PuntoIOS.Application.Features.Identidad.CrearRol;
using PuntoIOS.Application.Features.Identidad.EliminarRol;
using PuntoIOS.Application.Features.Identidad.ListarPermisos;
using PuntoIOS.Application.Features.Identidad.ListarRoles;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

public sealed record CrearRolRequest(string Nombre, string Descripcion, IReadOnlyList<string> Permisos);

public sealed record ActualizarRolRequest(
    string Nombre,
    string Descripcion,
    IReadOnlyList<string> Permisos,
    string Version);

[ApiController]
[Route("api/v1/roles")]
public sealed class RolesController(
    ListarRolesHandler listar,
    ListarPermisosHandler listarPermisos,
    CrearRolHandler crear,
    ActualizarRolHandler actualizar,
    EliminarRolHandler eliminar) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permisos.RolesVer)]
    public async Task<ActionResult<IReadOnlyList<RolDto>>> Listar(CancellationToken ct) =>
        Ok(await listar.HandleAsync(ct));

    /// <summary>Catálogo de permisos agrupado, con la descripción en castellano de cada uno.</summary>
    [HttpGet("permisos")]
    [Authorize(Policy = Permisos.RolesVer)]
    public ActionResult<IReadOnlyList<GrupoPermisosDto>> PermisosCatalogo() =>
        Ok(listarPermisos.Handle());

    [HttpPost]
    [Authorize(Policy = Permisos.RolesGestionar)]
    public async Task<ActionResult<RolDto>> Crear(CrearRolRequest request, CancellationToken ct)
    {
        var resultado = await crear.HandleAsync(
            new CrearRolCommand(request.Nombre, request.Descripcion, request.Permisos), ct);
        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permisos.RolesGestionar)]
    public async Task<ActionResult<RolDto>> Actualizar(
        Guid id,
        ActualizarRolRequest request,
        CancellationToken ct)
    {
        var resultado = await actualizar.HandleAsync(
            new ActualizarRolCommand(id, request.Nombre, request.Descripcion, request.Permisos, request.Version), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permisos.RolesGestionar)]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken ct)
    {
        var resultado = await eliminar.HandleAsync(new EliminarRolCommand(id), ct);
        return resultado.EsExitoso ? NoContent() : resultado.Error!.ToProblem();
    }
}
