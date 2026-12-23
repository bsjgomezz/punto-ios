using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.ConsultarCelulares;

/// <summary>
/// Listado paginado con búsqueda y filtros por estado y por lo pendiente (<see cref="FiltrosDePendienteDeCelular"/>; otro
/// valor → 400 <c>pendiente_invalido</c>). El IMEI va enmascarado; lleva el precio pero nunca costos: por eso
/// <c>pendiente=costo</c>, que revela cuáles no lo tienen, exige celulares.ver_costos (403 <c>sin_permiso_costos</c>).
/// </summary>
public sealed class ListarCelularesHandler(ICelularRepositorio celulares, ICurrentUserAccessor usuarioActual)
{
    public async Task<Resultado<PagedResult<CelularResumenDto>>> HandleAsync(
        string? texto, string? estado, string? pendiente, PageRequest pagina, CancellationToken ct)
    {
        var estadoFiltro = string.IsNullOrWhiteSpace(estado) ? null : estado.Trim();
        if (estadoFiltro is not null && !EstadosDeCelular.Catalogo.ContainsKey(estadoFiltro))
        {
            return Resultado<PagedResult<CelularResumenDto>>.Falla(TipoError.Validacion, "estado_invalido", "El estado no existe.");
        }

        var pendienteFiltro = string.IsNullOrWhiteSpace(pendiente) ? null : pendiente.Trim();
        if (pendienteFiltro is not null && !FiltrosDePendienteDeCelular.EsValido(pendienteFiltro))
        {
            return Resultado<PagedResult<CelularResumenDto>>.Falla(
                TipoError.Validacion, "pendiente_invalido", "El filtro de pendientes no existe: publicar o costo.");
        }

        if (pendienteFiltro == FiltrosDePendienteDeCelular.Costo && !FichaDeCelular.PuedeVerCostos(usuarioActual))
        {
            return Resultado<PagedResult<CelularResumenDto>>.Falla(
                TipoError.Prohibido, "sin_permiso_costos", "No tenés permiso para ver los costos de los celulares.");
        }

        var resultado = await celulares.ListarAsync(
            new FiltroDeCelulares(string.IsNullOrWhiteSpace(texto) ? null : texto.Trim(), estadoFiltro, pendienteFiltro), pagina, ct);
        var portadas = await celulares.ObtenerPortadasAsync(resultado.Items.Select(c => c.Id), ct);
        var conVentaCaida = await celulares.ObtenerConVentaCaidaAsync(
            resultado.Items.Where(c => c.Estado == EstadosDeCelular.Oculto).Select(c => c.Id), ct);

        return Resultado<PagedResult<CelularResumenDto>>.Ok(new PagedResult<CelularResumenDto>(
            resultado.Items.Select(c => CelularResumenDto.Desde(c, portadas.GetValueOrDefault(c.Id), conVentaCaida.Contains(c.Id))).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount));
    }
}

/// <summary>Ficha completa; los costos solo para quien tiene celulares.ver_costos.</summary>
public sealed class ObtenerCelularHandler(ICelularRepositorio celulares, ICurrentUserAccessor usuarioActual)
{
    public async Task<Resultado<CelularDto>> HandleAsync(Guid id, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(id, ct);
        return celular is null
            ? Resultado<CelularDto>.Falla(CelularValidacion.Inexistente())
            : Resultado<CelularDto>.Ok(
                await FichaDeCelular.ArmarAsync(celulares, celular, await celulares.ListarFotosAsync(id, ct), usuarioActual, ct));
    }
}

/// <summary>
/// Historial del celular. Sin el permiso celulares.ver_costos, los registros de costo, gastos y ganancia aparecen sin sus valores
/// (se ve que hubo un cambio, no los montos ni los conceptos).
/// </summary>
public sealed class HistorialCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ICurrentUserAccessor usuarioActual)
{
    /// <summary>Acciones cuyos cambios (montos y conceptos) son tan sensibles como los costos.</summary>
    private static readonly HashSet<string> AccionesDeCostos =
    [
        AccionesAuditadas.CostoCompraCambiado,
        AccionesAuditadas.GastoAgregado,
        AccionesAuditadas.GastoEliminado,
        AccionesAuditadas.GananciaRecalculada,
        AccionesAuditadas.PagoDeCostoCambiado,
    ];

    public async Task<Resultado<PagedResult<RegistroHistorialDto>>> HandleAsync(Guid id, PageRequest pagina, CancellationToken ct)
    {
        if (await celulares.ObtenerPorIdAsync(id, ct) is null)
        {
            return Resultado<PagedResult<RegistroHistorialDto>>.Falla(CelularValidacion.Inexistente());
        }

        var registros = await auditoria.ListarAsync(EntidadesAuditadas.Celular, id, pagina, ct);
        var historial = await HistorialDeAuditoria.ArmarAsync(registros, directorio, ct);
        if (FichaDeCelular.PuedeVerCostos(usuarioActual))
        {
            return Resultado<PagedResult<RegistroHistorialDto>>.Ok(historial);
        }

        var sinCostos = historial.Items
            .Select(r => AccionesDeCostos.Contains(r.Accion) ? r with { Cambios = [] } : r)
            .ToList();
        return Resultado<PagedResult<RegistroHistorialDto>>.Ok(
            new PagedResult<RegistroHistorialDto>(sinCostos, historial.Page, historial.PageSize, historial.TotalCount));
    }
}
