using PuntoIOS.Application.Common.Pagination;

namespace PuntoIOS.Application.Features.Control.Puertos;

public sealed record OrdenActivaControl(
    Guid? TecnicoUsuarioId,
    string Estado,
    DateOnly? FechaEstimadaEntrega);

public sealed record ReparacionCompletadaControl(
    Guid? TecnicoUsuarioId,
    DateTimeOffset RecibidoEn,
    DateTimeOffset ListoEn);

public sealed record ConsumoRepuestoFila(
    Guid MovimientoId,
    DateTimeOffset Fecha,
    Guid? TecnicoUsuarioId,
    Guid OrdenId,
    long NumeroOrden,
    Guid ProductoId,
    string ProductoNombre,
    Guid VarianteId,
    string VarianteNombre,
    string Sku,
    int Cantidad,
    decimal? CostoUnitario);

public sealed record MovimientoStockFila(
    Guid Id,
    DateTimeOffset Fecha,
    string Tipo,
    int Cantidad,
    int StockResultante,
    string? Motivo,
    decimal? CostoUnitario,
    Guid ProductoId,
    string ProductoNombre,
    string TipoProducto,
    Guid VarianteId,
    string VarianteNombre,
    string Sku,
    Guid? UsuarioId);

public sealed record FiltroConsumosControl(DateTimeOffset? Desde, DateTimeOffset? Hasta, Guid? TecnicoUsuarioId);

public sealed record FiltroMovimientosControl(
    string? Tipo,
    Guid? UsuarioId,
    DateTimeOffset? Desde,
    DateTimeOffset? Hasta,
    bool IncluirAccesorios);

/// <summary>Consultas de solo lectura para el control del taller (S30c). Todo scoped al local actual.</summary>
public interface IControlRepositorio
{
    /// <summary>Órdenes activas (ni entregadas ni canceladas), con el técnico, estado y fecha estimada.</summary>
    Task<IReadOnlyList<OrdenActivaControl>> ListarOrdenesActivasAsync(CancellationToken ct);

    /// <summary>
    /// Reparaciones que llegaron a <c>listo_para_retirar</c> desde <paramref name="desde"/> (instante inclusive),
    /// con el momento en que se recibió y el momento en que quedó lista, a partir del historial de estados.
    /// </summary>
    Task<IReadOnlyList<ReparacionCompletadaControl>> ListarReparacionesCompletadasAsync(
        DateTimeOffset desde, CancellationToken ct);

    /// <summary>Movimientos de consumo de repuestos en reparaciones, con la orden y el técnico de la orden.</summary>
    Task<PagedResult<ConsumoRepuestoFila>> ListarConsumosAsync(
        FiltroConsumosControl filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>Movimientos de stock de repuestos (y accesorios si se pide), del más reciente al más antiguo.</summary>
    Task<PagedResult<MovimientoStockFila>> ListarMovimientosAsync(
        FiltroMovimientosControl filtro, PageRequest pagina, CancellationToken ct);
}
