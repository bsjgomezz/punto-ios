using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Canjes.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.UnitTests.Canjes;

/// <summary>
/// Solicitudes de canje en memoria. Registra las transacciones, las cuentas y solicitudes bloqueadas, el último filtro del
/// panel y cuántas veces se guardó.
/// </summary>
internal sealed class CanjeRepoEnMemoria : ICanjeRepositorio
{
    private long _secuencia;

    public List<SolicitudDeCanje> Solicitudes { get; } = [];

    public List<Guid> CuentasBloqueadas { get; } = [];

    public List<Guid> SolicitudesBloqueadas { get; } = [];

    public FiltroDeCanjes? UltimoFiltro { get; private set; }

    public int Guardados { get; private set; }

    public int Transacciones { get; private set; }

    public Task<long> ReservarNumeroAsync(CancellationToken ct) => Task.FromResult(++_secuencia);

    public void Agregar(SolicitudDeCanje solicitud) => Solicitudes.Add(solicitud);

    public Task<SolicitudDeCanje?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Solicitudes.FirstOrDefault(s => s.Id == id));

    public Task<SolicitudDeCanje?> ObtenerDeLaCuentaAsync(Guid id, Guid cuentaClienteId, CancellationToken ct) =>
        Task.FromResult(Solicitudes.FirstOrDefault(s => s.Id == id && s.CuentaClienteId == cuentaClienteId));

    public Task<IReadOnlyList<DateTimeOffset>> ListarCreadasDesdeAsync(
        Guid cuentaClienteId, DateTimeOffset desde, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<DateTimeOffset>>(
            [.. Solicitudes.Where(s => s.CuentaClienteId == cuentaClienteId && s.CreadaEn > desde).Select(s => s.CreadaEn).Order()]);

    public Task<int> ContarAbiertasAsync(Guid cuentaClienteId, CancellationToken ct) =>
        Task.FromResult(Solicitudes.Count(s => s.CuentaClienteId == cuentaClienteId && EstadosDeCanje.EsAbierta(s.Estado)));

    public Task<PagedResult<SolicitudDeCanje>> ListarDeLaCuentaAsync(
        Guid cuentaClienteId, PageRequest pagina, CancellationToken ct)
    {
        var items = Solicitudes.Where(s => s.CuentaClienteId == cuentaClienteId).OrderByDescending(s => s.CreadaEn).ToList();
        return Task.FromResult(new PagedResult<SolicitudDeCanje>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public async Task<int> ContarAsync(FiltroDeCanjes filtro, CancellationToken ct) =>
        (await ListarAsync(filtro, new PageRequest(), ct)).TotalCount;

    public Task<PagedResult<SolicitudDeCanje>> ListarAsync(FiltroDeCanjes filtro, PageRequest pagina, CancellationToken ct)
    {
        UltimoFiltro = filtro;
        var palabras = Producto.NormalizarParaBusqueda(filtro.Texto ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var items = Solicitudes
            .Where(s => filtro.Estados is null || filtro.Estados.Contains(s.Estado))
            .Where(s => !filtro.SoloPlazoFinalizado
                || (s.Estado == EstadosDeCanje.Cotizada && s.PlazoVigenteHasta is { } plazo && plazo < filtro.Hoy))
            .Where(s => palabras.All(p => s.TextoBusqueda.Contains(p, StringComparison.Ordinal)))
            .OrderBy(s => s.Estado == EstadosDeCanje.Nueva ? 0 : 1)
            .ThenBy(s => s.Estado == EstadosDeCanje.Nueva ? s.CreadaEn : DateTimeOffset.MinValue)
            .ThenByDescending(s => s.ActualizadaEn)
            .ToList();
        return Task.FromResult(new PagedResult<SolicitudDeCanje>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        Transacciones++;
        return operacion(ct);
    }

    public Task BloquearCuentaAsync(Guid cuentaClienteId, CancellationToken ct)
    {
        CuentasBloqueadas.Add(cuentaClienteId);
        return Task.CompletedTask;
    }

    public Task BloquearSolicitudAsync(Guid solicitudId, CancellationToken ct)
    {
        SolicitudesBloqueadas.Add(solicitudId);
        return Task.CompletedTask;
    }

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }
}
