using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.Authentication;
using PuntoIOS.Api.MiCuenta;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Application.Features.Comentarios;
using PuntoIOS.Application.Features.Comentarios.DesdeLaCuenta;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Comentario sobre una compra: <c>Tipo</c> <c>reparacion</c>, <c>pedido</c>, <c>venta</c> o <c>celular</c> e <c>Id</c> tal
/// como vienen en <c>paraComentar</c>. Todo nullable: lo que falta lo rechaza el caso de uso con su código.
/// </summary>
public sealed record ComentarRequest(string? Tipo, string? Id, decimal? Estrellas, string? Texto);

/// <summary>
/// Los comentarios de quien tiene cuenta, sobre sus compras y reparaciones entregadas. Mismas reglas de acceso que
/// <see cref="MiCuentaController"/>; las escrituras comparten su límite por IP y, además, una misma persona puede escribir
/// hasta 10 comentarios por día (429 <c>demasiadas_consultas</c> con Retry-After).
/// </summary>
[ApiController]
[Authorize(Policy = Politicas.SesionValida)]
[Route("api/v1/mi-cuenta/comentarios")]
[EncabezadosDelPortal]
public sealed class MiCuentaComentariosController(
    ConsultarMisComentariosHandler consultar, ComentarDesdeCuentaHandler comentar, BorrarMiComentarioHandler borrar)
    : ControllerBase
{
    /// <summary>Tope del cuerpo: 500 caracteres entran de sobra, aunque sean emojis escritos con escapes.</summary>
    internal const int MaximoDelCuerpo = 64 * 1024;

    /// <summary>Cómo aparece su nombre, lo que puede comentar y lo que ya comentó.</summary>
    [HttpGet]
    public async Task<ActionResult<MisComentariosDto>> Consultar(CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await consultar.HandleAsync(uid, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Publica un comentario: 201 con el comentario. 400 <c>estrellas_invalidas</c>, <c>texto_invalido</c> o
    /// <c>texto_con_enlaces</c>; 404 <c>compra_inexistente</c> (no existe, es de otra persona, no está entregada o se anuló: no
    /// se distingue); 409 <c>ya_comentado</c>.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [RequestSizeLimit(MaximoDelCuerpo)]
    public async Task<ActionResult<MiComentarioDto>> Comentar(ComentarRequest? request, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await comentar.HandleAsync(
            new ComentarDesdeCuentaCommand(uid, request?.Tipo, request?.Id, request?.Estrellas, request?.Texto), ct);
        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Borra uno de los suyos: 204 y puede escribir otro por esa compra. 404 <c>comentario_inexistente</c>; 409
    /// <c>quitado_por_el_local</c>.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    public async Task<IActionResult> Borrar(Guid id, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await borrar.HandleAsync(uid, id, ct);
        return resultado.EsExitoso ? NoContent() : resultado.Error!.ToProblem();
    }

    private string? Uid() => FirebaseClaims.Leer(User)?.Uid;
}
