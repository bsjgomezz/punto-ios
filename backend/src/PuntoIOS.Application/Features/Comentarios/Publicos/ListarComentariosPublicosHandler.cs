using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Comentarios.Puertos;

namespace PuntoIOS.Application.Features.Comentarios.Publicos;

/// <summary><c>GET /publico/comentarios</c>: los que se ven en la web, el más nuevo primero y hasta 12 por página.</summary>
public sealed class ListarComentariosPublicosHandler(IComentarioRepositorio comentarios, ILocalActual local)
{
    public const int MaximoPorPagina = 12;

    public async Task<PagedResult<ComentarioPublicoDto>> HandleAsync(int page, int pageSize, CancellationToken ct)
    {
        var pagina = new PageRequest(page, pageSize is < 1 or > MaximoPorPagina ? MaximoPorPagina : pageSize);
        var resultado = await comentarios.ListarPublicosAsync(local.LocalId, pagina, ct);
        return new PagedResult<ComentarioPublicoDto>(
            resultado.Items.Select(ComentarioPublicoDto.Desde).ToList(), resultado.Page, resultado.PageSize, resultado.TotalCount);
    }
}
