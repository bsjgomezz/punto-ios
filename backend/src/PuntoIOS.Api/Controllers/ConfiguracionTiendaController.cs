using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Transferencias;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Datos bancarios para cobrar por transferencia. <c>Cbu</c> y <c>Cuit</c> admiten espacios y guiones; <c>Cuit</c> es
/// opcional. Todo vacío = quitar los datos.
/// </summary>
public sealed record DatosParaTransferirRequest(string? Alias, string? Cbu, string? Titular, string? Banco, string? Cuit);

/// <summary>Configuración de la tienda (tienda.configurar: Administrador y Admin2).</summary>
[ApiController]
[Authorize(Policy = Permisos.TiendaConfigurar)]
[Route("api/v1/tienda")]
public sealed class ConfiguracionTiendaController(
    ObtenerDatosParaTransferirHandler obtenerDatos,
    CambiarDatosParaTransferirHandler cambiarDatos) : ControllerBase
{
    /// <summary>Los datos para transferir del local (todo null si no están cargados).</summary>
    [HttpGet("datos-para-transferir")]
    public async Task<ActionResult<DatosParaTransferirDto>> Datos(CancellationToken ct)
    {
        var resultado = await obtenerDatos.HandleAsync(ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Cambia o quita los datos. 400 <c>datos_para_transferir_invalidos</c> con <c>campos</c>.</summary>
    [HttpPut("datos-para-transferir")]
    public async Task<ActionResult<DatosParaTransferirDto>> CambiarDatos(DatosParaTransferirRequest request, CancellationToken ct)
    {
        var resultado = await cambiarDatos.HandleAsync(
            new CambiarDatosParaTransferirCommand(request.Alias, request.Cbu, request.Titular, request.Banco, request.Cuit), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
