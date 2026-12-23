using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Consultar;

/// <param name="EfectoSobreSaldo">El monto con signo: positivo si entra plata a la cuenta, negativo si sale.</param>
public sealed record MovimientoDeDineroDto(
    Guid Id,
    DateTimeOffset Fecha,
    Guid CuentaId,
    string CuentaNombre,
    string Tipo,
    string Categoria,
    decimal Monto,
    decimal EfectoSobreSaldo,
    string Origen,
    Guid OrigenId,
    string? Descripcion,
    Guid? UsuarioId)
{
    public static MovimientoDeDineroDto Desde(MovimientoDeDinero m, IReadOnlyDictionary<Guid, string> nombresDeCuentas) => new(
        m.Id,
        m.Fecha,
        m.CuentaId,
        nombresDeCuentas.GetValueOrDefault(m.CuentaId, string.Empty),
        m.Tipo,
        m.Categoria,
        m.Monto,
        m.EfectoSobreSaldo,
        m.Origen,
        m.OrigenId,
        m.Descripcion,
        m.UsuarioId);
}

/// <summary>Una página del libro con lo que puede ver quien consulta.</summary>
/// <param name="TotalCount">Solo lo que se ve.</param>
/// <param name="HayMovimientosOcultos">Hay otros, con esos filtros, que no puede ver (<see cref="MovimientosOcultos"/>).</param>
public sealed record PaginaDeMovimientosDto(
    IReadOnlyList<MovimientoDeDineroDto> Items, int Page, int PageSize, int TotalCount, int TotalPages, bool HayMovimientosOcultos);

/// <param name="Desde">Primer día incluido (día de Argentina, UTC−03:00); null = sin límite.</param>
/// <param name="Hasta">Último día incluido (día de Argentina, UTC−03:00); null = sin límite.</param>
/// <param name="SortBy"><c>fecha</c> (por defecto) o <c>monto</c>.</param>
/// <param name="SortDirection"><c>desc</c> (por defecto) o <c>asc</c>.</param>
public sealed record ListarMovimientosDeDineroQuery(
    Guid? CuentaId, string? Origen, DateOnly? Desde, DateOnly? Hasta, string? SortBy, string? SortDirection, PageRequest Pagina);

/// <summary>
/// Libro de movimientos de dinero del local (<c>GET /finanzas/movimientos</c>), paginado; por defecto el más nuevo primero.
/// Filtros opcionales: cuenta, origen (<see cref="OrigenesDeMovimientoDeDinero"/>) y rango de días de Argentina
/// (inclusive). 400 <c>origen_invalido</c>, <c>rango_invalido</c> (desde posterior a hasta) u <c>orden_invalido</c>
/// (sortBy distinto de fecha/monto o sortDirection distinto de asc/desc). Una cuenta de otro local o inexistente da la
/// lista vacía.
/// </summary>
public sealed class ListarMovimientosDeDineroHandler(IFinanzasRepositorio finanzas, ICurrentUserAccessor usuarioActual)
{
    /// <summary>Argentina no tiene horario de verano: los días se cuentan en UTC−03:00.</summary>
    public static readonly TimeSpan HusoHorario = TimeSpan.FromHours(-3);

    public async Task<Resultado<PaginaDeMovimientosDto>> HandleAsync(ListarMovimientosDeDineroQuery consulta, CancellationToken ct)
    {
        var origen = string.IsNullOrWhiteSpace(consulta.Origen) ? null : consulta.Origen.Trim();
        if (origen is not null && !OrigenesDeMovimientoDeDinero.EsValido(origen))
        {
            return Resultado<PaginaDeMovimientosDto>.Falla(
                TipoError.Validacion, "origen_invalido", "El origen no existe.");
        }

        if (consulta.Desde is { } d && consulta.Hasta is { } h && d > h)
        {
            return Resultado<PaginaDeMovimientosDto>.Falla(
                TipoError.Validacion, "rango_invalido", "La fecha \"desde\" no puede ser posterior a \"hasta\".");
        }

        var sortBy = string.IsNullOrWhiteSpace(consulta.SortBy) ? "fecha" : consulta.SortBy.Trim().ToLowerInvariant();
        var direccion = string.IsNullOrWhiteSpace(consulta.SortDirection) ? "desc" : consulta.SortDirection.Trim().ToLowerInvariant();
        if (sortBy is not ("fecha" or "monto") || direccion is not ("asc" or "desc"))
        {
            return Resultado<PaginaDeMovimientosDto>.Falla(
                TipoError.Validacion, "orden_invalido", "Ordená por fecha o monto, ascendente (asc) o descendente (desc).");
        }

        var desde = consulta.Desde is { } inicio ? InicioDelDia(inicio) : (DateTimeOffset?)null;
        var hasta = consulta.Hasta is { } fin && fin < DateOnly.MaxValue ? InicioDelDia(fin.AddDays(1)) : (DateTimeOffset?)null;
        var filtro = new FiltroDeMovimientos(
            consulta.CuentaId, origen, desde, hasta, sortBy == "monto", direccion == "asc", MovimientosOcultos.Para(usuarioActual));
        var resultado = await finanzas.ListarMovimientosAsync(filtro, consulta.Pagina, ct);
        var cuentas = (await finanzas.ListarCuentasAsync(ct)).ToDictionary(c => c.Id, c => c.Nombre);
        return Resultado<PaginaDeMovimientosDto>.Ok(new PaginaDeMovimientosDto(
            resultado.Items.Select(m => MovimientoDeDineroDto.Desde(m, cuentas)).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount,
            resultado.TotalPages,
            await finanzas.HayOcultosAsync(filtro, ct)));
    }

    /// <summary>Comienzo del día de Argentina, en UTC (PostgreSQL solo guarda y compara instantes en UTC).</summary>
    internal static DateTimeOffset InicioDelDia(DateOnly dia) =>
        new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), HusoHorario).ToUniversalTime();
}
