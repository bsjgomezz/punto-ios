using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Features.Comentarios;
using PuntoIOS.Application.Features.Comentarios.DesdeElPortal;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;

namespace PuntoIOS.Api.Controllers;

/// <summary>Comentario con el código de seguimiento. <c>Id</c>: el de la reparación, tal como viene en <c>paraComentar</c>.</summary>
public sealed record ComentarPortalRequest(string? Codigo, string? Id, decimal? Estrellas, string? Texto);

/// <summary>
/// Los comentarios de quien no tiene cuenta, desde el seguimiento con su código: solo sus reparaciones entregadas. Mismos
/// cupos, bloqueo y error uniforme que <see cref="PortalController"/> (los comparte).
/// </summary>
[ApiController]
[Route("api/v1/portal/comentarios")]
[AllowAnonymous]
[EncabezadosDelPortal]
public sealed class PortalComentariosController(ConsultarComentariosPortalHandler consultar, ComentarDesdePortalHandler comentar)
    : ControllerBase
{
    /// <summary>La misma forma que <c>GET /mi-cuenta/comentarios</c>. 404 <c>codigo_invalido</c>; 429 con Retry-After.</summary>
    [HttpPost("consulta")]
    public async Task<ActionResult<MisComentariosDto>> Consultar(ConsultaPortalRequest? request, CancellationToken ct)
    {
        var resultado = await consultar.HandleAsync(new ConsultarPortalCommand(request?.Codigo, IpDelCliente()), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Publica un comentario: 201 con el comentario. Los errores de <c>POST /mi-cuenta/comentarios</c> más 404
    /// <c>codigo_invalido</c> y 429 <c>demasiados_intentos</c>.
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(MiCuentaComentariosController.MaximoDelCuerpo)]
    public async Task<ActionResult<MiComentarioDto>> Comentar(ComentarPortalRequest? request, CancellationToken ct)
    {
        var resultado = await comentar.HandleAsync(
            new ComentarDesdePortalCommand(request?.Codigo, request?.Id, request?.Estrellas, request?.Texto, IpDelCliente()), ct);
        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>IP de la conexión, igual que en <see cref="PortalController"/> (clave del control de intentos).</summary>
    private string IpDelCliente()
    {
        var direccion = HttpContext.Connection.RemoteIpAddress;
        if (direccion is null)
        {
            return ConsultarPortalHandler.IpDesconocida;
        }

        return (direccion.IsIPv4MappedToIPv6 ? direccion.MapToIPv4() : direccion).ToString();
    }
}
