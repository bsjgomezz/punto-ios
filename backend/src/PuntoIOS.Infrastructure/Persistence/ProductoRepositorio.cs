using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

internal sealed class ProductoRepositorio(PuntoIosDbContext db) : IProductoRepositorio
{
    public Task<Producto?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.Productos.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<int> ContarAsync(FiltroDeProductos filtro, CancellationToken ct) => Filtrar(filtro).CountAsync(ct);

    /// <summary>Los productos que cumplen el filtro, sin ordenar: la única regla para la lista y para contarlos.</summary>
    private IQueryable<Producto> Filtrar(FiltroDeProductos filtro)
    {
        IQueryable<Producto> consulta = db.Productos;

        if (filtro.ExcluirRepuestos)
        {
            consulta = consulta.Where(p => p.Tipo != TiposDeAccesorio.Repuesto);
        }

        if (filtro.Tipo is { } tipo)
        {
            consulta = consulta.Where(p => p.Tipo == tipo);
        }

        if (filtro.Estado is { } estado)
        {
            consulta = consulta.Where(p => p.Estado == estado);
        }

        if (filtro.StockBajo)
        {
            consulta = consulta.Where(p => db.VariantesProducto.Any(
                v => v.ProductoId == p.Id && v.Activa && v.StockActual <= v.StockMinimo));

            // Un archivado ya no se repone: solo si se piden los archivados.
            if (filtro.Estado is null)
            {
                consulta = consulta.Where(p => p.Estado != EstadosDeProducto.Archivado);
            }
        }

        // Cada palabra tiene que aparecer en el texto de búsqueda (nombre, marca y modelos, ya en minúsculas y sin
        // tildes) o en el SKU de alguna variante.
        foreach (var palabra in (filtro.Texto ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var patronTexto = $"%{EscaparLike(Producto.NormalizarParaBusqueda(palabra))}%";
            var patronSku = $"%{EscaparLike(palabra)}%";
            consulta = consulta.Where(p =>
                EF.Functions.Like(p.TextoBusqueda, patronTexto)
                || db.VariantesProducto.Any(v => v.ProductoId == p.Id && EF.Functions.ILike(v.Sku, patronSku)));
        }

        return consulta;
    }

    public async Task<PagedResult<Producto>> ListarAsync(FiltroDeProductos filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta = Filtrar(filtro);
        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(p => p.CreadoEn).ThenByDescending(p => p.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<Producto>(items, pagina.Page, pagina.PageSize, total);
    }

    public async Task<IReadOnlyList<VarianteDeProducto>> ListarVariantesAsync(Guid productoId, CancellationToken ct) =>
        await db.VariantesProducto
            .Where(v => v.ProductoId == productoId)
            .OrderBy(v => v.CreadoEn).ThenBy(v => v.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<VarianteDeProducto>>> ListarVariantesDeAsync(
        IEnumerable<Guid> productoIds, CancellationToken ct)
    {
        var ids = productoIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<VarianteDeProducto>>();
        }

        var variantes = await db.VariantesProducto.AsNoTracking()
            .Where(v => ids.Contains(v.ProductoId))
            .OrderBy(v => v.CreadoEn).ThenBy(v => v.Id)
            .ToListAsync(ct);

        return variantes
            .GroupBy(v => v.ProductoId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<VarianteDeProducto>)g.ToList());
    }

    public Task<VarianteDeProducto?> ObtenerVarianteAsync(Guid productoId, Guid varianteId, CancellationToken ct) =>
        db.VariantesProducto.FirstOrDefaultAsync(v => v.Id == varianteId && v.ProductoId == productoId, ct);

    public Task<bool> ExisteSkuAsync(string sku, Guid? excluirVarianteId, CancellationToken ct) =>
        db.VariantesProducto.AnyAsync(v => v.Sku == sku && (excluirVarianteId == null || v.Id != excluirVarianteId), ct);

    public Task<long> ReservarNumeroSkuAsync(CancellationToken ct) =>
        db.Database.SqlQueryRaw<long>(
            $"SELECT nextval('{VarianteDeProductoConfiguration.SecuenciaSku}') AS \"Value\"").SingleAsync(ct);

    /// <summary>
    /// Mismo mecanismo que los celulares: transacción y bloqueo de la fila del producto. Va <c>FOR NO KEY UPDATE</c>: dos
    /// ediciones se esperan entre sí, pero no se traban con una venta, que ya tiene la variante y al guardar su movimiento toma
    /// el producto por la clave foránea. Alcanza porque un producto no se borra ni cambia de clave.
    /// </summary>
    public Task<T> EjecutarConProductoBloqueadoAsync<T>(
        Guid productoId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct) =>
        EjecutarBloqueadoAsync(
            token => db.Database.ExecuteSqlAsync($"SELECT id FROM productos WHERE id = {productoId} FOR NO KEY UPDATE", token),
            operacion,
            ct);

    /// <summary>
    /// Transacción y <c>SELECT … FOR NO KEY UPDATE</c> sobre la fila de la variante (los movimientos de stock): el mismo modo que
    /// los pedidos, las compras y el mostrador, que no se traba con quien la guarda en su carrito.
    /// </summary>
    public Task<T> EjecutarConVarianteBloqueadaAsync<T>(
        Guid varianteId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct) =>
        EjecutarBloqueadoAsync(token => BloquearVarianteAsync(varianteId, token), operacion, ct);

    public Task BloquearVarianteAsync(Guid varianteId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM variantes_producto WHERE id = {varianteId} FOR NO KEY UPDATE", ct);

    public async Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        var ids = varianteIds.Distinct().OrderBy(id => id).ToArray();
        if (ids.Length == 0)
        {
            return;
        }

        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM variantes_producto WHERE id = ANY({ids}) ORDER BY id FOR NO KEY UPDATE", ct);
    }

    public async Task<IReadOnlyList<VarianteDeProducto>> ObtenerVariantesPorIdsAsync(
        IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        var ids = varianteIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.VariantesProducto
            .Where(v => ids.Contains(v.Id))
            .OrderBy(v => v.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, Producto>> ObtenerProductosPorIdsAsync(
        IEnumerable<Guid> productoIds, CancellationToken ct)
    {
        var ids = productoIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, Producto>();
        }

        return await db.Productos
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);
    }

    public void Agregar(Producto producto) => db.Productos.Add(producto);

    public void AgregarVariante(VarianteDeProducto variante) => db.VariantesProducto.Add(variante);

    public void AgregarMovimiento(MovimientoDeStock movimiento) => db.MovimientosStock.Add(movimiento);

    public async Task<PagedResult<MovimientoDeStock>> ListarMovimientosAsync(
        Guid varianteId, PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.MovimientosStock.AsNoTracking().Where(m => m.VarianteId == varianteId);
        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<MovimientoDeStock>(items, pagina.Page, pagina.PageSize, total);
    }

    public void AgregarFoto(FotoProducto foto) => db.FotosProducto.Add(foto);

    public async Task<IReadOnlyList<FotoProducto>> ListarFotosAsync(Guid productoId, CancellationToken ct) =>
        await db.FotosProducto
            .Where(f => f.ProductoId == productoId && f.EliminadaEn == null)
            .OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ThenBy(f => f.Id)
            .ToListAsync(ct);

    public Task<FotoProducto?> ObtenerFotoAsync(Guid productoId, Guid fotoId, CancellationToken ct) =>
        db.FotosProducto.FirstOrDefaultAsync(f => f.ProductoId == productoId && f.Id == fotoId && f.EliminadaEn == null, ct);

    public async Task<IReadOnlyDictionary<Guid, PortadaDeProducto>> ObtenerPortadasAsync(
        IEnumerable<Guid> productoIds, CancellationToken ct)
    {
        var ids = productoIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, PortadaDeProducto>();
        }

        // A lo sumo 6 fotos por producto y una página de productos: se traen los ids y se arma en memoria.
        var fotos = await db.FotosProducto
            .Where(f => ids.Contains(f.ProductoId) && f.EliminadaEn == null)
            .OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ThenBy(f => f.Id)
            .Select(f => new { f.ProductoId, f.Id })
            .ToListAsync(ct);

        return fotos
            .GroupBy(f => f.ProductoId)
            .ToDictionary(g => g.Key, g => new PortadaDeProducto(g.Key, g.First().Id, g.Count()));
    }

    public async Task GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: VarianteDeProductoConfiguration.IndiceSku,
        })
        {
            throw new ConflictoDeSkuException();
        }
    }

    /// <summary>
    /// Estrategia de ejecución, seguimiento limpio, transacción explícita y el bloqueo pedido antes de la operación; lo
    /// que la operación guarde se confirma junto al final. Si la fila no existe no se bloquea nada y la operación la verá
    /// como inexistente (no se borran productos ni variantes).
    /// </summary>
    private Task<T> EjecutarBloqueadoAsync<T>(
        Func<CancellationToken, Task> bloquear, Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            await bloquear(ct);

            var resultado = await operacion(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
