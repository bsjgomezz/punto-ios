using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Application.Features.Accesorios.ConsultarProductos;

public sealed record ListarProductosQuery(string? Buscar, string? Tipo, string? Estado, bool StockBajo, PageRequest Pagina);

/// <summary>
/// Listado paginado del panel con búsqueda (nombre, marca, modelos y SKU, sin distinguir tildes) y filtros por tipo,
/// estado y stock bajo. Nunca lleva costos.
/// </summary>
public sealed class ListarProductosHandler(IProductoRepositorio productos)
{
    public async Task<Resultado<PagedResult<ProductoResumenDto>>> HandleAsync(ListarProductosQuery consulta, CancellationToken ct)
    {
        var tipo = string.IsNullOrWhiteSpace(consulta.Tipo) ? null : consulta.Tipo.Trim();
        if (tipo is not null && !TiposDeAccesorio.Catalogo.ContainsKey(tipo))
        {
            return Resultado<PagedResult<ProductoResumenDto>>.Falla(
                TipoError.Validacion, "tipo_invalido", "El tipo de accesorio no existe.");
        }

        var estado = string.IsNullOrWhiteSpace(consulta.Estado) ? null : consulta.Estado.Trim();
        if (estado is not null && !EstadosDeProducto.Catalogo.ContainsKey(estado))
        {
            return Resultado<PagedResult<ProductoResumenDto>>.Falla(TipoError.Validacion, "estado_invalido", "El estado no existe.");
        }

        var texto = string.IsNullOrWhiteSpace(consulta.Buscar) ? null : consulta.Buscar.Trim();
        var resultado = await productos.ListarAsync(
            new FiltroDeProductos(texto, tipo, estado, consulta.StockBajo), consulta.Pagina, ct);
        var ids = resultado.Items.Select(p => p.Id).ToList();
        var portadas = await productos.ObtenerPortadasAsync(ids, ct);
        var variantes = await productos.ListarVariantesDeAsync(ids, ct);

        return Resultado<PagedResult<ProductoResumenDto>>.Ok(new PagedResult<ProductoResumenDto>(
            resultado.Items
                .Select(p => ProductoResumenDto.Desde(
                    p,
                    portadas.GetValueOrDefault(p.Id),
                    variantes.TryGetValue(p.Id, out var deEste) ? deEste : Array.Empty<VarianteDeProducto>()))
                .ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount));
    }
}

/// <summary>Ficha completa; el costo de cada variante solo para quien tiene accesorios.ver_costos.</summary>
public sealed class ObtenerProductoHandler(IProductoRepositorio productos, ICurrentUserAccessor usuarioActual)
{
    public async Task<Resultado<ProductoDto>> HandleAsync(Guid id, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(id, ct);
        return producto is null
            ? Resultado<ProductoDto>.Falla(AccesorioValidacion.ProductoInexistente())
            : Resultado<ProductoDto>.Ok(await FichaDeProducto.ArmarAsync(productos, producto, usuarioActual, ct));
    }
}

/// <summary>Catálogo fijo de tipos de accesorio, en el orden en que se muestran.</summary>
public sealed class ListarTiposDeAccesorioHandler
{
    public IReadOnlyList<TipoDeAccesorioDto> Handle() =>
        TiposDeAccesorio.Catalogo.Select(t => new TipoDeAccesorioDto(t.Key, t.Value)).ToList();
}
