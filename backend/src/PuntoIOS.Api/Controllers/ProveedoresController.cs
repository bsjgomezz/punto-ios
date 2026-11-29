using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Features.Proveedores;
using PuntoIOS.Application.Features.Proveedores.BuscarProveedores;
using PuntoIOS.Application.Features.Proveedores.CrearProveedor;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

public sealed record CrearProveedorRequest(string? Nombre);

/// <summary>
/// Proveedores de repuestos del local. Por ahora solo se buscan y se dan de alta desde el presupuesto, así que piden el
/// mismo permiso que crear versiones del presupuesto.
/// </summary>
[ApiController]
[Route("api/v1/proveedores")]
public sealed class ProveedoresController(BuscarProveedoresHandler buscarProveedores, CrearProveedorHandler crearProveedor) : ControllerBase
{
    /// <summary>
    /// Hasta 20 proveedores cuyo nombre contiene <c>buscar</c>, sin importar mayúsculas ni tildes. Sin texto, los
    /// primeros 20 por orden alfabético.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.PresupuestosGestionar)]
    public async Task<ActionResult<IReadOnlyList<ProveedorDto>>> Buscar([FromQuery] string? buscar, CancellationToken ct) =>
        Ok(await buscarProveedores.HandleAsync(buscar, ct));

    /// <summary>
    /// Da de alta un proveedor (201). Si ya hay uno con el mismo nombre, sin importar mayúsculas, tildes ni espacios de
    /// más, responde 409 <c>proveedor_existente</c> con el existente en <c>proveedor</c> ({ id, nombre }).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Permisos.PresupuestosGestionar)]
    public async Task<ActionResult<ProveedorDto>> Crear(CrearProveedorRequest request, CancellationToken ct)
    {
        var resultado = await crearProveedor.HandleAsync(new CrearProveedorCommand(request.Nombre), ct);
        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : resultado.Error!.ToProblem();
    }
}
