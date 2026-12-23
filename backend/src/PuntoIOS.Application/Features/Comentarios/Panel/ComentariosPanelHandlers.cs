using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Comentarios.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Comentarios;

namespace PuntoIOS.Application.Features.Comentarios.Panel;

/// <summary>
/// La compra del comentario, para enlazarla. <c>Id</c>: el de la orden, el pedido o la venta de mostrador; en un celular
/// suelto, el de la ficha del celular (es la pantalla que muestra su venta). <c>Numero</c>: "25", "PED-000012", "V-000045" o
/// null en un celular suelto.
/// </summary>
public sealed record ReferenciaDeComentarioDto(string Tipo, Guid Id, string? Numero);

/// <summary>Un comentario en el panel. <c>Estado</c>: ver <see cref="EstadosDeComentarioDelPanel"/>.</summary>
public sealed record ComentarioPanelDto(
    Guid Id,
    string Nombre,
    int Estrellas,
    string Texto,
    DateTimeOffset Fecha,
    string Motivo,
    string? Equipo,
    ReferenciaDeComentarioDto Referencia,
    string Estado,
    string? BorradoPor,
    DateTimeOffset? BorradoEn)
{
    internal static ComentarioPanelDto Desde(ComentarioDelPanel fila, IReadOnlyDictionary<Guid, string> usuarios)
    {
        var c = fila.Comentario;
        return new ComentarioPanelDto(
            c.Id,
            c.Nombre,
            c.Estrellas,
            c.Texto,
            c.CreadoEn,
            c.Motivo,
            c.Equipo,
            new ReferenciaDeComentarioDto(c.Tipo, fila.CelularId ?? c.ReferenciaId, c.Numero),
            c.FueQuitado ? EstadosDeComentarioDelPanel.Borrado : EstadosDeComentarioDelPanel.Visible,
            c.QuitadoPorUsuarioId is { } usuarioId ? usuarios.GetValueOrDefault(usuarioId) : null,
            c.QuitadoEn);
    }
}

public static class EstadosDeComentarioDelPanel
{
    public const string Visible = "visible";
    public const string Borrado = "borrado";

    /// <summary>Valores del filtro <c>estado</c> de la lista.</summary>
    public const string Visibles = "visibles";
    public const string Borrados = "borrados";
}

/// <summary><c>Estado</c>: visibles (también vacío) o borrados. <c>Buscar</c>: nombre, texto o número de la compra.</summary>
public sealed record ListarComentariosQuery(string? Estado, string? Buscar, PageRequest Pagina);

/// <summary><c>GET /comentarios</c>. 400 <c>estado_invalido</c>. Los que borró el cliente no figuran en ningún lado.</summary>
public sealed class ListarComentariosHandler(IComentarioRepositorio comentarios, IDirectorioDeUsuarios usuarios)
{
    public async Task<Resultado<PagedResult<ComentarioPanelDto>>> HandleAsync(ListarComentariosQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var estado = string.IsNullOrWhiteSpace(query.Estado) ? EstadosDeComentarioDelPanel.Visibles : query.Estado.Trim();
        if (estado is not (EstadosDeComentarioDelPanel.Visibles or EstadosDeComentarioDelPanel.Borrados))
        {
            return Resultado<PagedResult<ComentarioPanelDto>>.Falla(ErroresDeComentario.Estado);
        }

        var pagina = await comentarios.ListarDelPanelAsync(
            estado == EstadosDeComentarioDelPanel.Borrados, query.Buscar, query.Pagina, ct);
        var nombres = await usuarios.ObtenerNombresAsync(
            pagina.Items.Select(f => f.Comentario.QuitadoPorUsuarioId).OfType<Guid>(), ct);
        return Resultado<PagedResult<ComentarioPanelDto>>.Ok(new PagedResult<ComentarioPanelDto>(
            pagina.Items.Select(f => ComentarioPanelDto.Desde(f, nombres)).ToList(),
            pagina.Page,
            pagina.PageSize,
            pagina.TotalCount));
    }
}

/// <summary>
/// <c>POST /comentarios/{id}/borrar</c> y <c>/mostrar</c>: el local lo saca de la web o lo vuelve a mostrar. Con el
/// comentario bloqueado y auditado. Repetir devuelve lo mismo sin escribir nada. 404 <c>comentario_inexistente</c>, también si
/// ya lo borró el propio cliente.
/// </summary>
public sealed class QuitarOMostrarComentarioHandler(
    IComentarioRepositorio comentarios,
    IDirectorioDeUsuarios usuarios,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    ILocalActual local,
    TimeProvider reloj)
{
    public Task<Resultado<ComentarioPanelDto>> QuitarAsync(Guid id, CancellationToken ct) => CambiarAsync(id, quitar: true, ct);

    public Task<Resultado<ComentarioPanelDto>> MostrarAsync(Guid id, CancellationToken ct) => CambiarAsync(id, quitar: false, ct);

    private Task<Resultado<ComentarioPanelDto>> CambiarAsync(Guid id, bool quitar, CancellationToken ct)
    {
        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        return comentarios.EjecutarConComentarioBloqueadoAsync(
            id,
            async token =>
            {
                var fila = await comentarios.ObtenerDelPanelAsync(id, token);
                if (fila is null)
                {
                    return Resultado<ComentarioPanelDto>.Falla(ErroresDeComentario.Inexistente);
                }

                var ahora = reloj.GetUtcNow();
                if (quitar ? fila.Comentario.Quitar(usuarioId, ahora) : fila.Comentario.VolverAMostrar())
                {
                    auditoria.Agregar(RegistroAuditoria.Registrar(
                        local.LocalId,
                        EntidadesAuditadas.Comentario,
                        id,
                        quitar ? AccionesAuditadas.ComentarioQuitado : AccionesAuditadas.ComentarioMostrado,
                        usuarioId,
                        ahora));
                    await comentarios.GuardarCambiosAsync(token);
                }

                var nombres = await usuarios.ObtenerNombresAsync(
                    fila.Comentario.QuitadoPorUsuarioId is { } quien ? [quien] : [], token);
                return Resultado<ComentarioPanelDto>.Ok(ComentarioPanelDto.Desde(fila, nombres));
            },
            ct);
    }
}
