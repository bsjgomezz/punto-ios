using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.UnitTests.Accesorios;

internal sealed class ProductoRepoEnMemoria : IProductoRepositorio
{
    private long _secuenciaSku;

    public List<Producto> Productos { get; } = [];

    public List<VarianteDeProducto> Variantes { get; } = [];

    public List<MovimientoDeStock> Movimientos { get; } = [];

    public List<FotoProducto> Fotos { get; } = [];

    public int Guardados { get; private set; }

    public int BloqueosDeProducto { get; private set; }

    public int BloqueosDeVariante { get; private set; }

    /// <summary>Simula que otra variante tomó el mismo SKU al mismo tiempo (violación del índice único al guardar).</summary>
    public bool FallaPorSkuDuplicado { get; set; }

    /// <summary>Hace que la secuencia de SKU devuelva <paramref name="siguiente"/> la próxima vez (para probar choques).</summary>
    public void ReiniciarSecuenciaSku(long siguiente) => _secuenciaSku = siguiente - 1;

    public Task<Producto?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Productos.FirstOrDefault(p => p.Id == id));

    public async Task<int> ContarAsync(FiltroDeProductos filtro, CancellationToken ct) =>
        (await ListarAsync(filtro, new PageRequest(), ct)).TotalCount;

    public Task<PagedResult<Producto>> ListarAsync(FiltroDeProductos filtro, PageRequest pagina, CancellationToken ct)
    {
        var items = Productos
            .Where(p => !filtro.ExcluirRepuestos || p.Tipo != TiposDeAccesorio.Repuesto)
            .Where(p => filtro.Tipo is null || p.Tipo == filtro.Tipo)
            .Where(p => filtro.Estado is null || p.Estado == filtro.Estado)
            .Where(p => !filtro.StockBajo || Variantes.Any(v => v.ProductoId == p.Id && v.StockBajo))
            .Where(p => !filtro.StockBajo || filtro.Estado is not null || p.Estado != EstadosDeProducto.Archivado)
            .Where(p => filtro.Texto is null
                || p.TextoBusqueda.Contains(Producto.NormalizarParaBusqueda(filtro.Texto), StringComparison.Ordinal)
                || Variantes.Any(v => v.ProductoId == p.Id && v.Sku.Contains(filtro.Texto, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(p => p.CreadoEn)
            .ToList();
        return Task.FromResult(new PagedResult<Producto>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public Task<IReadOnlyList<VarianteDeProducto>> ListarVariantesAsync(Guid productoId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<VarianteDeProducto>>(
            Variantes.Where(v => v.ProductoId == productoId).OrderBy(v => v.CreadoEn).ToList());

    public Task<IReadOnlyDictionary<Guid, IReadOnlyList<VarianteDeProducto>>> ListarVariantesDeAsync(
        IEnumerable<Guid> productoIds, CancellationToken ct)
    {
        var ids = productoIds.ToHashSet();
        IReadOnlyDictionary<Guid, IReadOnlyList<VarianteDeProducto>> resultado = Variantes
            .Where(v => ids.Contains(v.ProductoId))
            .GroupBy(v => v.ProductoId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<VarianteDeProducto>)g.OrderBy(v => v.CreadoEn).ToList());
        return Task.FromResult(resultado);
    }

    public Task<VarianteDeProducto?> ObtenerVarianteAsync(Guid productoId, Guid varianteId, CancellationToken ct) =>
        Task.FromResult(Variantes.FirstOrDefault(v => v.Id == varianteId && v.ProductoId == productoId));

    public Task<bool> ExisteSkuAsync(string sku, Guid? excluirVarianteId, CancellationToken ct) =>
        Task.FromResult(Variantes.Any(v => v.Sku == sku && v.Id != excluirVarianteId));

    public Task<long> ReservarNumeroSkuAsync(CancellationToken ct) => Task.FromResult(++_secuenciaSku);

    public Task<T> EjecutarConProductoBloqueadoAsync<T>(
        Guid productoId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        BloqueosDeProducto++;
        return operacion(ct);
    }

    public Task<T> EjecutarConVarianteBloqueadaAsync<T>(
        Guid varianteId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        BloqueosDeVariante++;
        return operacion(ct);
    }

    public Task BloquearVarianteAsync(Guid varianteId, CancellationToken ct)
    {
        BloqueosDeVariante++;
        return Task.CompletedTask;
    }

    public Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        BloqueosDeVariante++;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<VarianteDeProducto>> ObtenerVariantesPorIdsAsync(
        IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        var ids = varianteIds.ToHashSet();
        return Task.FromResult<IReadOnlyList<VarianteDeProducto>>(
            Variantes.Where(v => ids.Contains(v.Id)).OrderBy(v => v.Id).ToList());
    }

    public Task<IReadOnlyDictionary<Guid, Producto>> ObtenerProductosPorIdsAsync(
        IEnumerable<Guid> productoIds, CancellationToken ct)
    {
        var ids = productoIds.ToHashSet();
        IReadOnlyDictionary<Guid, Producto> productos = Productos
            .Where(p => ids.Contains(p.Id))
            .ToDictionary(p => p.Id);
        return Task.FromResult(productos);
    }

    public void Agregar(Producto producto) => Productos.Add(producto);

    public void AgregarVariante(VarianteDeProducto variante) => Variantes.Add(variante);

    public void AgregarMovimiento(MovimientoDeStock movimiento) => Movimientos.Add(movimiento);

    public Task<PagedResult<MovimientoDeStock>> ListarMovimientosAsync(Guid varianteId, PageRequest pagina, CancellationToken ct)
    {
        var items = Movimientos.Where(m => m.VarianteId == varianteId).OrderByDescending(m => m.Fecha).ToList();
        return Task.FromResult(new PagedResult<MovimientoDeStock>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public void AgregarFoto(FotoProducto foto) => Fotos.Add(foto);

    public Task<IReadOnlyList<FotoProducto>> ListarFotosAsync(Guid productoId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<FotoProducto>>(
            Fotos.Where(f => f.ProductoId == productoId && !f.EstaEliminada).OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ToList());

    public Task<FotoProducto?> ObtenerFotoAsync(Guid productoId, Guid fotoId, CancellationToken ct) =>
        Task.FromResult(Fotos.FirstOrDefault(f => f.ProductoId == productoId && f.Id == fotoId && !f.EstaEliminada));

    public Task<IReadOnlyDictionary<Guid, PortadaDeProducto>> ObtenerPortadasAsync(IEnumerable<Guid> productoIds, CancellationToken ct)
    {
        var ids = productoIds.ToHashSet();
        IReadOnlyDictionary<Guid, PortadaDeProducto> portadas = Fotos
            .Where(f => ids.Contains(f.ProductoId) && !f.EstaEliminada)
            .GroupBy(f => f.ProductoId)
            .ToDictionary(g => g.Key, g => new PortadaDeProducto(g.Key, g.OrderBy(f => f.Orden).First().Id, g.Count()));
        return Task.FromResult(portadas);
    }

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        if (FallaPorSkuDuplicado)
        {
            throw new ConflictoDeSkuException();
        }

        Guardados++;
        return Task.CompletedTask;
    }
}
