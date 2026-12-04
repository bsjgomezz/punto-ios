using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Clientes.ActualizarCliente;
using PuntoIOS.Application.Features.Clientes.BuscarClientes;
using PuntoIOS.Application.Features.Clientes.CrearCliente;
using PuntoIOS.Application.Features.Clientes.CuentasWeb;
using PuntoIOS.Application.Features.Clientes.HistorialCliente;
using PuntoIOS.Application.Features.Clientes.ObtenerCliente;
using PuntoIOS.Application.Features.Clientes.SeguimientoCliente;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>Equipo que trae el cliente; se guarda junto con el cliente.</summary>
public sealed record EquipoNuevoRequest(
    string? Marca,
    string? Modelo,
    string? Almacenamiento,
    string? Color,
    string? ImeiSerie);

public sealed record CrearClienteRequest(
    string? Nombre,
    string? Apellido,
    string? Telefono,
    string? Email,
    string? Direccion,
    string? Observaciones,
    bool PermitirDuplicado = false,
    EquipoNuevoRequest? Equipo = null,
    Guid? CuentaWebId = null,
    Guid? AnularClienteId = null);

/// <summary>Cuenta web que se vincula con la ficha ("tomar la ficha existente", S23.8b).</summary>
public sealed record VincularCuentaWebRequest(Guid? CuentaWebId);

public sealed record ActualizarClienteRequest(
    string? Nombre,
    string? Apellido,
    string? Telefono,
    string? Email,
    string? Direccion,
    string? Observaciones,
    bool PermitirDuplicado = false);

[ApiController]
[Route("api/v1/clientes")]
public sealed class ClientesController(
    BuscarClientesHandler buscar,
    ObtenerClienteHandler obtener,
    CrearClienteHandler crear,
    ActualizarClienteHandler actualizar,
    HistorialClienteHandler historial,
    GenerarCodigoSeguimientoHandler generarCodigo,
    ConsultarCodigoSeguimientoHandler consultarCodigo,
    ListarCuentasWebHandler listarCuentasWeb,
    ObtenerCuentaWebHandler obtenerCuentaWeb,
    VincularCuentaWebHandler vincularCuentaWeb,
    DesvincularCuentaWebHandler desvincularCuentaWeb) : ControllerBase
{
    /// <summary>Lista paginada. <c>q</c> busca por nombre, apellido, email o teléfono.</summary>
    [HttpGet]
    [Authorize(Policy = Permisos.ClientesVer)]
    public async Task<ActionResult<PagedResult<ClienteDto>>> Buscar(
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        Ok(await buscar.HandleAsync(q, new PageRequest(page, pageSize), ct));

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permisos.ClientesVer)]
    public async Task<ActionResult<ClienteDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpPost]
    [Authorize(Policy = Permisos.ClientesCrear)]
    public async Task<ActionResult<ClienteDto>> Crear(CrearClienteRequest request, CancellationToken ct)
    {
        var resultado = await crear.HandleAsync(
            new CrearClienteCommand(
                request.Nombre,
                request.Apellido,
                request.Telefono,
                request.Email,
                request.Direccion,
                request.Observaciones,
                request.PermitirDuplicado,
                request.Equipo is { } e ? new EquipoNuevo(e.Marca, e.Modelo, e.Almacenamiento, e.Color, e.ImeiSerie) : null,
                request.CuentaWebId,
                request.AnularClienteId),
            ct);

        return resultado.EsExitoso
            ? CreatedAtAction(nameof(Obtener), new { id = resultado.Valor!.Id }, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>Reemplaza los datos editables del cliente. Registra en el historial lo que cambió.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permisos.ClientesEditar)]
    public async Task<ActionResult<ClienteDto>> Actualizar(Guid id, ActualizarClienteRequest request, CancellationToken ct)
    {
        var resultado = await actualizar.HandleAsync(
            new ActualizarClienteCommand(
                id,
                request.Nombre,
                request.Apellido,
                request.Telefono,
                request.Email,
                request.Direccion,
                request.Observaciones,
                request.PermitirDuplicado),
            ct);

        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Historial de cambios del cliente, del más reciente al más antiguo.</summary>
    [HttpGet("{id:guid}/historial")]
    [Authorize(Policy = Permisos.ClientesVer)]
    public async Task<ActionResult<PagedResult<RegistroHistorialDto>>> Historial(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await historial.HandleAsync(id, new PageRequest(page, pageSize), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Genera el código de seguimiento, o lo regenera (el anterior deja de funcionar).</summary>
    [HttpPost("{id:guid}/seguimiento")]
    [Authorize(Policy = Permisos.ClientesSeguimiento)]
    public async Task<ActionResult<CodigoSeguimientoDto>> GenerarCodigo(Guid id, CancellationToken ct)
    {
        var resultado = await generarCodigo.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Cuentas web sin ficha (S23.8b): registradas en la web, que no son personal ni tienen ficha. <c>buscar</c> busca por
    /// email, nombre, apellido o teléfono. Paginado como el listado de clientes.
    /// </summary>
    [HttpGet("cuentas-web")]
    [Authorize(Policy = Permisos.ClientesVer)]
    public async Task<ActionResult<PagedResult<CuentaWebDto>>> ListarCuentasWeb(
        [FromQuery] string? buscar,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        Ok(await listarCuentasWeb.HandleAsync(buscar, new PageRequest(page, pageSize), ct));

    /// <summary>Una cuenta web (para precargar "Crear ficha"). 404 <c>cuenta_inexistente</c>.</summary>
    [HttpGet("cuentas-web/{id:guid}")]
    [Authorize(Policy = Permisos.ClientesVer)]
    public async Task<ActionResult<CuentaWebDto>> ObtenerCuentaWeb(Guid id, CancellationToken ct)
    {
        var resultado = await obtenerCuentaWeb.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Vincula la ficha con una cuenta web, sin código (S23.8b). Queda auditado en las dos.</summary>
    [HttpPost("{id:guid}/cuenta-web")]
    [Authorize(Policy = Permisos.ClientesEditar)]
    public async Task<ActionResult<ClienteDto>> VincularCuentaWeb(
        Guid id, VincularCuentaWebRequest request, CancellationToken ct)
    {
        if (request.CuentaWebId is not { } cuentaWebId)
        {
            return new Error(TipoError.Validacion, "cuenta_obligatoria", "Elegí la cuenta web.").ToProblem();
        }

        var resultado = await vincularCuentaWeb.HandleAsync(new VincularCuentaWebCommand(id, cuentaWebId), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Desvincula la ficha de su cuenta web (sin vínculo no hace nada). Queda auditado en las dos.</summary>
    [HttpDelete("{id:guid}/cuenta-web")]
    [Authorize(Policy = Permisos.ClientesEditar)]
    public async Task<ActionResult<ClienteDto>> DesvincularCuentaWeb(Guid id, CancellationToken ct)
    {
        var resultado = await desvincularCuentaWeb.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Código vigente para verlo o enviarlo. Es POST porque deja registrado quién lo consultó.</summary>
    [HttpPost("{id:guid}/seguimiento/consultar")]
    [Authorize(Policy = Permisos.ClientesSeguimiento)]
    public async Task<ActionResult<CodigoSeguimientoDto>> ConsultarCodigo(Guid id, CancellationToken ct)
    {
        var resultado = await consultarCodigo.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
