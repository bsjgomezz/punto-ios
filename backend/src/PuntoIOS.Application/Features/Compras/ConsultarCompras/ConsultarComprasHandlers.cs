using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Compras.Puertos;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Compras;

namespace PuntoIOS.Application.Features.Compras.ConsultarCompras;

/// <param name="Desde">Primer día de compra incluido; null = sin límite.</param>
/// <param name="Hasta">Último día de compra incluido; null = sin límite.</param>
/// <param name="Estado">registrada o anulada; null = las dos.</param>
public sealed record ListarComprasQuery(Guid? ProveedorId, DateOnly? Desde, DateOnly? Hasta, string? Estado, PageRequest Pagina);

/// <summary>
/// Compras del local (S29b), del día más nuevo al más viejo, con filtro por proveedor, días de compra (inclusive) y
/// estado. 400 <c>rango_invalido</c> si <c>desde</c> es posterior a <c>hasta</c>; 400 <c>estado_invalido</c>.
/// </summary>
public sealed class ListarComprasHandler(ICompraRepositorio compras, IProveedorRepositorio proveedores)
{
    public async Task<Resultado<PagedResult<CompraResumenDto>>> HandleAsync(ListarComprasQuery consulta, CancellationToken ct)
    {
        if (consulta.Desde is { } d && consulta.Hasta is { } h && d > h)
        {
            return Resultado<PagedResult<CompraResumenDto>>.Falla(
                ComprasErrores.Invalido("rango_invalido", "La fecha desde no puede ser posterior a la fecha hasta."));
        }

        var estado = string.IsNullOrWhiteSpace(consulta.Estado) ? null : consulta.Estado.Trim();
        if (estado is not null && !EstadosDeCompra.Catalogo.ContainsKey(estado))
        {
            return Resultado<PagedResult<CompraResumenDto>>.Falla(ComprasErrores.Invalido("estado_invalido", "El estado no existe."));
        }

        var pagina = await compras.ListarAsync(
            new FiltroDeCompras(consulta.ProveedorId, consulta.Desde, consulta.Hasta, estado), consulta.Pagina, ct);
        var nombres = (await proveedores.ObtenerPorIdsAsync(pagina.Items.Select(c => c.ProveedorId).Distinct(), ct))
            .ToDictionary(p => p.Id, p => p.Nombre);
        return Resultado<PagedResult<CompraResumenDto>>.Ok(new PagedResult<CompraResumenDto>(
            pagina.Items.Select(c => CompraResumenDto.Desde(c, nombres.GetValueOrDefault(c.ProveedorId, string.Empty))).ToList(),
            pagina.Page,
            pagina.PageSize,
            pagina.TotalCount));
    }
}

/// <summary>Ficha de una compra con sus ítems y costos. 404 <c>compra_inexistente</c>.</summary>
public sealed class ObtenerCompraHandler(
    ICompraRepositorio compras, IProveedorRepositorio proveedores, IDirectorioDeUsuarios directorio, IFinanzasRepositorio finanzas)
{
    public async Task<Resultado<CompraDto>> HandleAsync(Guid id, CancellationToken ct) =>
        await compras.ObtenerPorIdAsync(id, ct) is { } compra
            ? Resultado<CompraDto>.Ok(await FichaDeCompra.ArmarAsync(compra, proveedores, directorio, finanzas, ct))
            : Resultado<CompraDto>.Falla(ComprasErrores.Inexistente());
}
