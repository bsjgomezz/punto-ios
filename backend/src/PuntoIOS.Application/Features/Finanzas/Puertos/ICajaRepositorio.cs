using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Puertos;

/// <summary>Ingresos y egresos de una caja (movimientos con su <c>caja_id</c>, sin el ajuste del cierre).</summary>
public sealed record TotalesDeCaja(decimal Ingresos, decimal Egresos)
{
    public static readonly TotalesDeCaja Cero = new(0m, 0m);
}

/// <summary>Cajas diarias del local actual (filtro global por local). Comparte la unidad de trabajo con el libro de dinero.</summary>
public interface ICajaRepositorio
{
    /// <summary>La caja abierta del local (con seguimiento), o null.</summary>
    Task<CajaDiaria?> ObtenerAbiertaAsync(CancellationToken ct);

    /// <summary>La última caja cerrada del local (por fecha de cierre), o null.</summary>
    Task<CajaDiaria?> ObtenerUltimaCerradaAsync(CancellationToken ct);

    /// <summary>
    /// Agrega la caja y guarda. False si otra caja del local quedó abierta al mismo tiempo (índice único parcial): en ese
    /// caso la caja no queda en la unidad de trabajo.
    /// </summary>
    Task<bool> IntentarAbrirAsync(CajaDiaria caja, CancellationToken ct);

    /// <summary>Bloquea en exclusiva (<c>FOR UPDATE</c>) la caja abierta del local, si hay; va dentro de una transacción.</summary>
    Task BloquearAbiertaAsync(CancellationToken ct);

    Task<TotalesDeCaja> TotalesAsync(Guid cajaId, CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, TotalesDeCaja>> TotalesPorCajaAsync(IReadOnlyCollection<Guid> cajaIds, CancellationToken ct);

    /// <summary>Movimientos de la caja, el más nuevo primero, hasta <paramref name="maximo"/>; y cuántos son en total.</summary>
    Task<(IReadOnlyList<MovimientoDeDinero> Items, int Total)> MovimientosAsync(Guid cajaId, int maximo, CancellationToken ct);

    /// <summary>Historial de cajas del local, la más nueva (por apertura) primero.</summary>
    Task<PagedResult<CajaDiaria>> ListarAsync(PageRequest pagina, CancellationToken ct);
}
