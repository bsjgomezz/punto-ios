using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Mostrador;

/// <summary>
/// Ítem de la venta tal como llega del pedido (sin validar). <c>PrecioUnitario</c>: null = el de lista; menor que el de
/// lista exige ventas_mostrador.descuento.
/// </summary>
public sealed record ItemDeVentaPedido(Guid? VarianteId, int? Cantidad, decimal? PrecioUnitario);

/// <summary>
/// Celular de la venta tal como llega del pedido (sin validar). <c>Precio</c>: null = el de lista. <c>Garantia</c>: código de
/// <see cref="OpcionesDeGarantia"/>, obligatorio.
/// </summary>
public sealed record CelularDeVentaPedido(Guid? CelularId, decimal? Precio, string? Garantia);

/// <summary>Renglón de un accesorio (o de un repuesto, en ventas viejas).</summary>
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
        new(i.VarianteId!.Value, i.ProductoId!.Value, i.ProductoNombre, i.VarianteNombre, i.Sku, i.TipoProducto, i.Cantidad, i.PrecioLista,
            i.PrecioUnitario, i.Subtotal);
}

/// <summary>
/// Renglón de un celular, sin IMEI ni costos. <c>Nombre</c>: completo, "iPhone 13 128 GB Azul". <c>GarantiaVenceEn</c>: último
/// día de garantía; null sin garantía o si la venta está anulada (ya no hay garantía vigente).
/// </summary>
public sealed record CelularDeVentaDto(Guid CelularId, string Nombre, decimal Precio, string Garantia, DateOnly? GarantiaVenceEn)
{
    /// <param name="venta">La venta del celular que se hizo con ese renglón: de ahí sale la garantía.</param>
    public static CelularDeVentaDto Desde(ItemDeVentaDeMostrador i, VentaDeCelular venta) =>
        new(i.CelularId!.Value, i.NombreCompleto, i.PrecioUnitario, venta.Garantia, venta.EstaAnulada ? null : venta.GarantiaVenceEn);
}

/// <summary>
/// Venta de mostrador (sin costos). <c>Items</c>: solo los accesorios. <c>Celulares</c>: los celulares. <c>Unidades</c> y
/// <c>Total</c> cuentan todo. <c>Cliente</c>: "Nombre Apellido" de la ficha, si tiene. <c>Usuario</c> y
/// <c>AnuladaPor</c>: nombres del personal (null si no se conocen).
/// </summary>
public sealed record VentaDeMostradorDto(
    Guid Id,
    string Numero,
    string Estado,
    IReadOnlyList<ItemDeVentaDeMostradorDto> Items,
    IReadOnlyList<CelularDeVentaDto> Celulares,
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
    /// <param name="ventasDeCelulares">Las de los celulares de esta venta, por id del celular.</param>
    public static VentaDeMostradorDto Desde(
        VentaDeMostrador v,
        IReadOnlyDictionary<Guid, VentaDeCelular> ventasDeCelulares,
        IReadOnlyDictionary<Guid, string> usuarios,
        IReadOnlyDictionary<Guid, string> clientes) =>
        new(
            v.Id,
            v.Numero,
            v.Estado,
            v.Accesorios.Select(ItemDeVentaDeMostradorDto.Desde).ToList(),
            v.Celulares.Select(i => CelularDeVentaDto.Desde(i, ventasDeCelulares[i.CelularId!.Value])).ToList(),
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
/// Variante que se puede vender en el mostrador: precio de lista, unidades disponibles (sin lo reservado) y la portada del
/// producto (null si no tiene fotos). Sin costos.
/// </summary>
public sealed record VarianteParaVenderDto(
    Guid VarianteId,
    Guid ProductoId,
    string ProductoNombre,
    string VarianteNombre,
    string Sku,
    string TipoProducto,
    decimal Precio,
    int Disponible,
    Guid? PortadaFotoId)
{
    public static VarianteParaVenderDto Desde(VarianteDeProducto v, Producto p, Guid? portadaFotoId) =>
        new(v.Id, p.Id, p.Nombre, v.Nombre, v.Sku, p.Tipo, v.Precio, Math.Max(v.Disponible, 0), portadaFotoId);
}

/// <summary>
/// Celular que se puede vender en el mostrador. <c>Nombre</c>: el del modelo, "iPhone 13" (el almacenamiento y el color van
/// aparte). <c>PortadaFotoId</c>: null si no tiene fotos. Sin IMEI ni costos.
/// </summary>
public sealed record CelularParaVenderDto(
    Guid CelularId,
    string Nombre,
    string Almacenamiento,
    string? Color,
    string EstadoFisico,
    int? SaludBateria,
    decimal Precio,
    Guid? PortadaFotoId)
{
    public static CelularParaVenderDto Desde(CelularEnVenta c, Guid? portadaFotoId) =>
        new(
            c.Id,
            CelularEnVenta.NombreDelModelo(c.Marca, c.Modelo),
            c.Almacenamiento,
            c.Color,
            c.EstadoFisico,
            c.SaludBateria,
            c.PrecioVenta!.Value,
            portadaFotoId);
}

/// <summary>Un celular de la venta que no se puede vender o anular. <c>Nombre</c>: "iPhone 13 128 GB Azul", sin IMEI.</summary>
public sealed record CelularConProblemaDto(Guid CelularId, string Nombre);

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

    /// <summary>Un repuesto es para reparaciones: no se vende aunque alguien mande su variante.</summary>
    public static Error RepuestoNoSeVende(Guid varianteId, string nombre) =>
        new(
            TipoError.Conflicto,
            "repuesto_no_se_vende",
            $"\"{nombre}\" es un repuesto: los repuestos no se venden.",
            new Dictionary<string, object?> { ["varianteId"] = varianteId });

    /// <summary>Los que no están disponibles o no tienen precio: no se guarda nada y se dice cuáles son.</summary>
    public static Error CelularesNoDisponibles(IReadOnlyList<CelularConProblemaDto> celulares) =>
        new(
            TipoError.Conflicto,
            "celulares_no_disponibles",
            celulares.Count == 1
                ? $"{celulares[0].Nombre} ya no está disponible para vender."
                : $"Ya no están disponibles para vender: {string.Join(", ", celulares.Select(c => c.Nombre))}.",
            new Dictionary<string, object?> { ["celulares"] = celulares });

    /// <summary>Al anular: algún celular de la venta ya no está vendido por ella.</summary>
    public static Error CelularNoVendido(IReadOnlyList<CelularConProblemaDto> celulares) =>
        new(
            TipoError.Conflicto,
            "celular_no_vendido",
            $"No se puede anular: ya no figura vendido por esta venta: {string.Join(", ", celulares.Select(c => c.Nombre))}.",
            new Dictionary<string, object?> { ["celulares"] = celulares });

    /// <summary>Al anular: el celular volvió al local (recompra o canje) y tiene otra ficha con el mismo IMEI.</summary>
    public static Error CelularRecomprado(IReadOnlyList<CelularConProblemaDto> celulares) =>
        new(
            TipoError.Conflicto,
            "celular_recomprado",
            "No se puede anular: después de esta venta el equipo volvió al local y tiene otra ficha con el mismo IMEI: "
            + $"{string.Join(", ", celulares.Select(c => c.Nombre))}. Si esa ficha se cargó por error, archivala y probá de nuevo.",
            new Dictionary<string, object?> { ["celulares"] = celulares });

    public static Error SinPermisoCelulares() =>
        new(TipoError.Prohibido, "sin_permiso_celulares", "No tenés permiso para vender celulares.");

    /// <summary>El precio de un celular sigue la regla de su venta a mano: puede ser menor o mayor que el de lista.</summary>
    public static Error PrecioDeCelularInvalido(Guid celularId) =>
        ReservasYVentasErrores.PrecioFinal() with { Datos = new Dictionary<string, object?> { ["celularId"] = celularId } };

    public static Error GarantiaInvalida(Guid celularId) =>
        ReservasYVentasErrores.Garantia() with { Datos = new Dictionary<string, object?> { ["celularId"] = celularId } };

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
