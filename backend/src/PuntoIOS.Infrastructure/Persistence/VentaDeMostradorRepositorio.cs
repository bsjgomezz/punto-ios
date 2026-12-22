using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Mostrador.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Ventas de mostrador (S30b). Ventas, variantes y productos pasan por el filtro global por local. Los bloqueos van dentro
/// de la transacción, con orden fijo: la venta primero (al anular, <c>SELECT … FOR UPDATE</c>), después las variantes
/// ordenadas por id (el mismo orden que compras y pedidos), <c>FOR NO KEY UPDATE</c>: así no se traban con quien las guarda
/// en su carrito (ver <see cref="PedidoRepositorio"/>). Alcanza porque una venta no borra variantes ni les cambia la clave.
/// </summary>
internal sealed class VentaDeMostradorRepositorio(PuntoIosDbContext db) : IVentaDeMostradorRepositorio
{
    public Task<long> ReservarNumeroAsync(CancellationToken ct) =>
        db.Database.SqlQueryRaw<long>(
            $"SELECT nextval('{VentaDeMostradorConfiguration.SecuenciaNumero}') AS \"Value\"").SingleAsync(ct);

    public void Agregar(VentaDeMostrador venta) => db.VentasMostrador.Add(venta);

    public void AgregarMovimiento(MovimientoDeStock movimiento) => db.MovimientosStock.Add(movimiento);

    public Task<VentaDeMostrador?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.VentasMostrador.FirstOrDefaultAsync(v => v.Id == id, ct);

    public async Task<PagedResult<VentaDeMostrador>> ListarAsync(FiltroDeVentas filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.VentasMostrador.AsNoTracking()
            .Where(v => v.RegistradaEn >= filtro.Desde && v.RegistradaEn < filtro.Hasta);
        if (filtro.Estado is { } estado)
        {
            consulta = consulta.Where(v => v.Estado == estado);
        }

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(v => v.RegistradaEn).ThenByDescending(v => v.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<VentaDeMostrador>(items, pagina.Page, pagina.PageSize, total);
    }

    public async Task<TotalesDeVentas> TotalesAsync(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken ct)
    {
        var grupos = await db.VentasMostrador.AsNoTracking()
            .Where(v => v.RegistradaEn >= desde && v.RegistradaEn < hasta)
            .GroupBy(v => new { v.Estado, v.MetodoPago })
            .Select(g => new { g.Key.Estado, g.Key.MetodoPago, Ventas = g.Count(), Total = g.Sum(v => v.Total) })
            .ToListAsync(ct);
        var porMetodo = grupos
            .Where(g => g.Estado == EstadosDeVentaDeMostrador.Registrada)
            .Select(g => (g.MetodoPago, g.Ventas, g.Total))
            .ToList();
        var anuladas = grupos.Where(g => g.Estado == EstadosDeVentaDeMostrador.Anulada).Sum(g => g.Ventas);
        return new TotalesDeVentas(porMetodo, anuladas);
    }

    public async Task<IReadOnlyList<VarianteParaVender>> BuscarParaVenderAsync(string texto, int limite, CancellationToken ct)
    {
        var vendibles =
            from v in db.VariantesProducto.AsNoTracking()
            join p in db.Productos.AsNoTracking() on v.ProductoId equals p.Id
            where v.Activa && p.Estado != EstadosDeProducto.Archivado
            select new { Variante = v, Producto = p };

        // Un SKU exacto (escáner o tipeado entero) va primero.
        var sku = VarianteDeProducto.NormalizarSku(texto);
        var exactas = sku is null
            ? []
            : await vendibles.Where(x => x.Variante.Sku == sku).Take(limite).ToListAsync(ct);

        var consulta = vendibles;
        foreach (var palabra in texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var patronTexto = $"%{EscaparLike(Producto.NormalizarParaBusqueda(palabra))}%";
            var patronSku = $"%{EscaparLike(palabra)}%";
            consulta = consulta.Where(x =>
                EF.Functions.Like(x.Producto.TextoBusqueda, patronTexto)
                || EF.Functions.Like(x.Variante.Nombre.ToLower(), patronTexto)
                || EF.Functions.ILike(x.Variante.Sku, patronSku));
        }

        var idsExactas = exactas.Select(x => x.Variante.Id).ToList();
        var resto = await consulta
            .Where(x => !idsExactas.Contains(x.Variante.Id))
            .OrderBy(x => x.Producto.Nombre).ThenBy(x => x.Variante.Nombre).ThenBy(x => x.Variante.Id)
            .Take(limite)
            .ToListAsync(ct);

        return exactas.Concat(resto).Take(limite).Select(x => new VarianteParaVender(x.Variante, x.Producto)).ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, VarianteParaVender>> ObtenerVariantesAsync(
        IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        var ids = varianteIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, VarianteParaVender>();
        }

        var variantes = await db.VariantesProducto.Where(v => ids.Contains(v.Id)).ToListAsync(ct);
        var productoIds = variantes.Select(v => v.ProductoId).Distinct().ToList();
        var productos = await db.Productos.Where(p => productoIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        var resultado = new Dictionary<Guid, VarianteParaVender>();
        foreach (var variante in variantes)
        {
            if (productos.TryGetValue(variante.ProductoId, out var producto))
            {
                resultado[variante.Id] = new VarianteParaVender(variante, producto);
            }
        }

        return resultado;
    }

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

    public Task BloquearVentaAsync(Guid ventaId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM ventas_mostrador WHERE id = {ventaId} FOR UPDATE", ct);

    public async Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        foreach (var id in varianteIds.Distinct().Order())
        {
            await db.Database.ExecuteSqlAsync($"SELECT id FROM variantes_producto WHERE id = {id} FOR NO KEY UPDATE", ct);
        }
    }

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    private static string EscaparLike(string texto) =>
        texto.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
