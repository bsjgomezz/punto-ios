using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Mostrador;

/// <summary>
/// Ítem de la venta tal como llega del pedido (sin validar). <c>PrecioUnitario</c>: null = el de lista; menor que el de
/// lista exige ventas_mostrador.descuento.
/// </summary>
public sealed record ItemDeVentaPedido(Guid? VarianteId, int? Cantidad, decimal? PrecioUnitario);

public sealed record ItemDeVentaDeMostradorDto(
    Guid VarianteId,
    Guid ProductoId,
    string ProductoNombre,
    string VarianteNombre,
    string Sku,
    string TipoProducto,
    int Cantidad,
    decimal PrecioLista,
    decimal PrecioUnitario,
    decimal Subtotal)
{
    public static ItemDeVentaDeMostradorDto Desde(ItemDeVentaDeMostrador i) =>
        new(i.VarianteId, i.ProductoId, i.ProductoNombre, i.VarianteNombre, i.Sku, i.TipoProducto, i.Cantidad, i.PrecioLista,
            i.PrecioUnitario, i.Subtotal);
}

/// <summary>
/// Venta de mostrador (sin costos). <c>Cliente</c>: "Nombre Apellido" de la ficha, si tiene. <c>Usuario</c> y
/// <c>AnuladaPor</c>: nombres del personal (null si no se conocen).
/// </summary>
public sealed record VentaDeMostradorDto(
    Guid Id,
    string Numero,
    string Estado,
    IReadOnlyList<ItemDeVentaDeMostradorDto> Items,
    int Unidades,
    decimal Total,
    bool TieneDescuento,
    string MetodoPago,
    Guid? ClienteId,
    string? Cliente,
    string? Nota,
    string? Usuario,
    DateTimeOffset RegistradaEn,
    DateTimeOffset? AnuladaEn,
    string? AnuladaPor,
    string? MotivoAnulacion)
{
    public static VentaDeMostradorDto Desde(
        VentaDeMostrador v, IReadOnlyDictionary<Guid, string> usuarios, IReadOnlyDictionary<Guid, string> clientes) =>
        new(
            v.Id,
            v.Numero,
            v.Estado,
            v.Items.Select(ItemDeVentaDeMostradorDto.Desde).ToList(),
            v.CantidadDeUnidades,
            v.Total,
            v.TieneDescuento,
            v.MetodoPago,
            v.ClienteId,
            v.ClienteId is { } c ? clientes.GetValueOrDefault(c) : null,
            v.Nota,
            v.UsuarioId is { } u ? usuarios.GetValueOrDefault(u) : null,
            v.RegistradaEn,
            v.AnuladaEn,
            v.AnuladaPorUsuarioId is { } a ? usuarios.GetValueOrDefault(a) : null,
            v.MotivoAnulacion);
}

/// <summary>Total cobrado con un método de pago (solo ventas registradas, no anuladas).</summary>
public sealed record TotalPorMetodoDto(string Metodo, string Nombre, int Ventas, decimal Total);

/// <summary>Resumen del período: ventas registradas (no anuladas), su total y el desglose por método de pago.</summary>
public sealed record ResumenDeVentasDto(int Ventas, decimal Total, int Anuladas, IReadOnlyList<TotalPorMetodoDto> PorMetodo);

/// <summary>Ventas del período (paginadas, la más nueva primero) con el resumen de todo el período.</summary>
public sealed record ListadoDeVentasDto(PagedResult<VentaDeMostradorDto> Ventas, ResumenDeVentasDto Resumen);

/// <summary>
/// Variante que se puede vender en el mostrador: precio de lista y unidades disponibles (sin lo reservado). Sin costos.
/// </summary>
public sealed record VarianteParaVenderDto(
    Guid VarianteId,
    Guid ProductoId,
    string ProductoNombre,
    string VarianteNombre,
    string Sku,
    string TipoProducto,
    decimal Precio,
    int Disponible)
{
    public static VarianteParaVenderDto Desde(VarianteDeProducto v, Producto p) =>
        new(v.Id, p.Id, p.Nombre, v.Nombre, v.Sku, p.Tipo, v.Precio, Math.Max(v.Disponible, 0));
}

/// <summary>Una variante sin unidades disponibles suficientes: lo pedido y lo que hay sin reservar.</summary>
public sealed record ItemSinStockDto(Guid VarianteId, string ProductoNombre, string VarianteNombre, int Cantidad, int Disponible);

/// <summary>Errores de la venta de mostrador (S30b). El código viaja en <c>codigo</c> del ProblemDetails.</summary>
public static class ErroresDeMostrador
{
    /// <summary>Argentina no tiene horario de verano: el día de la venta se cuenta en UTC−03:00.</summary>
    public static readonly TimeSpan HusoHorario = TimeSpan.FromHours(-3);

    public static Error Inexistente() =>
        new(TipoError.NoEncontrado, "venta_inexistente", "La venta no existe.");

    public static Error YaAnulada() =>
        new(TipoError.Conflicto, "venta_ya_anulada", "La venta ya está anulada.");

    public static Error VarianteInexistente(Guid varianteId) =>
        new(
            TipoError.Validacion,
            "variante_inexistente",
            "Uno de los productos no existe. Recargá y buscalo de nuevo.",
            new Dictionary<string, object?> { ["varianteId"] = varianteId });

    /// <summary>La variante está dada de baja o su producto archivado.</summary>
    public static Error VarianteNoDisponible(Guid varianteId) =>
        new(
            TipoError.Conflicto,
            "variante_no_disponible",
            "Uno de los productos ya no se vende (está dado de baja o archivado).",
            new Dictionary<string, object?> { ["varianteId"] = varianteId });

    public static Error SinStockSuficiente(IReadOnlyList<ItemSinStockDto> items) =>
        new(
            TipoError.Conflicto,
            "sin_stock_suficiente",
            "No hay unidades disponibles suficientes (lo reservado por pedidos o reparaciones no se vende).",
            new Dictionary<string, object?> { ["items"] = items });

    public static Error PrecioInvalido(Guid varianteId) =>
        new(
            TipoError.Validacion,
            "precio_invalido",
            "El precio por unidad tiene que ser mayor a cero, con hasta 2 decimales, y no puede superar el de lista.",
            new Dictionary<string, object?> { ["varianteId"] = varianteId });

    public static Error SinPermisoDescuento() =>
        new(TipoError.Prohibido, "sin_permiso_descuento", "No tenés permiso para cobrar por debajo del precio de lista.");

    public static Error ClienteInexistente() =>
        new(TipoError.Validacion, "cliente_inexistente", "El cliente no existe.");

    public static Error Invalido(string codigo, string mensaje) => new(TipoError.Validacion, codigo, mensaje);

    /// <summary>Hoy, en días de Argentina.</summary>
    public static DateOnly Hoy(DateTimeOffset ahora) => DateOnly.FromDateTime(ahora.ToOffset(HusoHorario).DateTime);

    /// <summary>Comienzo del día (00:00 en Argentina) como instante, en UTC (PostgreSQL solo acepta offset 0).</summary>
    public static DateTimeOffset InicioDelDia(DateOnly dia) =>
        new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), HusoHorario).ToUniversalTime();

    public static string NombreDeMetodo(string metodo) => MetodosDePago.Catalogo.GetValueOrDefault(metodo, metodo);
}
