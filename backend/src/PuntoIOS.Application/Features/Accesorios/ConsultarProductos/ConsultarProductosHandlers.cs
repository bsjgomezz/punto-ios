using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Application.Features.Accesorios.ConsultarProductos;

/// <param name="Seccion">
/// Accesorios (por defecto): nunca trae repuestos, aunque se pida <c>tipo=repuesto</c> (la página sale vacía).
/// Repuestos: solo los de tipo repuesto; <c>Tipo</c> se ignora.
/// </param>
public sealed record ListarProductosQuery(
    string? Buscar,
    string? Tipo,
    string? Estado,
    bool StockBajo,
    PageRequest Pagina,
    SeccionDeProductos Seccion = SeccionDeProductos.Accesorios);

/// <summary>
/// Listado paginado del panel con búsqueda (nombre, marca, modelos y SKU, sin distinguir tildes) y filtros por tipo,
/// estado y stock bajo. Nunca lleva costos. Cada sección lista lo suyo (S29b): Accesorios excluye los repuestos y
/// Repuestos trae solo repuestos.
/// </summary>
public sealed class ListarProductosHandler(IProductoRepositorio productos)
{
    public async Task<Resultado<PagedResult<ProductoResumenDto>>> HandleAsync(ListarProductosQuery consulta, CancellationToken ct)
    {
        var tipo = string.IsNullOrWhiteSpace(consulta.Tipo) ? null : consulta.Tipo.Trim();
        if (consulta.Seccion == SeccionDeProductos.Repuestos)
        {
            tipo = TiposDeAccesorio.Repuesto;
        }
        else if (tipo is not null && !TiposDeAccesorio.Catalogo.ContainsKey(tipo))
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
        var filtro = new FiltroDeProductos(
            texto, tipo, estado, consulta.StockBajo, ExcluirRepuestos: consulta.Seccion == SeccionDeProductos.Accesorios);
        var resultado = await productos.ListarAsync(filtro, consulta.Pagina, ct);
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

/// <summary>
/// Ficha completa; el costo de cada variante solo para quien tiene accesorios.ver_costos (repuestos.ver_costos en un
/// repuesto). Desde la sección Accesorios un repuesto exige repuestos.ver (403 <c>sin_permiso_repuestos</c>) y cualquier
/// otro accesorios.ver; desde Repuestos un producto que no es repuesto responde 404 <c>producto_inexistente</c>.
/// </summary>
public sealed class ObtenerProductoHandler(IProductoRepositorio productos, ICurrentUserAccessor usuarioActual)
{
    public Task<Resultado<ProductoDto>> HandleAsync(Guid id, CancellationToken ct) =>
        HandleAsync(id, SeccionDeProductos.Accesorios, ct);

    public async Task<Resultado<ProductoDto>> HandleAsync(Guid id, SeccionDeProductos seccion, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(id, ct);
        if (producto is null || !AccesoPorTipo.EsDeLaSeccion(producto.Tipo, seccion))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.Ver) is { } prohibido)
        {
            return Resultado<ProductoDto>.Falla(prohibido);
        }

        return Resultado<ProductoDto>.Ok(await FichaDeProducto.ArmarAsync(productos, producto, usuarioActual, ct));
    }
}

/// <summary>Catálogo fijo de tipos de accesorio, en el orden en que se muestran.</summary>
public sealed class ListarTiposDeAccesorioHandler
{
    public IReadOnlyList<TipoDeAccesorioDto> Handle() =>
        TiposDeAccesorio.Catalogo.Select(t => new TipoDeAccesorioDto(t.Key, t.Value)).ToList();
}
