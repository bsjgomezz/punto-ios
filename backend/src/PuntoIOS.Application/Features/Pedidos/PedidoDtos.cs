using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>Problemas de un ítem del carrito: null = sin problema.</summary>
public static class ProblemasDeCarrito
{
    /// <summary>Variante inactiva, producto no publicado o inexistente: precio 0, cantidad máxima 0.</summary>
    public const string NoDisponible = "no_disponible";

    /// <summary>No queda nada disponible (todo vendido o reservado).</summary>
    public const string SinStock = "sin_stock";

    /// <summary>La cantidad pedida superaba la máxima y se bajó.</summary>
    public const string CantidadReducida = "cantidad_reducida";
}

/// <summary>
/// Un ítem del carrito con el precio y la disponibilidad actuales. <c>CantidadMaxima</c>: <c>min(Disponible, 10)</c> (0 sin
/// stock o si no se vende); nunca revela el stock exacto por encima de 10. <c>Subtotal</c>: precio × cantidad de los ítems
/// que cuentan para el total (0 con <c>no_disponible</c> o <c>sin_stock</c>). <c>FotoId</c>: portada del producto o null.
/// </summary>
public sealed record ItemDeCarritoDto(
    Guid VarianteId,
    Guid ProductoId,
    string ProductoNombre,
    string VarianteNombre,
    Guid? FotoId,
    decimal Precio,
    int Cantidad,
    decimal Subtotal,
    int CantidadMaxima,
    string? Problema);

/// <summary>
/// Un celular del carrito (una unidad). <c>Problema</c>: null o <c>no_disponible</c> (reservado, vendido, oculto o sin
/// precio), con precio 0 y sin sumar al total. <c>FotoId</c>: la portada, solo si la foto pública se puede ver. Un borrador,
/// uno archivado o uno inexistente vuelven con los textos vacíos. Nunca lleva IMEI, costo, gastos ni ganancia.
/// </summary>
public sealed record CelularDeCarritoDto(
    Guid CelularId,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    Guid? FotoId,
    decimal Precio,
    string? Problema);

/// <summary>
/// Carrito con precios y problemas actuales, de accesorios (<c>Items</c>) y celulares. <c>Total</c>: solo lo que no tiene
/// problema o quedó con la cantidad reducida (ya ajustada).
/// </summary>
public sealed record CarritoDto(
    IReadOnlyList<ItemDeCarritoDto> Items,
    decimal Total,
    bool HayProblemas,
    IReadOnlyList<CelularDeCarritoDto> Celulares);

/// <summary>Ítem del pedido: la copia de nombres y precio del momento en que se pidió.</summary>
public sealed record ItemDePedidoDto(
    Guid VarianteId,
    Guid ProductoId,
    string ProductoNombre,
    string VarianteNombre,
    decimal PrecioUnitario,
    int Cantidad,
    decimal Subtotal)
{
    public static ItemDePedidoDto Desde(ItemDePedido i) =>
        new(i.VarianteId, i.ProductoId, i.ProductoNombre, i.VarianteNombre, i.PrecioUnitario, i.Cantidad, i.Subtotal);
}

/// <summary>
/// Celular del pedido (una unidad): la copia del equipo y del precio del momento en que se pidió. <c>TieneFoto</c>: la foto
/// se pide por el pedido, así se ve aunque el equipo ya no esté en la tienda. <c>Situacion</c>: null = apartado para el pedido, o
/// un código de <see cref="SituacionesDeCelular"/>. Nunca lleva IMEI, costo, gastos ni ganancia.
/// </summary>
public sealed record CelularDePedidoDto(
    Guid CelularId,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    bool TieneFoto,
    decimal Precio,
    string? Situacion = null)
{
    /// <summary><paramref name="enVenta"/>: los que se liberaron y siguen en la tienda (<see cref="CelularesLiberados"/>).</summary>
    public static IReadOnlyList<CelularDePedidoDto> DelPedido(PedidoDeTienda p, IReadOnlySet<Guid>? enVenta) =>
        p.Celulares
            .Select(c => new CelularDePedidoDto(
                c.CelularId, c.Marca, c.Modelo, c.Almacenamiento, c.Color, c.FotoId is not null, c.Precio,
                SituacionesDeCelular.De(p, c.CelularId, enVenta)))
            .ToList();
}

/// <summary>Qué pasó con un iPhone que se dejó de apartar porque nadie revisó el comprobante. Solo en pedidos activos.</summary>
public static class SituacionesDeCelular
{
    /// <summary>Volvió a la tienda y sigue ahí: al revisar el comprobante se aparta de nuevo.</summary>
    public const string EnVenta = "en_venta";

    /// <summary>Ya no está: lo reservó o compró otro, o el local lo sacó de la tienda.</summary>
    public const string NoDisponible = "no_disponible";

    // Con el comprobante ya revisado se intentó apartar de nuevo: el que falta no vuelve a este pedido aunque otro lo suelte.
    internal static string? De(PedidoDeTienda pedido, Guid celularId, IReadOnlySet<Guid>? enVenta) =>
        !pedido.EstaActivo || !pedido.CelularesSinApartar.Contains(celularId) ? null
        : pedido.EstadoDePago == EstadosDePago.Informado && enVenta?.Contains(celularId) == true ? EnVenta
        : NoDisponible;
}

/// <summary>Consulta de los iPhones que los pedidos dejaron de apartar, para contar si todavía se pueden recuperar.</summary>
internal static class CelularesLiberados
{
    /// <summary>De los iPhones sin apartar de esos pedidos, los que hoy se venden. Sin ninguno no consulta nada.</summary>
    public static async Task<IReadOnlySet<Guid>> QueSiguenEnVentaAsync(
        IPedidoRepositorio pedidos, IEnumerable<PedidoDeTienda> consultados, CancellationToken ct)
    {
        var ids = consultados.Where(p => p.EstaActivo).SelectMany(p => p.CelularesSinApartar).Distinct().ToList();
        return ids.Count == 0
            ? new HashSet<Guid>()
            : (await pedidos.ObtenerCelularesAsync(ids, ct)).Values.Where(c => c.SeVende).Select(c => c.Celular.Id).ToHashSet();
    }
}

/// <summary>
/// Fila de "Mis compras" (el más nuevo primero). <c>CelularesLiberadosEn</c>, acá y en los demás: cuándo dejaron de estar
/// apartados sus iPhones porque nadie revisó el comprobante (null = están apartados o el pedido ya terminó).
/// </summary>
public sealed record PedidoResumenDto(
    Guid Id,
    string Numero,
    string Estado,
    string Entrega,
    decimal Total,
    int CantidadDeUnidades,
    DateTimeOffset CreadoEn,
    DateTimeOffset VenceEn,
    string FormaDePago,
    string EstadoDePago,
    IReadOnlyList<CelularDePedidoDto> Celulares,
    DateTimeOffset? CelularesLiberadosEn = null)
{
    public static PedidoResumenDto Desde(PedidoDeTienda p, IReadOnlySet<Guid>? enVenta = null) =>
        new(
            p.Id,
            p.Numero,
            p.Estado,
            p.Entrega,
            p.Total,
            p.CantidadDeUnidades,
            p.CreadoEn,
            p.VenceEn,
            p.FormaDePago,
            p.EstadoDePago,
            CelularDePedidoDto.DelPedido(p, enVenta),
            p.EstaActivo ? p.CelularesLiberadosEn : null);
}

/// <summary>Un comprobante del pedido, sin su ruta en el almacén ni quién lo revisó.</summary>
public sealed record ComprobanteDto(
    Guid Id,
    string TipoContenido,
    DateTimeOffset SubidoEn,
    string Estado,
    string? MotivoRechazo,
    DateTimeOffset? RevisadoEn)
{
    public static ComprobanteDto Desde(ComprobanteDePago c) =>
        new(c.Id, c.TipoContenido, c.SubidoEn, c.Estado, c.MotivoRechazo, c.RevisadoEn);
}

/// <summary>El archivo de un comprobante, abierto para leer, y su tipo de contenido.</summary>
public sealed record ArchivoDeComprobante(Stream Contenido, string TipoContenido);

/// <summary>
/// Pedido completo para su dueño: el resumen más dirección, nota, ítems, celulares, fechas, la cancelación y el pago.
/// <c>DatosParaTransferir</c>: solo si el local los tiene cargados y el pedido todavía admite un comprobante.
/// </summary>
public sealed record PedidoDto(
    Guid Id,
    string Numero,
    string Estado,
    string Entrega,
    decimal Total,
    int CantidadDeUnidades,
    DateTimeOffset CreadoEn,
    DateTimeOffset VenceEn,
    string? Direccion,
    string? Nota,
    IReadOnlyList<ItemDePedidoDto> Items,
    DateTimeOffset? PreparadoEn,
    DateTimeOffset? EntregadoEn,
    DateTimeOffset? CanceladoEn,
    string? CanceladoPor,
    string? MotivoCancelacion,
    string FormaDePago,
    string EstadoDePago,
    string? MedioDePago,
    DateTimeOffset? PagadoEn,
    DateTimeOffset? DevueltoEn,
    IReadOnlyList<ComprobanteDto> Comprobantes,
    DatosParaTransferirDto? DatosParaTransferir,
    IReadOnlyList<CelularDePedidoDto> Celulares,
    DateTimeOffset? CelularesLiberadosEn = null)
{
    public static PedidoDto Desde(
        PedidoDeTienda p, DatosParaTransferir? delLocal, DateTimeOffset ahora, IReadOnlySet<Guid>? enVenta = null) =>
        new(
            p.Id,
            p.Numero,
            p.Estado,
            p.Entrega,
            p.Total,
            p.CantidadDeUnidades,
            p.CreadoEn,
            p.VenceEn,
            p.Direccion,
            p.Nota,
            p.Items.Select(ItemDePedidoDto.Desde).ToList(),
            p.PreparadoEn,
            p.EntregadoEn,
            p.CanceladoEn,
            p.CanceladoPor,
            p.MotivoCancelacion,
            p.FormaDePago,
            p.EstadoDePago,
            p.MedioDePago,
            p.PagadoEn,
            p.DevueltoEn,
            p.Comprobantes.Select(ComprobanteDto.Desde).ToList(),
            delLocal is not null && p.AdmiteComprobante(ahora) ? DatosParaTransferirDto.Desde(delLocal) : null,
            CelularDePedidoDto.DelPedido(p, enVenta),
            p.EstaActivo ? p.CelularesLiberadosEn : null);
}

/// <summary>Datos bancarios del local para cobrar por transferencia (todo null si no están cargados).</summary>
public sealed record DatosParaTransferirDto(string? Alias, string? Cbu, string? Titular, string? Banco, string? Cuit)
{
    public static DatosParaTransferirDto Desde(DatosParaTransferir? datos) =>
        new(datos?.Alias, datos?.Cbu, datos?.Titular, datos?.Banco, datos?.Cuit);
}

/// <summary>Formas de pago que se ofrecen al pedir y cuántas horas se guardan los productos de un pedido sin pagar.</summary>
public sealed record OpcionesDePagoDto(bool TransferenciaDisponible, int HorasDeReserva);

/// <summary>Cliente en la fila del panel: nombre y teléfono copiados al pedir.</summary>
public sealed record ClienteDelPedidoResumenDto(string Nombre, string Telefono);

/// <summary>Fila del listado del panel: el resumen más el cliente y el pago.</summary>
public sealed record PedidoPanelResumenDto(
    Guid Id,
    string Numero,
    string Estado,
    string Entrega,
    decimal Total,
    int CantidadDeUnidades,
    DateTimeOffset CreadoEn,
    DateTimeOffset VenceEn,
    ClienteDelPedidoResumenDto Cliente,
    string FormaDePago,
    string EstadoDePago,
    IReadOnlyList<CelularDePedidoDto> Celulares,
    DateTimeOffset? CelularesLiberadosEn = null)
{
    public static PedidoPanelResumenDto Desde(PedidoDeTienda p, IReadOnlySet<Guid>? enVenta = null) =>
        new(
            p.Id,
            p.Numero,
            p.Estado,
            p.Entrega,
            p.Total,
            p.CantidadDeUnidades,
            p.CreadoEn,
            p.VenceEn,
            new ClienteDelPedidoResumenDto(p.NombreCliente, p.TelefonoCliente),
            p.FormaDePago,
            p.EstadoDePago,
            CelularDePedidoDto.DelPedido(p, enVenta),
            p.EstaActivo ? p.CelularesLiberadosEn : null);
}

/// <summary>
/// Cliente en la ficha del panel: la copia del perfil al pedir (nombre, teléfono, localidad, provincia) y el email actual
/// de la cuenta (null si no se encontró).
/// </summary>
public sealed record ClienteDelPedidoDto(
    Guid CuentaClienteId,
    Guid? ClienteId,
    string Nombre,
    string Telefono,
    string? Localidad,
    string? Provincia,
    string? Email);

/// <summary>Ficha del panel: el pedido completo más el cliente y el pago con sus comprobantes.</summary>
public sealed record PedidoPanelDto(
    Guid Id,
    string Numero,
    string Estado,
    string Entrega,
    decimal Total,
    int CantidadDeUnidades,
    DateTimeOffset CreadoEn,
    DateTimeOffset VenceEn,
    string? Direccion,
    string? Nota,
    IReadOnlyList<ItemDePedidoDto> Items,
    DateTimeOffset? PreparadoEn,
    DateTimeOffset? EntregadoEn,
    DateTimeOffset? CanceladoEn,
    string? CanceladoPor,
    string? MotivoCancelacion,
    ClienteDelPedidoDto Cliente,
    string FormaDePago,
    string EstadoDePago,
    string? MedioDePago,
    DateTimeOffset? PagadoEn,
    DateTimeOffset? DevueltoEn,
    IReadOnlyList<ComprobanteDto> Comprobantes,
    IReadOnlyList<CelularDePedidoDto> Celulares,
    DateTimeOffset? CelularesLiberadosEn = null)
{
    public static PedidoPanelDto Desde(PedidoDeTienda p, CuentaCliente? cuenta, IReadOnlySet<Guid>? enVenta = null) =>
        new(
            p.Id,
            p.Numero,
            p.Estado,
            p.Entrega,
            p.Total,
            p.CantidadDeUnidades,
            p.CreadoEn,
            p.VenceEn,
            p.Direccion,
            p.Nota,
            p.Items.Select(ItemDePedidoDto.Desde).ToList(),
            p.PreparadoEn,
            p.EntregadoEn,
            p.CanceladoEn,
            p.CanceladoPor,
            p.MotivoCancelacion,
            new ClienteDelPedidoDto(
                p.CuentaClienteId,
                p.ClienteId,
                p.NombreCliente,
                p.TelefonoCliente,
                p.LocalidadCliente,
                Provincias.Nombre(p.ProvinciaCliente),
                cuenta?.Email is { Length: > 0 } email ? email : null),
            p.FormaDePago,
            p.EstadoDePago,
            p.MedioDePago,
            p.PagadoEn,
            p.DevueltoEn,
            p.Comprobantes.Select(ComprobanteDto.Desde).ToList(),
            CelularDePedidoDto.DelPedido(p, enVenta),
            p.EstaActivo ? p.CelularesLiberadosEn : null);
}
