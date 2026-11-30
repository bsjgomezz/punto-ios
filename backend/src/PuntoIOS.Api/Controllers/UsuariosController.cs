using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Application.Features.Identidad.ActualizarUsuario;
using PuntoIOS.Application.Features.Identidad.CrearUsuarioDesdeCuenta;
using PuntoIOS.Application.Features.Identidad.EliminarUsuario;
using PuntoIOS.Application.Features.Identidad.ListarCuentasCliente;
using PuntoIOS.Application.Features.Identidad.ListarUsuarios;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Identidad.RegistrarUsuario;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

public sealed record RegistrarUsuarioRequest(string Email, string Nombre, Guid RolId);

public sealed record ActualizarUsuarioRequest(Guid? RolId, bool? Activo);

public sealed record CrearUsuarioDesdeCuentaRequest(Guid RolId, string? Nombre);

[ApiController]
[Route("api/v1/usuarios")]
public sealed class UsuariosController(
    ListarUsuariosHandler listar,
    RegistrarUsuarioHandler registrar,
    ActualizarUsuarioHandler actualizar,
    EliminarUsuarioHandler eliminar,
    ListarCuentasClienteHandler listarCuentas,
    CrearUsuarioDesdeCuentaHandler crearDesdeCuenta) : ControllerBase
{
    /// <summary>Tamaño máximo propio de este listado (más estricto que el tope general de <see cref="PageRequest"/>).</summary>
    private const int TamanoMaximoCuentas = 50;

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
    /// Cuentas de Firebase que no son personal: búsqueda por email o nombre, paginado (20 por página, máximo 50) y
    /// orden por la lista blanca <c>creada</c>, <c>ultimoingreso</c>, <c>email</c> o <c>nombre</c>.
    /// </summary>
    [HttpGet("cuentas-cliente")]
    [Authorize(Policy = Permisos.UsuariosGestionar)]
    public async Task<ActionResult<PagedResult<CuentaClienteDto>>> ListarCuentasCliente(
        [FromQuery] string buscar = "",
        [FromQuery] int pagina = 1,
        [FromQuery] int tamano = PageRequest.DefaultPageSize,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default) =>
        Ok(await listarCuentas.HandleAsync(
            buscar,
            new PageRequest(pagina, Math.Min(tamano, TamanoMaximoCuentas)),
            OrdenCuentasCliente.OpcionesOrden.Desde(sortBy, sortDirection),
            ct));

    /// <summary>Pasa una cuenta de cliente a personal: 404 si no existe, 409 si ya es personal, 422 si el rol no existe.</summary>
    [HttpPost("desde-cuenta/{cuentaId:guid}")]
    [Authorize(Policy = Permisos.UsuariosGestionar)]
    public async Task<ActionResult<UsuarioDto>> CrearDesdeCuenta(
        Guid cuentaId,
        CrearUsuarioDesdeCuentaRequest request,
        CancellationToken ct)
    {
        var resultado = await crearDesdeCuenta.HandleAsync(
            new CrearUsuarioDesdeCuentaCommand(cuentaId, request.RolId, request.Nombre), ct);
        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : resultado.Error!.ToProblem();
    }
}
