using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Compras;

namespace PuntoIOS.Application.Features.Compras;

/// <summary>Ítem de una compra tal como llega del pedido (sin validar).</summary>
public sealed record ItemDeCompraPedido(Guid? VarianteId, int? Cantidad, decimal? CostoUnitario);

/// <summary>Ítem de la compra: variante, nombres copiados al comprar, cantidad, costo unitario y subtotal.</summary>
public sealed record ItemDeCompraDto(
    Guid VarianteId,
    Guid ProductoId,
    string ProductoNombre,
    string VarianteNombre,
    int Cantidad,
    decimal CostoUnitario,
    decimal Subtotal)
{
    public static ItemDeCompraDto Desde(ItemDeCompra i) =>
        new(i.VarianteId, i.ProductoId, i.ProductoNombre, i.VarianteNombre, i.Cantidad, i.CostoUnitario, i.Subtotal);
}

/// <summary>
/// Ficha de una compra. Lleva costos: la ve quien tiene compras.ver. <c>ProveedorNombre</c>: el nombre actual del
/// proveedor. <c>Usuario</c> y <c>AnuladaPor</c>: nombres del personal (null si no se conocen).
/// </summary>
public sealed record CompraDto(
    Guid Id,
    string Numero,
    Guid ProveedorId,
    string ProveedorNombre,
    DateOnly Fecha,
    string? Comprobante,
    string? Nota,
    string Estado,
    IReadOnlyList<ItemDeCompraDto> Items,
    int Unidades,
    decimal Total,
    string? Usuario,
    DateTimeOffset RegistradaEn,
    DateTimeOffset? AnuladaEn,
    string? AnuladaPor,
    string? MotivoAnulacion,
    string? CuentaPagoNombre = null)
{
    /// <param name="cuentaPagoNombre">Nombre de la cuenta "Pagada con" (S31), o null si la compra no tiene pago registrado.</param>
    public static CompraDto Desde(
        CompraAProveedor c, string proveedorNombre, IReadOnlyDictionary<Guid, string> usuarios, string? cuentaPagoNombre = null) =>
        new(
            c.Id,
            c.Numero,
            c.ProveedorId,
            proveedorNombre,
            c.Fecha,
            c.Comprobante,
            c.Nota,
            c.Estado,
            c.Items.Select(ItemDeCompraDto.Desde).ToList(),
            c.CantidadDeUnidades,
            c.Total,
            c.UsuarioId is { } u ? usuarios.GetValueOrDefault(u) : null,
            c.RegistradaEn,
            c.AnuladaEn,
            c.AnuladaPorUsuarioId is { } a ? usuarios.GetValueOrDefault(a) : null,
            c.MotivoAnulacion,
            cuentaPagoNombre);
}

/// <summary>Fila del listado de compras (con el total: la ve quien tiene compras.ver).</summary>
public sealed record CompraResumenDto(
    Guid Id,
    string Numero,
    Guid ProveedorId,
    string ProveedorNombre,
    DateOnly Fecha,
    string? Comprobante,
    string Estado,
    int CantidadItems,
    int Unidades,
    decimal Total,
    DateTimeOffset RegistradaEn)
{
    public static CompraResumenDto Desde(CompraAProveedor c, string proveedorNombre) =>
        new(
            c.Id,
            c.Numero,
            c.ProveedorId,
            proveedorNombre,
            c.Fecha,
            c.Comprobante,
            c.Estado,
            c.Items.Count,
            c.CantidadDeUnidades,
            c.Total,
            c.RegistradaEn);
}

/// <summary>Una variante que no alcanza para anular la compra: lo que la compra sumó y lo que hay sin reservar.</summary>
public sealed record ItemSinStockParaAnularDto(Guid VarianteId, string ProductoNombre, string VarianteNombre, int Cantidad, int Disponible);

/// <summary>Errores de las compras a proveedores (S29b). El código viaja en <c>codigo</c> del ProblemDetails.</summary>
public static class ComprasErrores
{
    /// <summary>Argentina no tiene horario de verano: el día de la compra se cuenta en UTC−03:00.</summary>
    public static readonly TimeSpan HusoHorario = TimeSpan.FromHours(-3);

    public static Error Inexistente() =>
        new(TipoError.NoEncontrado, "compra_inexistente", "La compra no existe.");

    public static Error YaAnulada() =>
        new(TipoError.Conflicto, "compra_ya_anulada", "La compra ya está anulada.");

    /// <summary><c>varianteId</c>: la que no existe en el local.</summary>
    public static Error VarianteInexistente(Guid varianteId) =>
        new(
            TipoError.Validacion,
            "variante_inexistente",
            "Una de las variantes no existe. Recargá y elegila de nuevo.",
            new Dictionary<string, object?> { ["varianteId"] = varianteId });

    /// <summary>Sumar la compra dejaría la variante por encima del stock máximo.</summary>
    public static Error StockMaximo(Guid varianteId) =>
        new(
            TipoError.Validacion,
            "cantidad_invalida",
            "Con esa cantidad la variante superaría el stock máximo.",
            new Dictionary<string, object?> { ["varianteId"] = varianteId });

    /// <summary><c>items</c>: cada variante que no tiene sin reservar lo que la compra sumó.</summary>
    public static Error StockInsuficiente(IReadOnlyList<ItemSinStockParaAnularDto> items) =>
        new(
            TipoError.Conflicto,
            "stock_insuficiente",
            "No se puede anular: ya no queda (sin reservar) todo el stock que sumó la compra.",
            new Dictionary<string, object?> { ["items"] = items });

    public static Error Invalido(string codigo, string mensaje) => new(TipoError.Validacion, codigo, mensaje);

    /// <summary>Hoy, en días de Argentina.</summary>
    public static DateOnly Hoy(DateTimeOffset ahora) => DateOnly.FromDateTime(ahora.ToOffset(HusoHorario).DateTime);
}
