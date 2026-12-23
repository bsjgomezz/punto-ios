using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Canjes.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Canjes;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Solicitudes de canje (plan canje), del local actual por el filtro global. Los bloqueos son <c>SELECT … FOR UPDATE</c>
/// dentro de la transacción de <see cref="EjecutarEnTransaccionAsync{T}"/>, con orden fijo: cuenta, después solicitud.
/// </summary>
internal sealed class CanjeRepositorio(PuntoIosDbContext db) : ICanjeRepositorio
{
    public Task<long> ReservarNumeroAsync(CancellationToken ct) =>
        db.Database.SqlQueryRaw<long>(
            $"SELECT nextval('{SolicitudDeCanjeConfiguration.SecuenciaNumero}') AS \"Value\"").SingleAsync(ct);

    public void Agregar(SolicitudDeCanje solicitud) => db.SolicitudesCanje.Add(solicitud);

    public Task<SolicitudDeCanje?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.SolicitudesCanje.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<SolicitudDeCanje?> ObtenerDeLaCuentaAsync(Guid id, Guid cuentaClienteId, CancellationToken ct) =>
        db.SolicitudesCanje.FirstOrDefaultAsync(s => s.Id == id && s.CuentaClienteId == cuentaClienteId, ct);

    public async Task<IReadOnlyList<DateTimeOffset>> ListarCreadasDesdeAsync(
        Guid cuentaClienteId, DateTimeOffset desde, CancellationToken ct) =>
        await db.SolicitudesCanje
            .Where(s => s.CuentaClienteId == cuentaClienteId && s.CreadaEn > desde)
            .OrderBy(s => s.CreadaEn)
            .Select(s => s.CreadaEn)
            .ToListAsync(ct);

    public Task<int> ContarAbiertasAsync(Guid cuentaClienteId, CancellationToken ct) =>
        db.SolicitudesCanje.CountAsync(
            s => s.CuentaClienteId == cuentaClienteId
                && (s.Estado == EstadosDeCanje.Nueva
                    || s.Estado == EstadosDeCanje.Cotizada
                    || s.Estado == EstadosDeCanje.Aceptada),
            ct);

    public async Task<PagedResult<SolicitudDeCanje>> ListarDeLaCuentaAsync(
        Guid cuentaClienteId, PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.SolicitudesCanje.AsNoTracking().Where(s => s.CuentaClienteId == cuentaClienteId);
        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(s => s.CreadaEn).ThenByDescending(s => s.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<SolicitudDeCanje>(items, pagina.Page, pagina.PageSize, total);
    }

    public Task<int> ContarAsync(FiltroDeCanjes filtro, CancellationToken ct) => Filtrar(filtro).CountAsync(ct);

    /// <summary>Las solicitudes que cumplen el filtro, sin ordenar: la única regla para la lista y para contarlas.</summary>
    private IQueryable<SolicitudDeCanje> Filtrar(FiltroDeCanjes filtro)
    {
        IQueryable<SolicitudDeCanje> consulta = db.SolicitudesCanje.AsNoTracking();
        if (filtro.Estados is { } estados)
        {
            var lista = estados.ToList();
            consulta = consulta.Where(s => lista.Contains(s.Estado));
        }

        if (filtro.SoloPlazoFinalizado)
        {
            var hoy = filtro.Hoy;
            consulta = consulta.Where(s => s.Estado == EstadosDeCanje.Cotizada && s.PlazoVigenteHasta < hoy);
        }

        // Cada palabra tiene que aparecer en el texto de búsqueda (número, nombre, teléfono e IMEI, ya normalizados).
        foreach (var palabra in (filtro.Texto ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var patron = $"%{EscaparLike(Producto.NormalizarParaBusqueda(palabra))}%";
            consulta = consulta.Where(s => EF.Functions.Like(s.TextoBusqueda, patron));
        }

        return consulta;
    }

    public async Task<PagedResult<SolicitudDeCanje>> ListarAsync(FiltroDeCanjes filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta = Filtrar(filtro);
        var total = await consulta.CountAsync(ct);

        // Nuevas primero (la más vieja primero), después el resto por última actualización (la más reciente primero).
        var items = await consulta
            .OrderBy(s => s.Estado == EstadosDeCanje.Nueva ? 0 : 1)
            .ThenBy(s => s.Estado == EstadosDeCanje.Nueva ? (DateTimeOffset?)s.CreadaEn : null)
            .ThenByDescending(s => s.ActualizadaEn)
            .ThenByDescending(s => s.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<SolicitudDeCanje>(items, pagina.Page, pagina.PageSize, total);
    }

    /// <summary>Estrategia de ejecución, seguimiento limpio y transacción explícita (como los pedidos).</summary>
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

    public Task BloquearSolicitudAsync(Guid solicitudId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM solicitudes_canje WHERE id = {solicitudId} FOR UPDATE", ct);

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
