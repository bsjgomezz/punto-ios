using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Mostrador.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Ventas de mostrador (S30b). Ventas, variantes y productos pasan por el filtro global por local. Los bloqueos van dentro
/// de la transacción, con orden fijo: la venta primero (al anular, <c>SELECT … FOR UPDATE</c>), después los celulares y
/// al final las variantes, cada grupo por id (el mismo orden que compras y pedidos) y <c>FOR NO KEY UPDATE</c>: así no se traban
/// con quien los guarda en su carrito (ver <see cref="PedidoRepositorio"/>). Alcanza porque una venta no los borra ni les cambia
/// la clave.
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

    private sealed class Vendible
    {
        public required VarianteDeProducto Variante { get; init; }

        public required Producto Producto { get; init; }
    }

    /// <summary>Lo que se puede vender: variantes activas de accesorios sin archivar. Los repuestos no se venden.</summary>
    private IQueryable<Vendible> Vendibles() =>
        from v in db.VariantesProducto.AsNoTracking()
        join p in db.Productos.AsNoTracking() on v.ProductoId equals p.Id
        where v.Activa && p.Estado != EstadosDeProducto.Archivado && p.Tipo != TiposDeAccesorio.Repuesto
        select new Vendible { Variante = v, Producto = p };

    /// <summary>Cada palabra tiene que aparecer en el producto, la variante o el SKU; sin palabras, quedan todas.</summary>
    private static IQueryable<Vendible> ConElTexto(IQueryable<Vendible> consulta, string texto)
    {
        foreach (var palabra in texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var patronTexto = $"%{EscaparLike(Producto.NormalizarParaBusqueda(palabra))}%";
            var patronSku = $"%{EscaparLike(palabra)}%";
            consulta = consulta.Where(x =>
                EF.Functions.Like(x.Producto.TextoBusqueda, patronTexto)
                || EF.Functions.Like(x.Variante.Nombre.ToLower(), patronTexto)
                || EF.Functions.ILike(x.Variante.Sku, patronSku));
        }

        return consulta;
    }

    public async Task<PagedResult<VarianteParaVender>> ListarParaVenderAsync(string texto, PageRequest pagina, CancellationToken ct)
    {
        var consulta = ConElTexto(Vendibles(), texto);
        var total = await consulta.CountAsync(ct);
        var sku = VarianteDeProducto.NormalizarSku(texto);
        var items = await consulta
            .OrderByDescending(x => x.Variante.Sku == sku)
            .ThenByDescending(x => x.Variante.StockActual > x.Variante.StockReservado)
            .ThenBy(x => x.Producto.Nombre).ThenBy(x => x.Variante.Nombre).ThenBy(x => x.Variante.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<VarianteParaVender>(
            items.Select(x => new VarianteParaVender(x.Variante, x.Producto)).ToList(), pagina.Page, pagina.PageSize, total);
    }

    public async Task<IReadOnlyList<VarianteParaVender>> BuscarParaVenderAsync(string texto, int limite, CancellationToken ct)
    {
        var vendibles = Vendibles();

        // Un SKU exacto (escáner o tipeado entero) va primero.
        var sku = VarianteDeProducto.NormalizarSku(texto);
        var exactas = sku is null
            ? []
            : await vendibles.Where(x => x.Variante.Sku == sku).Take(limite).ToListAsync(ct);

        var idsExactas = exactas.Select(x => x.Variante.Id).ToList();
        var resto = await ConElTexto(vendibles, texto)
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

    public async Task<IReadOnlyDictionary<Guid, CelularEnVenta>> ObtenerCelularesAsync(
        IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        var ids = celularIds.Distinct().ToList();
        return ids.Count == 0
            ? new Dictionary<Guid, CelularEnVenta>()
            : await db.CelularesEnVenta.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
    }

    public Task<IReadOnlySet<Guid>> ObtenerRecompradosAsync(IReadOnlyCollection<Guid> celularIds, CancellationToken ct) =>
        CelularRepositorio.RecompradosAsync(db, celularIds, ct);

    public async Task<IReadOnlyList<VentaDeCelular>> ListarVentasDeCelularesAsync(
        IReadOnlyCollection<Guid> ventaMostradorIds, CancellationToken ct) =>
        await db.VentasCelular
            .Where(v => v.VentaMostradorId != null && ventaMostradorIds.Contains(v.VentaMostradorId.Value))
            .ToListAsync(ct);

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

    public async Task BloquearCelularesAsync(IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        foreach (var id in celularIds.Distinct().Order())
        {
            await db.Database.ExecuteSqlAsync($"SELECT id FROM celulares_en_venta WHERE id = {id} FOR NO KEY UPDATE", ct);
        }
    }

    public async Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        foreach (var id in varianteIds.Distinct().Order())
        {
            await db.Database.ExecuteSqlAsync($"SELECT id FROM variantes_producto WHERE id = {id} FOR NO KEY UPDATE", ct);
        }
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
            ConstraintName: CelularEnVentaConfiguration.IndiceImei,
        })
        {
            throw new ConflictoDeImeiException();
        }
    }

    private static string EscaparLike(string texto) =>
        texto.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
