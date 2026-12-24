using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Pedidos de la tienda y carrito de las cuentas de cliente (S23.10). Pedidos, variantes, productos, celulares y fotos
/// pasan por el filtro global por local; el carrito es de la cuenta. Los bloqueos van dentro de la transacción de
/// <see cref="EjecutarEnTransaccionAsync{T}"/>, con orden fijo: cuenta, pedido, celulares (por id) y variantes (por id). La
/// cuenta y el pedido, <c>SELECT … FOR UPDATE</c>; los celulares y las variantes, <c>FOR NO KEY UPDATE</c>: se excluyen
/// igual entre sí y con cualquier <c>FOR UPDATE</c> o cambio de la fila, pero no con el <c>FOR KEY SHARE</c> que toma la
/// clave foránea al guardar un carrito (en cualquier orden), que si no se trababa con un pedido. Alcanza porque esas filas
/// no se borran ni cambian de clave.
/// </summary>
internal sealed class PedidoRepositorio(PuntoIosDbContext db) : IPedidoRepositorio
{
    public async Task<IReadOnlyList<ItemDeCarrito>> ListarCarritoAsync(Guid cuentaClienteId, CancellationToken ct) =>
        await db.ItemsCarrito
            .Where(i => i.CuentaClienteId == cuentaClienteId)
            .OrderBy(i => i.AgregadoEn).ThenBy(i => i.Id)
            .ToListAsync(ct);

    public void AgregarAlCarrito(ItemDeCarrito item) => db.ItemsCarrito.Add(item);

    public void QuitarDelCarrito(ItemDeCarrito item) => db.ItemsCarrito.Remove(item);

    public async Task<IReadOnlyList<CelularDeCarrito>> ListarCelularesDelCarritoAsync(Guid cuentaClienteId, CancellationToken ct) =>
        await db.CelularesCarrito
            .Where(c => c.CuentaClienteId == cuentaClienteId)
            .OrderBy(c => c.AgregadoEn).ThenBy(c => c.Id)
            .ToListAsync(ct);

    public void AgregarAlCarrito(CelularDeCarrito celular) => db.CelularesCarrito.Add(celular);

    public void QuitarDelCarrito(CelularDeCarrito celular) => db.CelularesCarrito.Remove(celular);

    public async Task<IReadOnlyDictionary<Guid, VarianteEnVenta>> ObtenerVariantesAsync(
        IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        var ids = varianteIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, VarianteEnVenta>();
        }

        var variantes = await db.VariantesProducto.Where(v => ids.Contains(v.Id)).ToListAsync(ct);
        var productoIds = variantes.Select(v => v.ProductoId).Distinct().ToList();
        var productos = productoIds.Count == 0
            ? new Dictionary<Guid, Producto>()
            : await db.Productos.Where(p => productoIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        // A lo sumo 6 fotos por producto y 20 variantes: se traen los ids y la portada se elige en memoria.
        var fotos = productoIds.Count == 0
            ? new List<FotoDeProducto>()
            : await db.FotosProducto
                .Where(f => productoIds.Contains(f.ProductoId) && f.EliminadaEn == null)
                .OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ThenBy(f => f.Id)
                .Select(f => new FotoDeProducto(f.ProductoId, f.Id))
                .ToListAsync(ct);
        var portadas = fotos.GroupBy(f => f.ProductoId).ToDictionary(g => g.Key, g => g.First().FotoId);

        var resultado = new Dictionary<Guid, VarianteEnVenta>();
        foreach (var variante in variantes)
        {
            if (productos.TryGetValue(variante.ProductoId, out var producto))
            {
                resultado[variante.Id] = new VarianteEnVenta(
                    variante, producto, portadas.TryGetValue(producto.Id, out var fotoId) ? fotoId : null);
            }
        }

        return resultado;
    }

    public async Task<IReadOnlyDictionary<Guid, CelularEnTienda>> ObtenerCelularesAsync(
        IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        var ids = celularIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, CelularEnTienda>();
        }

        var celulares = await db.CelularesEnVenta.Where(c => ids.Contains(c.Id)).ToListAsync(ct);

        // A lo sumo 6 fotos por celular y 20 celulares: se traen los ids y la portada se elige en memoria.
        var fotos = await db.FotosCelular
            .Where(f => ids.Contains(f.CelularId) && f.EliminadaEn == null)
            .OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ThenBy(f => f.Id)
            .Select(f => new { f.CelularId, f.Id })
            .ToListAsync(ct);
        var portadas = fotos.GroupBy(f => f.CelularId).ToDictionary(g => g.Key, g => g.First().Id);

        return celulares.ToDictionary(
            c => c.Id, c => new CelularEnTienda(c, portadas.TryGetValue(c.Id, out var fotoId) ? fotoId : null));
    }

    public Task<int> ContarCelularesSinPagarAsync(Guid cuentaClienteId, CancellationToken ct) =>
        db.CelularesEnVenta.CountAsync(
            c => db.PedidosTienda.Any(p => p.Id == c.ReservadoPorPedidoId
                && p.CuentaClienteId == cuentaClienteId
                && (p.Estado == EstadosDePedido.Pendiente || p.Estado == EstadosDePedido.Preparado)
                && p.EstadoDePago != EstadosDePago.Pagado),
            ct);

    public async Task<IReadOnlyList<DateTimeOffset>> ListarPedidosConCelularesDelTelefonoAsync(
        string telefono, DateTimeOffset desde, CancellationToken ct)
    {
        var normalizado = Cliente.NormalizarTelefono(telefono);
        var turno = $"pedido-celular:{normalizado}";
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({turno}, 0))", ct);

        // Los de un día son pocos: el teléfono se compara acá, con la misma regla que en Clientes.
        var recientes = await db.PedidosTienda.AsNoTracking()
            .Where(p => p.CreadoEn > desde && p.Celulares.Any())
            .OrderBy(p => p.CreadoEn)
            .Select(p => new { p.TelefonoCliente, p.CreadoEn })
            .ToListAsync(ct);
        return recientes.Where(p => Cliente.NormalizarTelefono(p.TelefonoCliente) == normalizado).Select(p => p.CreadoEn).ToList();
    }

    public Task<FotoCelular?> ObtenerFotoDeCelularAsync(Guid celularId, Guid fotoId, CancellationToken ct) =>
        db.FotosCelular.AsNoTracking().FirstOrDefaultAsync(f => f.CelularId == celularId && f.Id == fotoId, ct);

    public Task<long> ReservarNumeroAsync(CancellationToken ct) =>
        db.Database.SqlQueryRaw<long>(
            $"SELECT nextval('{PedidoDeTiendaConfiguration.SecuenciaNumero}') AS \"Value\"").SingleAsync(ct);

    public Task<Local?> ObtenerLocalAsync(Guid localId, CancellationToken ct) =>
        db.Locales.FirstOrDefaultAsync(l => l.Id == localId, ct);

    public void Agregar(PedidoDeTienda pedido) => db.PedidosTienda.Add(pedido);

    public void AgregarMovimiento(MovimientoDeStock movimiento) => db.MovimientosStock.Add(movimiento);

    public Task<PedidoDeTienda?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.PedidosTienda.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<PedidoDeTienda?> ObtenerDeLaCuentaAsync(Guid id, Guid cuentaClienteId, CancellationToken ct) =>
        db.PedidosTienda.FirstOrDefaultAsync(p => p.Id == id && p.CuentaClienteId == cuentaClienteId, ct);

    public Task<int> ContarActivosAsync(Guid cuentaClienteId, CancellationToken ct) =>
        db.PedidosTienda.CountAsync(
            p => p.CuentaClienteId == cuentaClienteId
                && (p.Estado == EstadosDePedido.Pendiente || p.Estado == EstadosDePedido.Preparado),
            ct);

    public async Task<PagedResult<PedidoDeTienda>> ListarDeLaCuentaAsync(
        Guid cuentaClienteId, PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.PedidosTienda.AsNoTracking().Where(p => p.CuentaClienteId == cuentaClienteId);
        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(p => p.CreadoEn).ThenByDescending(p => p.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<PedidoDeTienda>(items, pagina.Page, pagina.PageSize, total);
    }

    public Task<int> ContarAsync(FiltroDePedidos filtro, CancellationToken ct) => Filtrar(filtro).CountAsync(ct);

    /// <summary>Los pedidos que cumplen el filtro, sin ordenar: la única regla para la lista y para contarlos.</summary>
    private IQueryable<PedidoDeTienda> Filtrar(FiltroDePedidos filtro)
    {
        IQueryable<PedidoDeTienda> consulta = db.PedidosTienda.AsNoTracking();
        if (filtro.Estados is { } estados)
        {
            var lista = estados.ToList();
            consulta = consulta.Where(p => lista.Contains(p.Estado));
        }

        if (filtro.EstadosDePago is { } estadosDePago)
        {
            var lista = estadosDePago.ToList();
            consulta = consulta.Where(p => lista.Contains(p.EstadoDePago));
        }

        if (filtro.PorEntregar)
        {
            consulta = consulta.Where(p => p.EstadoDePago == EstadosDePago.Pagado
                && (p.Estado == EstadosDePedido.Pendiente || p.Estado == EstadosDePedido.Preparado));
        }

        // Cada palabra tiene que aparecer en el texto de búsqueda (número, nombre y teléfono, ya en minúsculas y sin tildes).
        foreach (var palabra in (filtro.Texto ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var patron = $"%{EscaparLike(Producto.NormalizarParaBusqueda(palabra))}%";
            consulta = consulta.Where(p => EF.Functions.Like(p.TextoBusqueda, patron));
        }

        return consulta;
    }

    public async Task<PagedResult<PedidoDeTienda>> ListarAsync(FiltroDePedidos filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta = Filtrar(filtro);
        var total = await consulta.CountAsync(ct);

        // Pendientes primero (el que vence antes), después preparados (el más viejo primero), después el resto (el más
        // nuevo primero).
        var items = await consulta
            .OrderBy(p => p.Estado == EstadosDePedido.Pendiente ? 0 : p.Estado == EstadosDePedido.Preparado ? 1 : 2)
            .ThenBy(p => p.Estado == EstadosDePedido.Pendiente ? (DateTimeOffset?)p.VenceEn : null)
            .ThenBy(p => p.Estado == EstadosDePedido.Preparado ? (DateTimeOffset?)p.CreadoEn : null)
            .ThenByDescending(p => p.CreadoEn)
            .ThenByDescending(p => p.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<PedidoDeTienda>(items, pagina.Page, pagina.PageSize, total);
    }

    public async Task<IReadOnlyList<Guid>> ListarVencidosAsync(DateTimeOffset ahora, int maximo, CancellationToken ct) =>
        await db.PedidosTienda.AsNoTracking()
            .Where(p => p.Estado == EstadosDePedido.Pendiente && p.VenceEn <= ahora
                && (p.EstadoDePago == EstadosDePago.SinPagar || p.EstadoDePago == EstadosDePago.Rechazado))
            .OrderBy(p => p.VenceEn).ThenBy(p => p.Id)
            .Take(maximo)
            .Select(p => p.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListarConComprobanteSinRecordarAsync(
        DateTimeOffset subidosHasta, int maximo, CancellationToken ct) =>
        await db.PedidosTienda.AsNoTracking()
            .Where(p => (p.Estado == EstadosDePedido.Pendiente || p.Estado == EstadosDePedido.Preparado)
                && p.EstadoDePago == EstadosDePago.Informado
                && p.RecordatorioDeComprobanteEn == null
                && !p.Comprobantes.Any(c => c.SubidoEn > subidosHasta))
            .OrderBy(p => p.CreadoEn).ThenBy(p => p.Id)
            .Take(maximo)
            .Select(p => p.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListarConCelularesPorLiberarAsync(
        DateTimeOffset recordadosHasta, int maximo, CancellationToken ct) =>
        await db.PedidosTienda.AsNoTracking()
            .Where(p => p.Estado == EstadosDePedido.Pendiente
                && p.EstadoDePago == EstadosDePago.Informado
                && p.CelularesLiberadosEn == null
                && p.RecordatorioDeComprobanteEn <= recordadosHasta
                && p.Celulares.Any())
            .OrderBy(p => p.RecordatorioDeComprobanteEn).ThenBy(p => p.Id)
            .Take(maximo)
            .Select(p => p.Id)
            .ToListAsync(ct);

    /// <summary>Estrategia de ejecución, seguimiento limpio y transacción explícita (como los accesorios).</summary>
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

    public Task BloquearCuentaAsync(Guid cuentaClienteId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM cuentas_cliente WHERE id = {cuentaClienteId} FOR UPDATE", ct);

    public Task BloquearPedidoAsync(Guid pedidoId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM pedidos_tienda WHERE id = {pedidoId} FOR UPDATE", ct);

    /// <summary>De a una fila y siempre en el mismo orden (por id): dos transacciones nunca se esperan cruzadas.</summary>
    public async Task BloquearCelularesAsync(IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        foreach (var id in celularIds.Distinct().Order())
        {
            await db.Database.ExecuteSqlAsync($"SELECT id FROM celulares_en_venta WHERE id = {id} FOR NO KEY UPDATE", ct);
        }
    }

    /// <summary>De a una fila y siempre en el mismo orden (por id): dos transacciones nunca se esperan cruzadas.</summary>
    public async Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        foreach (var id in varianteIds.Distinct().Order())
        {
            await db.Database.ExecuteSqlAsync($"SELECT id FROM variantes_producto WHERE id = {id} FOR NO KEY UPDATE", ct);
        }
    }

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private sealed record FotoDeProducto(Guid ProductoId, Guid FotoId);
}
