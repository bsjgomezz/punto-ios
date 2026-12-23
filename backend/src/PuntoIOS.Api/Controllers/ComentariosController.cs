using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Comentarios.Panel;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Comentarios de los clientes en el panel (Ajustes → Comentarios), todo con <c>comentarios.gestionar</c>. Borrar uno lo
/// saca de la web; queda guardado y se puede volver a mostrar.
/// </summary>
[ApiController]
[Route("api/v1/comentarios")]
[Authorize(Policy = Permisos.ComentariosGestionar)]
public sealed class ComentariosController(ListarComentariosHandler listar, QuitarOMostrarComentarioHandler cambiar) : ControllerBase
{
    /// <summary>
    /// <c>estado</c>: <c>visibles</c> (también vacío; los que se ven en la web) o <c>borrados</c> (los que quitó el local); 400
    /// <c>estado_invalido</c>. <c>q</c>: nombre, texto o número de la compra.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ComentarioPanelDto>>> Listar(
        [FromQuery] string? estado,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        Responder(await listar.HandleAsync(new ListarComentariosQuery(estado, q, new PageRequest(page, pageSize)), ct));

    /// <summary>Lo saca de la web. Repetir no cambia nada. 404 <c>comentario_inexistente</c>.</summary>
    [HttpPost("{id:guid}/borrar")]
    public async Task<ActionResult<ComentarioPanelDto>> Borrar(Guid id, CancellationToken ct) =>
        Responder(await cambiar.QuitarAsync(id, ct));

    /// <summary>Lo vuelve a mostrar. Repetir no cambia nada. 404 <c>comentario_inexistente</c>.</summary>
    [HttpPost("{id:guid}/mostrar")]
    public async Task<ActionResult<ComentarioPanelDto>> Mostrar(Guid id, CancellationToken ct) =>
        Responder(await cambiar.MostrarAsync(id, ct));

    private ActionResult<T> Responder<T>(Resultado<T> resultado) =>
        resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
}
