using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Control;
using PuntoIOS.Application.Features.Control.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Application.Features.Control.Consumos;

/// <summary>
/// Consumos de repuestos en reparaciones (movimientos <c>consumo_reparacion</c>), con la orden y el técnico de la orden.
/// Filtro por fechas y técnico. Paginado. Los costos van en null sin <c>repuestos.ver_costos</c>.
/// </summary>
public sealed class ListarConsumosControlHandler(
    IControlRepositorio control,
    IDirectorioDeUsuarios directorio,
    ICurrentUserAccessor usuarioActual)
{
    public const int DiasMaximos = 366;

    public async Task<Resultado<PagedResult<ConsumoRepuestoDto>>> HandleAsync(
        ListarConsumosControlQuery consulta, CancellationToken ct)
    {
        DateTimeOffset? desde = null;
        DateTimeOffset? hasta = null;
        if (consulta.Desde is not null || consulta.Hasta is not null)
        {
            var desdeDia = consulta.Desde ?? consulta.Hasta!.Value;
            var hastaDia = consulta.Hasta ?? consulta.Desde!.Value;
            if (desdeDia > hastaDia || hastaDia.DayNumber - desdeDia.DayNumber >= DiasMaximos)
            {
                return Resultado<PagedResult<ConsumoRepuestoDto>>.Falla(ControlErrores.RangoInvalido(DiasMaximos));
            }

            desde = ControlErrores.InicioDelDia(desdeDia);
            hasta = ControlErrores.InicioDelDia(hastaDia.AddDays(1));
        }

        var pagina = await control.ListarConsumosAsync(
            new FiltroConsumosControl(desde, hasta, consulta.TecnicoUsuarioId),
            consulta.Pagina,
            ct);

        var tecnicoIds = pagina.Items
            .Select(c => c.TecnicoUsuarioId)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        var nombres = tecnicoIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await directorio.ObtenerNombresAsync(tecnicoIds, ct);

        var verCostos = AccesoPorTipo.PuedeVerCostos(usuarioActual, TiposDeAccesorio.Repuesto);
        var items = pagina.Items.Select(c => new ConsumoRepuestoDto(
            c.MovimientoId,
            c.Fecha,
            c.TecnicoUsuarioId,
            c.TecnicoUsuarioId is { } id ? nombres.GetValueOrDefault(id) ?? "Técnico" : "Sin técnico",
            c.OrdenId,
            c.NumeroOrden,
            c.ProductoId,
            c.ProductoNombre,
            c.VarianteId,
            c.VarianteNombre,
            c.Sku,
            c.Cantidad,
            verCostos ? c.CostoUnitario : null,
            verCostos && c.CostoUnitario is { } costo ? costo * c.Cantidad : null)).ToList();

        return Resultado<PagedResult<ConsumoRepuestoDto>>.Ok(
            new PagedResult<ConsumoRepuestoDto>(items, pagina.Page, pagina.PageSize, pagina.TotalCount));
    }
}

