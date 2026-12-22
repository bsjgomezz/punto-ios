using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Compras.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Compras;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Compras a proveedores (S29b). Compras, variantes y productos pasan por el filtro global por local. Los bloqueos van
/// dentro de la transacción de <see cref="EjecutarEnTransaccionAsync{T}"/>, con orden fijo: la compra primero (al anular,
/// <c>SELECT … FOR UPDATE</c>), después las variantes ordenadas por id (el mismo orden que los pedidos),
/// <c>FOR NO KEY UPDATE</c>: así no se traban con quien las guarda en su carrito (ver <see cref="PedidoRepositorio"/>).
/// Alcanza porque una compra no borra variantes ni les cambia la clave.
/// </summary>
internal sealed class CompraRepositorio(PuntoIosDbContext db) : ICompraRepositorio
{
    public Task<long> ReservarNumeroAsync(CancellationToken ct) =>
        db.Database.SqlQueryRaw<long>(
            $"SELECT nextval('{CompraAProveedorConfiguration.SecuenciaNumero}') AS \"Value\"").SingleAsync(ct);

    public void Agregar(CompraAProveedor compra) => db.Compras.Add(compra);

    public void AgregarMovimiento(MovimientoDeStock movimiento) => db.MovimientosStock.Add(movimiento);

    public Task<CompraAProveedor?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.Compras.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<PagedResult<CompraAProveedor>> ListarAsync(FiltroDeCompras filtro, PageRequest pagina, CancellationToken ct)
    {
        IQueryable<CompraAProveedor> consulta = db.Compras.AsNoTracking();
        if (filtro.ProveedorId is { } proveedorId)
        {
            consulta = consulta.Where(c => c.ProveedorId == proveedorId);
        }

        if (filtro.Desde is { } desde)
        {
            consulta = consulta.Where(c => c.Fecha >= desde);
        }

        if (filtro.Hasta is { } hasta)
        {
            consulta = consulta.Where(c => c.Fecha <= hasta);
        }

        if (filtro.Estado is { } estado)
        {
            consulta = consulta.Where(c => c.Estado == estado);
        }

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(c => c.Fecha).ThenByDescending(c => c.RegistradaEn).ThenByDescending(c => c.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<CompraAProveedor>(items, pagina.Page, pagina.PageSize, total);
    }

    public async Task<IReadOnlyDictionary<Guid, VarianteConProducto>> ObtenerVariantesAsync(
        IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        var ids = varianteIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, VarianteConProducto>();
        }

        var variantes = await db.VariantesProducto.Where(v => ids.Contains(v.Id)).ToListAsync(ct);
        var productoIds = variantes.Select(v => v.ProductoId).Distinct().ToList();
        var productos = await db.Productos.Where(p => productoIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        var resultado = new Dictionary<Guid, VarianteConProducto>();
        foreach (var variante in variantes)
        {
            if (productos.TryGetValue(variante.ProductoId, out var producto))
            {
                resultado[variante.Id] = new VarianteConProducto(variante, producto);
            }
        }

        return resultado;
    }

    /// <summary>Estrategia de ejecución, seguimiento limpio y transacción explícita (como los accesorios y los pedidos).</summary>
    public Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            var resultado = await operacion(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }

    public Task BloquearCompraAsync(Guid compraId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM compras WHERE id = {compraId} FOR UPDATE", ct);

    /// <summary>De a una fila y siempre en el mismo orden (por id): dos transacciones nunca se esperan cruzadas.</summary>
    public async Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        foreach (var id in varianteIds.Distinct().Order())
        {
            await db.Database.ExecuteSqlAsync($"SELECT id FROM variantes_producto WHERE id = {id} FOR NO KEY UPDATE", ct);
        }
    }

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
