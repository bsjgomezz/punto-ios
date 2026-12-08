using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Proveedores;
using PuntoIOS.Application.Features.Proveedores.BuscarProveedores;
using PuntoIOS.Application.Features.Proveedores.CrearProveedor;
using PuntoIOS.Application.Features.Proveedores.GestionarProveedores;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Alta de un proveedor. <c>Nombre</c>: obligatorio, hasta 100. <c>Telefono</c>: hasta 30 (opcional). <c>Nota</c>: hasta
/// 500 (opcional).
/// </summary>
public sealed record CrearProveedorRequest(string? Nombre, string? Telefono = null, string? Nota = null);

/// <summary>Edición de un proveedor (reemplazo total): nombre obligatorio; teléfono y nota vacíos se borran.</summary>
public sealed record ActualizarProveedorRequest(string? Nombre, string? Telefono = null, string? Nota = null);

/// <summary>
/// Proveedores del local. La búsqueda (<c>GET</c>, solo activos) y el alta rápida siguen sirviendo al presupuesto con
/// presupuestos.gestionar; la gestión (S29b) pide compras.ver para listar y ver y compras.gestionar para dar de alta,
/// editar, dar de baja y volver a dar de alta. Todo cambio queda auditado (entidad <c>proveedor</c>).
/// </summary>
[ApiController]
[Route("api/v1/proveedores")]
public sealed class ProveedoresController(
    BuscarProveedoresHandler buscarProveedores,
    CrearProveedorHandler crearProveedor,
    ListarProveedoresHandler listarProveedores,
    ObtenerProveedorHandler obtenerProveedor,
    ActualizarProveedorHandler actualizarProveedor,
    CambiarActividadDeProveedorHandler cambiarActividad) : ControllerBase
{
    /// <summary>
    /// Hasta 20 proveedores ACTIVOS cuyo nombre contiene <c>buscar</c>, sin importar mayúsculas ni tildes. Sin texto, los
    /// primeros 20 por orden alfabético. Para el presupuesto.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.PresupuestosGestionar)]
    public async Task<ActionResult<IReadOnlyList<ProveedorDto>>> Buscar([FromQuery] string? buscar, CancellationToken ct) =>
        Ok(await buscarProveedores.HandleAsync(buscar, ct));

    /// <summary>
    /// Listado paginado por orden alfabético (S29b). <c>buscar</c>: parte del nombre, sin importar mayúsculas ni tildes;
    /// <c>incluirInactivos=true</c>: también los dados de baja.
    /// </summary>
    [HttpGet("listado")]
    [Authorize(Policy = Permisos.ComprasVer)]
    public async Task<ActionResult<PagedResult<ProveedorDto>>> Listar(
        [FromQuery] string? buscar,
        [FromQuery] bool? incluirInactivos,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        Ok(await listarProveedores.HandleAsync(
            new ListarProveedoresQuery(buscar, incluirInactivos == true, new PageRequest(page, pageSize)), ct));

    /// <summary>Ficha del proveedor (activo o no). 404 <c>proveedor_inexistente</c>.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permisos.ComprasVer)]
    public async Task<ActionResult<ProveedorDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtenerProveedor.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Da de alta un proveedor (201), con teléfono y nota opcionales. Si ya hay uno con el mismo nombre, sin importar
    /// mayúsculas, tildes ni espacios de más, responde 409 <c>proveedor_existente</c> con el existente en <c>proveedor</c>.
    /// Pide presupuestos.gestionar (alta rápida desde el presupuesto) o compras.gestionar.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Politicas.ProveedoresAlta)]
    public async Task<ActionResult<ProveedorDto>> Crear(CrearProveedorRequest request, CancellationToken ct)
    {
        var resultado = await crearProveedor.HandleAsync(
            new CrearProveedorCommand(request.Nombre, request.Telefono, request.Nota), ct);
        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>Edita el proveedor. 409 <c>proveedor_existente</c> si el nombre nuevo ya es de otro.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permisos.ComprasGestionar)]
    public async Task<ActionResult<ProveedorDto>> Actualizar(Guid id, ActualizarProveedorRequest request, CancellationToken ct)
    {
        var resultado = await actualizarProveedor.HandleAsync(
            new ActualizarProveedorCommand(id, request.Nombre, request.Telefono, request.Nota), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Baja lógica: deja de salir en la búsqueda y no se le puede comprar. 409 <c>proveedor_ya_inactivo</c>.</summary>
    [HttpPost("{id:guid}/baja")]
    [Authorize(Policy = Permisos.ComprasGestionar)]
    public async Task<ActionResult<ProveedorDto>> DarDeBaja(Guid id, CancellationToken ct)
    {
        var resultado = await cambiarActividad.HandleAsync(id, activo: false, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Vuelve a dar de alta un proveedor dado de baja. 409 <c>proveedor_ya_activo</c>.</summary>
    [HttpPost("{id:guid}/alta")]
    [Authorize(Policy = Permisos.ComprasGestionar)]
    public async Task<ActionResult<ProveedorDto>> DarDeAlta(Guid id, CancellationToken ct)
    {
        var resultado = await cambiarActividad.HandleAsync(id, activo: true, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
