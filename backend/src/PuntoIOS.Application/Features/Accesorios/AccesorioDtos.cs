using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Accesorios;

/// <summary>Tipo de accesorio con su nombre (<c>GET /accesorios/tipos</c>).</summary>
public sealed record TipoDeAccesorioDto(string Codigo, string Nombre);

/// <summary>Foto del producto: id y su posición (0 = portada).</summary>
public sealed record FotoProductoDto(Guid Id, int Orden)
{
    public static FotoProductoDto Desde(FotoProducto foto) => new(foto.Id, foto.Orden);
}

/// <summary>
/// Variante para el personal. <c>Costo</c>: null si quien consulta no tiene accesorios.ver_costos (repuestos.ver_costos
/// en un repuesto) o si no está cargado. <c>StockBajo</c>: activa y con el stock igual o menor a su mínimo. <c>StockReservado</c>: unidades reservadas
/// en pedidos de la tienda; <c>Disponible</c>: stock menos reservado (S23.10). <c>StockMinimo</c>: null sin
/// accesorios.stock_minimo (quien no lo configura solo ve <c>StockBajo</c>).
/// </summary>
public sealed record VarianteDto(
    Guid Id,
    string Nombre,
    string Sku,
    decimal Precio,
    decimal? Costo,
    int StockActual,
    int? StockMinimo,
    bool Activa,
    bool StockBajo,
    int StockReservado,
    int Disponible)
{
    public static VarianteDto Desde(VarianteDeProducto v, bool verCostos, bool verStockMinimo) =>
        new(
            v.Id,
            v.Nombre,
            v.Sku,
            v.Precio,
            verCostos ? v.Costo : null,
            v.StockActual,
            verStockMinimo ? v.StockMinimo : null,
            v.Activa,
            v.StockBajo,
            v.StockReservado,
            v.Disponible);
}

/// <summary>
/// Ficha completa del producto para el personal. <c>Fotos</c>: en su orden (la primera es la portada). <c>Variantes</c>:
/// todas (activas e inactivas), en el orden en que se crearon.
/// </summary>
public sealed record ProductoDto(
    Guid Id,
    string Tipo,
    string TipoNombre,
    string Nombre,
    string? Marca,
    string? Descripcion,
    IReadOnlyList<string> ModelosCompatibles,
    string Estado,
    IReadOnlyList<FotoProductoDto> Fotos,
    IReadOnlyList<VarianteDto> Variantes,
    DateTimeOffset CreadoEn)
{
    public static ProductoDto Desde(
        Producto p,
        IReadOnlyList<FotoProducto> fotos,
        IReadOnlyList<VarianteDeProducto> variantes,
        bool verCostos,
        bool verStockMinimo) =>
        new(
            p.Id,
            p.Tipo,
            TiposDeAccesorio.Nombre(p.Tipo),
            p.Nombre,
            p.Marca,
            p.Descripcion,
            p.ModelosCompatibles.ToList(),
            p.Estado,
            fotos.Select(FotoProductoDto.Desde).ToList(),
            variantes.Select(v => VarianteDto.Desde(v, verCostos, verStockMinimo)).ToList(),
            p.CreadoEn);
}

/// <summary>
/// Fila del listado del panel. Cantidad de variantes, stock total y rango de precio se calculan sobre las variantes
/// ACTIVAS (sin ninguna: 0, 0 y null). <c>StockBajo</c>: alguna variante activa con stock igual o menor a su mínimo.
/// <c>PortadaFotoId</c>: null si todavía no tiene fotos. Nunca lleva costos.
/// </summary>
public sealed record ProductoResumenDto(
    Guid Id,
    string Tipo,
    string TipoNombre,
    string Nombre,
    string? Marca,
    string Estado,
    Guid? PortadaFotoId,
    int CantidadVariantes,
    int StockTotal,
    decimal? PrecioDesde,
    decimal? PrecioHasta,
    bool StockBajo)
{
    public static ProductoResumenDto Desde(Producto p, PortadaDeProducto? portada, IReadOnlyList<VarianteDeProducto> variantes)
    {
        var activas = variantes.Where(v => v.Activa).ToList();
        return new ProductoResumenDto(
            p.Id,
            p.Tipo,
            TiposDeAccesorio.Nombre(p.Tipo),
            p.Nombre,
            p.Marca,
            p.Estado,
            portada?.FotoId,
            activas.Count,
            activas.Sum(v => v.StockActual),
            activas.Count == 0 ? null : (decimal?)activas.Min(v => v.Precio),
            activas.Count == 0 ? null : (decimal?)activas.Max(v => v.Precio),
            activas.Any(v => v.StockBajo));
    }
}

/// <summary>
/// Movimiento de stock. <c>Cantidad</c>: siempre positiva (el tipo dice si sumó o restó). <c>CostoUnitario</c>: null sin
/// accesorios.ver_costos (repuestos.ver_costos en un repuesto). <c>Usuario</c>: nombre de quien lo registró (null si no se conoce).
/// </summary>
public sealed record MovimientoDto(
    Guid Id,
    string Tipo,
    int Cantidad,
    int StockResultante,
    string? Motivo,
    decimal? CostoUnitario,
    string? Usuario,
    DateTimeOffset Fecha)
{
    public static MovimientoDto Desde(MovimientoDeStock m, IReadOnlyDictionary<Guid, string> nombres, bool verCostos) =>
        new(
            m.Id,
            m.Tipo,
            m.Cantidad,
            m.StockResultante,
            m.Motivo,
            verCostos ? m.CostoUnitario : null,
            m.UsuarioId is { } id ? nombres.GetValueOrDefault(id) : null,
            m.Fecha);
}

/// <summary>
/// Arma la ficha completa; los costos solo si quien consulta tiene accesorios.ver_costos (repuestos.ver_costos si el
/// producto es un repuesto, S29b).
/// </summary>
internal static class FichaDeProducto
{
    public static bool PuedeVerCostos(ICurrentUserAccessor usuarioActual, Producto producto) =>
        AccesoPorTipo.PuedeVerCostos(usuarioActual, producto.Tipo);

    /// <summary>Ver y cambiar el stock mínimo (accesorios.stock_minimo), para accesorios y repuestos por igual.</summary>
    public static bool PuedeConfigurarStockMinimo(ICurrentUserAccessor usuarioActual) =>
        AccesoPorTipo.Tiene(usuarioActual, Permisos.AccesoriosStockMinimo);

    /// <summary>La ficha con lo que puede ver quien consulta (costos y stock mínimo).</summary>
    public static ProductoDto Desde(
        Producto producto,
        IReadOnlyList<FotoProducto> fotos,
        IReadOnlyList<VarianteDeProducto> variantes,
        ICurrentUserAccessor usuarioActual) =>
        ProductoDto.Desde(
            producto, fotos, variantes, PuedeVerCostos(usuarioActual, producto), PuedeConfigurarStockMinimo(usuarioActual));

    /// <summary>Lee las fotos y las variantes del producto y arma la ficha.</summary>
    public static async Task<ProductoDto> ArmarAsync(
        IProductoRepositorio productos, Producto producto, ICurrentUserAccessor usuarioActual, CancellationToken ct)
    {
        var fotos = await productos.ListarFotosAsync(producto.Id, ct);
        var variantes = await productos.ListarVariantesAsync(producto.Id, ct);
        return Desde(producto, fotos, variantes, usuarioActual);
    }
}
