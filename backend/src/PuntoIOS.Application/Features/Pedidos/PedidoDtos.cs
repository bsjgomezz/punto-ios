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
/// se pide por el pedido, así se ve aunque el equipo ya no esté en la tienda. Nunca lleva IMEI, costo, gastos ni ganancia.
/// </summary>
public sealed record CelularDePedidoDto(
    Guid CelularId,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    bool TieneFoto,
    decimal Precio)
{
    public static CelularDePedidoDto Desde(CelularDePedido c) =>
        new(c.CelularId, c.Marca, c.Modelo, c.Almacenamiento, c.Color, c.FotoId is not null, c.Precio);
}

/// <summary>Fila de "Mis compras" (el más nuevo primero).</summary>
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
    IReadOnlyList<CelularDePedidoDto> Celulares)
{
    public static PedidoResumenDto Desde(PedidoDeTienda p) =>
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
            p.Celulares.Select(CelularDePedidoDto.Desde).ToList());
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
    IReadOnlyList<CelularDePedidoDto> Celulares)
{
    public static PedidoDto Desde(PedidoDeTienda p, DatosParaTransferir? delLocal, DateTimeOffset ahora) =>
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
            p.Celulares.Select(CelularDePedidoDto.Desde).ToList());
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
    IReadOnlyList<CelularDePedidoDto> Celulares)
{
    public static PedidoPanelResumenDto Desde(PedidoDeTienda p) =>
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
            p.Celulares.Select(CelularDePedidoDto.Desde).ToList());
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
    IReadOnlyList<CelularDePedidoDto> Celulares)
{
    public static PedidoPanelDto Desde(PedidoDeTienda p, CuentaCliente? cuenta) =>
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
            p.Celulares.Select(CelularDePedidoDto.Desde).ToList());
}
