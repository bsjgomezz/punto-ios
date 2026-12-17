using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Control;
using PuntoIOS.Application.Features.Control.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Application.Features.Control.Movimientos;

/// <summary>
/// Historial de movimientos de stock (S30c). Repuestos siempre; accesorios solo si el caller lo pidió (tiene permiso).
/// Filtros por tipo, usuario y fechas. Paginado, del más reciente al más antiguo.
/// </summary>
public sealed class ListarMovimientosControlHandler(
    IControlRepositorio control,
    IDirectorioDeUsuarios directorio)
{
    public const int DiasMaximos = 366;

    public async Task<Resultado<PagedResult<MovimientoStockControlDto>>> HandleAsync(
        ListarMovimientosControlQuery consulta, CancellationToken ct)
    {
        var tipo = string.IsNullOrWhiteSpace(consulta.Tipo) ? null : consulta.Tipo.Trim();
        if (tipo is not null && !TiposDeMovimientoDeStock.Catalogo.ContainsKey(tipo))
        {
            return Resultado<PagedResult<MovimientoStockControlDto>>.Falla(ControlErrores.TipoInvalido());
        }

        DateTimeOffset? desde = null;
        DateTimeOffset? hasta = null;
        if (consulta.Desde is not null || consulta.Hasta is not null)
        {
            var desdeDia = consulta.Desde ?? consulta.Hasta!.Value;
            var hastaDia = consulta.Hasta ?? consulta.Desde!.Value;
            if (desdeDia > hastaDia || hastaDia.DayNumber - desdeDia.DayNumber >= DiasMaximos)
            {
                return Resultado<PagedResult<MovimientoStockControlDto>>.Falla(ControlErrores.RangoInvalido(DiasMaximos));
            }

            desde = ControlErrores.InicioDelDia(desdeDia);
            hasta = ControlErrores.InicioDelDia(hastaDia.AddDays(1));
        }

        var pagina = await control.ListarMovimientosAsync(
            new FiltroMovimientosControl(tipo, consulta.UsuarioId, desde, hasta, consulta.IncluirAccesorios),
            consulta.Pagina,
            ct);

        var usuarioIds = pagina.Items
            .Select(m => m.UsuarioId)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        var nombres = usuarioIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await directorio.ObtenerNombresAsync(usuarioIds, ct);

        var items = pagina.Items.Select(m => new MovimientoStockControlDto(
            m.Id,
            m.Fecha,
            m.Tipo,
            TiposDeMovimientoDeStock.Catalogo.GetValueOrDefault(m.Tipo),
            m.Cantidad,
            m.StockResultante,
            m.Motivo,
            m.CostoUnitario,
            m.ProductoId,
            m.ProductoNombre,
            m.TipoProducto,
            m.VarianteId,
            m.VarianteNombre,
            m.Sku,
            m.UsuarioId,
            m.UsuarioId is { } id ? nombres.GetValueOrDefault(id) ?? "Usuario" : "Sistema")).ToList();

        return Resultado<PagedResult<MovimientoStockControlDto>>.Ok(
            new PagedResult<MovimientoStockControlDto>(items, pagina.Page, pagina.PageSize, pagina.TotalCount));
    }
}
