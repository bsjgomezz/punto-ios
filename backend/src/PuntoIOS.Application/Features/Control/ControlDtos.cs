using PuntoIOS.Application.Common.Pagination;

namespace PuntoIOS.Application.Features.Control;

public sealed record EstadoCantidadDto(string Estado, int Cantidad);

public sealed record PromedioReparacionDto(
    decimal? Dias30,
    int Muestras30,
    decimal? Dias90,
    int Muestras90);

public sealed record TecnicoTableroDto(
    Guid? TecnicoUsuarioId,
    string Nombre,
    IReadOnlyList<EstadoCantidadDto> PorEstado,
    int TotalActivas,
    int Atrasadas,
    PromedioReparacionDto Promedio);

public sealed record TableroControlDto(
    IReadOnlyList<TecnicoTableroDto> Tecnicos,
    int TotalActivas,
    int TotalAtrasadas);

public sealed record ConsumoRepuestoDto(
    Guid MovimientoId,
    DateTimeOffset Fecha,
    Guid? TecnicoUsuarioId,
    string TecnicoNombre,
    Guid OrdenId,
    long NumeroOrden,
    Guid ProductoId,
    string ProductoNombre,
    Guid VarianteId,
    string VarianteNombre,
    string Sku,
    int Cantidad,
    decimal? CostoUnitario,
    decimal? CostoTotal);

public sealed record MovimientoStockControlDto(
    Guid Id,
    DateTimeOffset Fecha,
    string Tipo,
    string? TipoNombre,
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
    Guid? UsuarioId,
    string UsuarioNombre);

public sealed record ListarConsumosControlQuery(
    DateOnly? Desde,
    DateOnly? Hasta,
    Guid? TecnicoUsuarioId,
    PageRequest Pagina);

public sealed record ListarMovimientosControlQuery(
    string? Tipo,
    Guid? UsuarioId,
    DateOnly? Desde,
    DateOnly? Hasta,
    bool IncluirAccesorios,
    PageRequest Pagina);
