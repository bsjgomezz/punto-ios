using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.UnitTests.Celulares;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>
/// Pedidos, carrito y accesorios en memoria. Registra las transacciones y el orden en que se bloquean las variantes para
/// poder revisar que siempre sea por id. Los celulares son los del <see cref="CelularRepoEnMemoria"/> del test, si se pasa:
/// los mismos en los dos.
/// </summary>
internal sealed class PedidoRepoEnMemoria(CelularRepoEnMemoria? celulares = null) : IPedidoRepositorio
{
    private readonly CelularRepoEnMemoria _celulares = celulares ?? new CelularRepoEnMemoria();
    private long _secuencia;

    public List<Producto> Productos { get; } = [];

    public List<VarianteDeProducto> Variantes { get; } = [];

    /// <summary>Portada de cada producto (los que no figuran no tienen fotos).</summary>
    public Dictionary<Guid, Guid> Portadas { get; } = [];

    public List<ItemDeCarrito> Carrito { get; } = [];

    public List<CelularDeCarrito> CelularesDelCarrito { get; } = [];

    public List<PedidoDeTienda> Pedidos { get; } = [];

    public List<MovimientoDeStock> Movimientos { get; } = [];

    /// <summary>El local con sus datos para transferir (null = no existe).</summary>
    public Local? Local { get; set; }

    /// <summary>El filtro de la última llamada a <see cref="ListarAsync"/>.</summary>
    public FiltroDePedidos? UltimoFiltro { get; private set; }

    public int Guardados { get; private set; }

    public int Transacciones { get; private set; }

    /// <summary>Qué se bloqueó, en orden: "cuenta", "pedido", "celulares" o "variantes".</summary>
    public List<string> Bloqueos { get; } = [];

    public List<Guid> CuentasBloqueadas { get; } = [];

    public List<Guid> PedidosBloqueados { get; } = [];

    /// <summary>Cada llamada a <see cref="BloquearVariantesAsync"/>, con los ids tal como llegaron (el orden lo pone EF).</summary>
    public List<List<Guid>> BloqueosDeVariantes { get; } = [];

    public Task<IReadOnlyList<ItemDeCarrito>> ListarCarritoAsync(Guid cuentaClienteId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ItemDeCarrito>>(
            Carrito.Where(i => i.CuentaClienteId == cuentaClienteId).OrderBy(i => i.AgregadoEn).ThenBy(i => i.Id).ToList());

    public void AgregarAlCarrito(ItemDeCarrito item) => Carrito.Add(item);

    public void QuitarDelCarrito(ItemDeCarrito item) => Carrito.Remove(item);

    public Task<IReadOnlyList<CelularDeCarrito>> ListarCelularesDelCarritoAsync(Guid cuentaClienteId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CelularDeCarrito>>(CelularesDelCarrito
            .Where(c => c.CuentaClienteId == cuentaClienteId).OrderBy(c => c.AgregadoEn).ThenBy(c => c.Id).ToList());

    public void AgregarAlCarrito(CelularDeCarrito celular) => CelularesDelCarrito.Add(celular);

    public void QuitarDelCarrito(CelularDeCarrito celular) => CelularesDelCarrito.Remove(celular);

    public async Task<IReadOnlyDictionary<Guid, CelularEnTienda>> ObtenerCelularesAsync(
        IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        var ids = celularIds.ToHashSet();
        var portadas = await _celulares.ObtenerPortadasAsync(ids, ct);
        return _celulares.Celulares
            .Where(c => ids.Contains(c.Id))
            .ToDictionary(c => c.Id, c => new CelularEnTienda(c, portadas.GetValueOrDefault(c.Id)?.FotoId));
    }

    public Task<int> ContarCelularesSinPagarAsync(Guid cuentaClienteId, CancellationToken ct) =>
        Task.FromResult(_celulares.Celulares.Count(c => Pedidos.Any(p => p.Id == c.ReservadoPorPedidoId
            && p.CuentaClienteId == cuentaClienteId && p.EstaActivo && p.EstadoDePago != EstadosDePago.Pagado)));

    public Task<IReadOnlyList<DateTimeOffset>> ListarPedidosConCelularesDelTelefonoAsync(
        string telefono, DateTimeOffset desde, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<DateTimeOffset>>(
            [.. Pedidos.Where(p => p.CreadoEn > desde && p.Celulares.Count > 0 && p.TelefonoCliente == telefono).Select(p => p.CreadoEn).Order()]);

    public Task<FotoCelular?> ObtenerFotoDeCelularAsync(Guid celularId, Guid fotoId, CancellationToken ct) =>
        Task.FromResult(_celulares.Fotos.FirstOrDefault(f => f.CelularId == celularId && f.Id == fotoId));

    public Task<IReadOnlyDictionary<Guid, VarianteEnVenta>> ObtenerVariantesAsync(
        IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        var ids = varianteIds.ToHashSet();
        IReadOnlyDictionary<Guid, VarianteEnVenta> resultado = Variantes
            .Where(v => ids.Contains(v.Id))
            .Select(v => (Variante: v, Producto: Productos.FirstOrDefault(p => p.Id == v.ProductoId)))
            .Where(x => x.Producto is not null)
            .ToDictionary(
                x => x.Variante.Id,
                x => new VarianteEnVenta(
                    x.Variante, x.Producto!, Portadas.TryGetValue(x.Producto!.Id, out var foto) ? foto : null));
        return Task.FromResult(resultado);
    }

    public Task<long> ReservarNumeroAsync(CancellationToken ct) => Task.FromResult(++_secuencia);

    public Task<Local?> ObtenerLocalAsync(Guid localId, CancellationToken ct) =>
        Task.FromResult(Local?.Id == localId ? Local : null);

    public void Agregar(PedidoDeTienda pedido) => Pedidos.Add(pedido);

    public void AgregarMovimiento(MovimientoDeStock movimiento) => Movimientos.Add(movimiento);

    public Task<PedidoDeTienda?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Pedidos.FirstOrDefault(p => p.Id == id));

    public Task<PedidoDeTienda?> ObtenerDeLaCuentaAsync(Guid id, Guid cuentaClienteId, CancellationToken ct) =>
        Task.FromResult(Pedidos.FirstOrDefault(p => p.Id == id && p.CuentaClienteId == cuentaClienteId));

    public Task<int> ContarActivosAsync(Guid cuentaClienteId, CancellationToken ct) =>
        Task.FromResult(Pedidos.Count(p => p.CuentaClienteId == cuentaClienteId && p.EstaActivo));

    public Task<PagedResult<PedidoDeTienda>> ListarDeLaCuentaAsync(
        Guid cuentaClienteId, PageRequest pagina, CancellationToken ct)
    {
        var items = Pedidos.Where(p => p.CuentaClienteId == cuentaClienteId).OrderByDescending(p => p.CreadoEn).ToList();
        return Task.FromResult(new PagedResult<PedidoDeTienda>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public Task<int> ContarAsync(FiltroDePedidos filtro, CancellationToken ct) => Task.FromResult(Filtrar(filtro).Count());

    private IEnumerable<PedidoDeTienda> Filtrar(FiltroDePedidos filtro) =>
        Pedidos
            .Where(p => filtro.Estados is null || filtro.Estados.Contains(p.Estado))
            .Where(p => filtro.EstadosDePago is null || filtro.EstadosDePago.Contains(p.EstadoDePago))
            .Where(p => !filtro.PorEntregar || (p.EstaActivo && p.EstadoDePago == EstadosDePago.Pagado))
            .Where(p => filtro.Texto is null
                || p.TextoBusqueda.Contains(Producto.NormalizarParaBusqueda(filtro.Texto), StringComparison.Ordinal));

    public Task<PagedResult<PedidoDeTienda>> ListarAsync(FiltroDePedidos filtro, PageRequest pagina, CancellationToken ct)
    {
        UltimoFiltro = filtro;
        var items = Filtrar(filtro)
            .OrderBy(p => p.Estado == EstadosDePedido.Pendiente ? 0 : p.Estado == EstadosDePedido.Preparado ? 1 : 2)
            .ThenBy(p => p.Estado == EstadosDePedido.Pendiente ? p.VenceEn : DateTimeOffset.MinValue)
            .ThenBy(p => p.Estado == EstadosDePedido.Preparado ? p.CreadoEn : DateTimeOffset.MinValue)
            .ThenByDescending(p => p.CreadoEn)
            .ToList();
        return Task.FromResult(new PagedResult<PedidoDeTienda>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public Task<IReadOnlyList<Guid>> ListarVencidosAsync(DateTimeOffset ahora, int maximo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            Pedidos.Where(p => p.Vencido(ahora))
                .OrderBy(p => p.VenceEn).Take(maximo).Select(p => p.Id).ToList());

    public Task<IReadOnlyList<Guid>> ListarConComprobanteSinRecordarAsync(
        DateTimeOffset subidosHasta, int maximo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(Pedidos
            .Where(p => p.EstaActivo && p.EstadoDePago == EstadosDePago.Informado && p.RecordatorioDeComprobanteEn is null
                && p.Comprobantes[^1].SubidoEn <= subidosHasta)
            .OrderBy(p => p.CreadoEn).Take(maximo).Select(p => p.Id).ToList());

    public Task<IReadOnlyList<Guid>> ListarConCelularesPorLiberarAsync(
        DateTimeOffset recordadosHasta, int maximo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(Pedidos
            .Where(p => p.Estado == EstadosDePedido.Pendiente && p.EstadoDePago == EstadosDePago.Informado
                && p.CelularesLiberadosEn is null && p.RecordatorioDeComprobanteEn <= recordadosHasta && p.Celulares.Count > 0)
            .OrderBy(p => p.RecordatorioDeComprobanteEn).Take(maximo).Select(p => p.Id).ToList());

    public Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        Transacciones++;
        return operacion(ct);
    }

    public Task BloquearCuentaAsync(Guid cuentaClienteId, CancellationToken ct)
    {
        Bloqueos.Add("cuenta");
        CuentasBloqueadas.Add(cuentaClienteId);
        return Task.CompletedTask;
    }

    public Task BloquearPedidoAsync(Guid pedidoId, CancellationToken ct)
    {
        Bloqueos.Add("pedido");
        PedidosBloqueados.Add(pedidoId);
        return Task.CompletedTask;
    }

    public Task BloquearCelularesAsync(IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        Bloqueos.Add("celulares");
        return Task.CompletedTask;
    }

    public Task BloquearVariantesAsync(IEnumerable<Guid> varianteIds, CancellationToken ct)
    {
        Bloqueos.Add("variantes");
        BloqueosDeVariantes.Add(varianteIds.ToList());
        return Task.CompletedTask;
    }

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }
}
