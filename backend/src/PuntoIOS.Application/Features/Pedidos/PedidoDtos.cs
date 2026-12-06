using PuntoIOS.Domain.Cuentas;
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
/// Carrito con precios y problemas actuales. <c>Total</c>: solo los ítems sin problema o con la cantidad reducida (ya
/// ajustada).
/// </summary>
public sealed record CarritoDto(IReadOnlyList<ItemDeCarritoDto> Items, decimal Total, bool HayProblemas);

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

/// <summary>Fila de "Mis compras" (el más nuevo primero).</summary>
public sealed record PedidoResumenDto(
    Guid Id,
    string Numero,
    string Estado,
    string Entrega,
    decimal Total,
    int CantidadDeUnidades,
    DateTimeOffset CreadoEn,
    DateTimeOffset VenceEn)
{
    public static PedidoResumenDto Desde(PedidoDeTienda p) =>
        new(p.Id, p.Numero, p.Estado, p.Entrega, p.Total, p.CantidadDeUnidades, p.CreadoEn, p.VenceEn);
}

/// <summary>Pedido completo para su dueño: el resumen más dirección, nota, ítems, fechas y la cancelación.</summary>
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
    string? MotivoCancelacion)
{
    public static PedidoDto Desde(PedidoDeTienda p) =>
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
            p.MotivoCancelacion);
}

/// <summary>Cliente en la fila del panel: nombre y teléfono copiados al pedir.</summary>
public sealed record ClienteDelPedidoResumenDto(string Nombre, string Telefono);

/// <summary>Fila del listado del panel: el resumen más el cliente.</summary>
public sealed record PedidoPanelResumenDto(
    Guid Id,
    string Numero,
    string Estado,
    string Entrega,
    decimal Total,
    int CantidadDeUnidades,
    DateTimeOffset CreadoEn,
    DateTimeOffset VenceEn,
    ClienteDelPedidoResumenDto Cliente)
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
            new ClienteDelPedidoResumenDto(p.NombreCliente, p.TelefonoCliente));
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

/// <summary>Ficha del panel: el pedido completo más el cliente.</summary>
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
    ClienteDelPedidoDto Cliente)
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
                p.ProvinciaCliente,
                cuenta?.Email is { Length: > 0 } email ? email : null));
}
