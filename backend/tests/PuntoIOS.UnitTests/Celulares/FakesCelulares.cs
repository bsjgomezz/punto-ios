using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Celulares.Costos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Locales;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Finanzas;

namespace PuntoIOS.UnitTests.Celulares;

internal sealed class CelularRepoEnMemoria : ICelularRepositorio
{
    public List<CelularEnVenta> Celulares { get; } = [];

    public List<FotoCelular> Fotos { get; } = [];

    public List<GastoReacondicionamiento> Gastos { get; } = [];

    public int Guardados { get; private set; }

    public int Bloqueos { get; private set; }

    public List<ReservaDeCelular> Reservas { get; } = [];

    public List<VentaDeCelular> Ventas { get; } = [];

    /// <summary>Fichas de cliente que "existen" (id → nombre, teléfono y si está anulada).</summary>
    public Dictionary<Guid, ClienteDeCelular> Clientes { get; } = [];

    public List<Local> Locales { get; } = [];

    /// <summary>Ids de las reservas bloqueadas, en orden.</summary>
    public List<Guid> ReservasBloqueadas { get; } = [];

    /// <summary>Ocultos por una venta caída (en la base real sale de la auditoría; lo prueban los tests de integración).</summary>
    public HashSet<Guid> ConVentaCaida { get; } = [];

    /// <summary>Pedidos de la tienda que "existen" (id → número).</summary>
    public Dictionary<Guid, string> NumerosDePedido { get; } = [];

    /// <summary>Cuántas veces se pidieron números de pedido (un listado los pide una sola vez por página).</summary>
    public int ConsultasDeNumeros { get; private set; }

    public Task<IReadOnlyDictionary<Guid, string>> ObtenerNumerosDePedidoAsync(IEnumerable<Guid> pedidoIds, CancellationToken ct)
    {
        ConsultasDeNumeros++;
        return Task.FromResult<IReadOnlyDictionary<Guid, string>>(
            pedidoIds.Distinct().Where(NumerosDePedido.ContainsKey).ToDictionary(id => id, id => NumerosDePedido[id]));
    }

    public Task<IReadOnlySet<Guid>> ObtenerConVentaCaidaAsync(IEnumerable<Guid> celularIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlySet<Guid>>(celularIds.Where(ConVentaCaida.Contains).ToHashSet());

    public Task<CelularEnVenta?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Celulares.FirstOrDefault(c => c.Id == id));

    public async Task<int> ContarAsync(FiltroDeCelulares filtro, CancellationToken ct) =>
        (await ListarAsync(filtro, new PageRequest(), ct)).TotalCount;

    public Task<PagedResult<CelularEnVenta>> ListarAsync(FiltroDeCelulares filtro, PageRequest pagina, CancellationToken ct)
    {
        var items = Celulares
            .Where(c => filtro.Estado is null || c.Estado == filtro.Estado)
            .Where(c => filtro.Pendiente != FiltrosDePendienteDeCelular.Publicar
                || (c.Estado == EstadosDeCelular.Oculto && ConVentaCaida.Contains(c.Id)))
            .Where(c => filtro.Pendiente != FiltrosDePendienteDeCelular.Costo
                || (c.Estado == EstadosDeCelular.Vendido && Ventas.Any(v => v.CelularId == c.Id && v.CostoTotalSnapshot is null)))
            .Where(c => filtro.Texto is null || c.Modelo.Contains(filtro.Texto, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.CreadoEn)
            .ToList();
        return Task.FromResult(new PagedResult<CelularEnVenta>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public Task<CelularEnVenta?> ObtenerEnStockPorImeiAsync(string imeiNormalizado, Guid? excluirId, CancellationToken ct) =>
        Task.FromResult(Celulares.FirstOrDefault(c =>
            c.Imei == imeiNormalizado
            && c.Estado is not (EstadosDeCelular.Archivado or EstadosDeCelular.Vendido)
            && c.Id != excluirId));

    public Task<VentaDeCelular?> ObtenerVentaAnteriorAsync(CelularEnVenta celular, CancellationToken ct) =>
        Task.FromResult(Ventas
            .Where(v => !v.EstaAnulada && v.CelularId != celular.Id && v.VendidaEn <= celular.CreadoEn)
            .Where(v => Celulares.Any(c => c.Id == v.CelularId && c.Imei == celular.Imei))
            .MaxBy(v => v.VendidaEn));

    public Task<T> EjecutarConCelularBloqueadoAsync<T>(Guid celularId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        Bloqueos++;
        return operacion(ct);
    }

    public Task<T> EjecutarConCelularBloqueadoAsync<T>(
        Guid celularId,
        Func<CancellationToken, Task<T>> operacion,
        Func<Func<CancellationToken, Task<T>>, CancellationToken, Task<T>> antes,
        CancellationToken ct) =>
        antes(token => EjecutarConCelularBloqueadoAsync(celularId, operacion, token), ct);

    public Task<IReadOnlySet<Guid>> ObtenerRecompradosAsync(IReadOnlyCollection<Guid> celularIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());

    public void Agregar(CelularEnVenta celular) => Celulares.Add(celular);

    public void AgregarFoto(FotoCelular foto) => Fotos.Add(foto);

    public Task<IReadOnlyList<FotoCelular>> ListarFotosAsync(Guid celularId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<FotoCelular>>(
            Fotos.Where(f => f.CelularId == celularId && !f.EstaEliminada).OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ToList());

    public Task<FotoCelular?> ObtenerFotoAsync(Guid celularId, Guid fotoId, CancellationToken ct) =>
        Task.FromResult(Fotos.FirstOrDefault(f => f.CelularId == celularId && f.Id == fotoId && !f.EstaEliminada));

    public Task<IReadOnlyDictionary<Guid, PortadaDeCelular>> ObtenerPortadasAsync(IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        var ids = celularIds.ToHashSet();
        IReadOnlyDictionary<Guid, PortadaDeCelular> portadas = Fotos
            .Where(f => ids.Contains(f.CelularId) && !f.EstaEliminada)
            .GroupBy(f => f.CelularId)
            .ToDictionary(g => g.Key, g => new PortadaDeCelular(g.Key, g.OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).First().Id, g.Count()));
        return Task.FromResult(portadas);
    }

    public void AgregarGasto(GastoReacondicionamiento gasto) => Gastos.Add(gasto);

    public void QuitarGasto(GastoReacondicionamiento gasto) => Gastos.Remove(gasto);

    public Task<IReadOnlyList<GastoReacondicionamiento>> ListarGastosAsync(Guid celularId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GastoReacondicionamiento>>(
            Gastos.Where(g => g.CelularId == celularId).OrderBy(g => g.CreadoEn).ToList());

    public Task<GastoReacondicionamiento?> ObtenerGastoAsync(Guid celularId, Guid gastoId, CancellationToken ct) =>
        Task.FromResult(Gastos.FirstOrDefault(g => g.CelularId == celularId && g.Id == gastoId));

    public Task<Local?> ObtenerLocalAsync(Guid localId, CancellationToken ct) =>
        Task.FromResult(Locales.FirstOrDefault(l => l.Id == localId));

    public Task<IReadOnlyDictionary<Guid, ClienteDeCelular>> ObtenerClientesAsync(IEnumerable<Guid> clienteIds, CancellationToken ct)
    {
        IReadOnlyDictionary<Guid, ClienteDeCelular> encontrados = clienteIds.Distinct()
            .Where(Clientes.ContainsKey)
            .ToDictionary(id => id, id => Clientes[id]);
        return Task.FromResult(encontrados);
    }

    public void AgregarReserva(ReservaDeCelular reserva) => Reservas.Add(reserva);

    public void AgregarVenta(VentaDeCelular venta) => Ventas.Add(venta);

    public Task<ReservaDeCelular?> ObtenerReservaActivaAsync(Guid celularId, CancellationToken ct) =>
        Task.FromResult(Reservas.FirstOrDefault(r => r.CelularId == celularId && r.EstaActiva));

    public Task<ReservaDeCelular?> ObtenerReservaAsync(Guid reservaId, CancellationToken ct) =>
        Task.FromResult(Reservas.FirstOrDefault(r => r.Id == reservaId));

    public Task<IReadOnlyList<ReservaDeCelular>> ListarUltimasReservasAsync(Guid celularId, int maximo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ReservaDeCelular>>(Reservas
            .Where(r => r.CelularId == celularId)
            .Select((r, i) => (r, i))
            .OrderByDescending(x => x.r.CreadaEn).ThenByDescending(x => x.i)
            .Take(maximo)
            .Select(x => x.r)
            .ToList());

    public Task<VentaDeCelular?> ObtenerVentaAsync(Guid celularId, CancellationToken ct) =>
        Task.FromResult(Ventas.FirstOrDefault(v => v.CelularId == celularId));

    public Task<PagedResult<ReservaConCelular>> ListarReservasAsync(string filtro, PageRequest pagina, CancellationToken ct)
    {
        var filas = Reservas
            .Where(r => filtro switch
            {
                FiltrosDeReservas.Activas => r.EstaActiva,
                FiltrosDeReservas.PorDecidir => r.DestinoSena == DestinosDeSena.PorDecidir,
                _ => true,
            })
            .Select(r => new ReservaConCelular(r, Celulares.Single(c => c.Id == r.CelularId)));
        var ordenadas = (filtro == FiltrosDeReservas.Activas
            ? filas.OrderBy(f => f.Reserva.VenceEn)
            : filas.OrderByDescending(f => f.Reserva.CreadaEn)).ToList();
        return Task.FromResult(new PagedResult<ReservaConCelular>(
            ordenadas.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, ordenadas.Count));
    }

    public Task<PagedResult<VentaConCelular>> ListarVentasAsync(
        DateTimeOffset? desde, DateTimeOffset? hasta, PageRequest pagina, CancellationToken ct)
    {
        var filas = Ventas
            .Where(v => (desde is null || v.VendidaEn >= desde) && (hasta is null || v.VendidaEn < hasta))
            .OrderByDescending(v => v.VendidaEn)
            .Select(v => new VentaConCelular(v, Celulares.Single(c => c.Id == v.CelularId)))
            .ToList();
        return Task.FromResult(new PagedResult<VentaConCelular>(
            filas.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, filas.Count));
    }

    public Task<IReadOnlyList<ReservaPorVencer>> ListarReservasVencidasAsync(DateTimeOffset ahora, int maximo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ReservaPorVencer>>(Reservas
            .Where(r => r.EstaActiva && r.VenceEn < ahora)
            .OrderBy(r => r.VenceEn)
            .Take(maximo)
            .Select(r => new ReservaPorVencer(r.Id, r.CelularId))
            .ToList());

    public Task BloquearReservaAsync(Guid reservaId, CancellationToken ct)
    {
        ReservasBloqueadas.Add(reservaId);
        return Task.CompletedTask;
    }

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }
}

/// <summary>La plata de los costos sobre un libro en memoria, para las pruebas que no la miran.</summary>
internal static class PagosDePrueba
{
    public static PagosDeCostos Nuevos() =>
        new(new RegistradorDeMovimientosDeDinero(new FinanzasRepoEnMemoria(Guid.NewGuid()), new LocalFijo(Guid.NewGuid())), TimeProvider.System);
}

/// <summary>Usuario autenticado con los permisos indicados (para lo que depende de celulares.ver_costos).</summary>
internal sealed class UsuarioConPermisos(Guid usuarioId, params string[] permisos) : ICurrentUserAccessor
{
    public CurrentUser? GetCurrentUser() => new("uid", "a@b.com", true, null, usuarioId, "Gestión", permisos);
}
