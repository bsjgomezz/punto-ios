using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.ConsultarCelulares;

/// <summary>Listado paginado con búsqueda y filtro por estado. El IMEI va enmascarado.</summary>
public sealed class ListarCelularesHandler(ICelularRepositorio celulares)
{
    public async Task<Resultado<PagedResult<CelularResumenDto>>> HandleAsync(
        string? texto, string? estado, PageRequest pagina, CancellationToken ct)
    {
        var estadoFiltro = string.IsNullOrWhiteSpace(estado) ? null : estado.Trim();
        if (estadoFiltro is not null && !EstadosDeCelular.Catalogo.ContainsKey(estadoFiltro))
        {
            return Resultado<PagedResult<CelularResumenDto>>.Falla(TipoError.Validacion, "estado_invalido", "El estado no existe.");
        }

        var resultado = await celulares.ListarAsync(
            new FiltroDeCelulares(string.IsNullOrWhiteSpace(texto) ? null : texto.Trim(), estadoFiltro), pagina, ct);
        var portadas = await celulares.ObtenerPortadasAsync(resultado.Items.Select(c => c.Id), ct);

        return Resultado<PagedResult<CelularResumenDto>>.Ok(new PagedResult<CelularResumenDto>(
            resultado.Items.Select(c => CelularResumenDto.Desde(c, portadas.GetValueOrDefault(c.Id))).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount));
    }
}

public sealed class ObtenerCelularHandler(ICelularRepositorio celulares)
{
    public async Task<Resultado<CelularDto>> HandleAsync(Guid id, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(id, ct);
        return celular is null
            ? Resultado<CelularDto>.Falla(CelularValidacion.Inexistente())
            : Resultado<CelularDto>.Ok(CelularDto.Desde(celular, await celulares.ListarFotosAsync(id, ct)));
    }
}

public sealed class HistorialCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio)
{
    public async Task<Resultado<PagedResult<RegistroHistorialDto>>> HandleAsync(Guid id, PageRequest pagina, CancellationToken ct)
    {
        if (await celulares.ObtenerPorIdAsync(id, ct) is null)
        {
            return Resultado<PagedResult<RegistroHistorialDto>>.Falla(CelularValidacion.Inexistente());
        }

        var registros = await auditoria.ListarAsync(EntidadesAuditadas.Celular, id, pagina, ct);
        return Resultado<PagedResult<RegistroHistorialDto>>.Ok(await HistorialDeAuditoria.ArmarAsync(registros, directorio, ct));
    }
}
