using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>Una variante del carrito que no alcanza: lo que queda disponible (0 si ya no se vende).</summary>
public sealed record ItemSinStockDto(Guid VarianteId, int Disponible);

/// <summary>Errores del carrito y de los pedidos de la tienda (S23.10). El código viaja en <c>codigo</c> del ProblemDetails.</summary>
public static class PedidosErrores
{
    public const string PedidoInexistente = "pedido_inexistente";
    public const string PerfilIncompleto = "perfil_incompleto";
    public const string CarritoVacio = "carrito_vacio";
    public const string DemasiadosPedidos = "demasiados_pedidos";
    public const string SinStockSuficiente = "sin_stock_suficiente";
    public const string PreciosCambiaron = "precios_cambiaron";
    public const string TransicionInvalida = "transicion_invalida";
    public const string MotivoRequerido = "motivo_requerido";
    public const string MotivoInvalido = "motivo_invalido";
    public const string StockInsuficiente = "stock_insuficiente";
    public const string EntregaInvalida = "entrega_invalida";
    public const string DireccionInvalida = "direccion_invalida";
    public const string NotaInvalida = "nota_invalida";
    public const string TotalInvalido = "total_invalido";
    public const string EstadoInvalido = "estado_invalido";

    /// <summary>409 al entregar sin monto cobrado o sin método de pago (S31: entregar = cobrar).</summary>
    public const string CobroRequerido = "cobro_requerido";

    internal static Error Inexistente() =>
        new(TipoError.NoEncontrado, PedidoInexistente, "El pedido no existe.");

    /// <summary><c>campos</c>: los que faltan en el perfil (<c>nombre</c>, <c>telefono</c>).</summary>
    internal static Error Perfil(IReadOnlyList<string> campos) =>
        new(
            TipoError.Conflicto,
            PerfilIncompleto,
            "Para hacer el pedido completá tu nombre y tu teléfono en \"Mis datos\".",
            new Dictionary<string, object?> { ["campos"] = campos });

    internal static Error Vacio() =>
        new(TipoError.Conflicto, CarritoVacio, "Tu carrito está vacío.");

    internal static Error Demasiados() =>
        new(
            TipoError.Conflicto,
            DemasiadosPedidos,
            $"Ya tenés {PedidoDeTienda.MaximoActivosPorCuenta} pedidos en curso. Esperá a retirarlos o cancelá alguno.");

    /// <summary><c>items</c>: cada variante que no alcanza con lo que queda disponible.</summary>
    internal static Error SinStock(IReadOnlyList<ItemSinStockDto> items) =>
        new(
            TipoError.Conflicto,
            SinStockSuficiente,
            "Algunos accesorios ya no tienen stock suficiente. Revisá tu carrito.",
            new Dictionary<string, object?> { ["items"] = items });

    /// <summary><c>total</c>: el total actual del carrito.</summary>
    internal static Error Precios(decimal total) =>
        new(
            TipoError.Conflicto,
            PreciosCambiaron,
            "Cambiaron los precios de tu carrito. Revisalo y confirmá de nuevo.",
            new Dictionary<string, object?> { ["total"] = total });

    internal static Error Transicion(string estado, string hacia) =>
        new(
            TipoError.Conflicto,
            TransicionInvalida,
            $"Un pedido {EstadosDePedido.Nombre(estado).ToLowerInvariant()} no se puede pasar a {EstadosDePedido.Nombre(hacia).ToLowerInvariant()}.");

    internal static Error FaltaMotivo() =>
        new(TipoError.Validacion, MotivoRequerido, "Escribí el motivo de la cancelación.");

    internal static Error Motivo() =>
        new(
            TipoError.Validacion,
            MotivoInvalido,
            $"El motivo tiene que tener entre {PedidoDeTienda.LargoMinimoMotivo} y {PedidoDeTienda.LargoMaximoMotivo} caracteres.");

    internal static Error StockReal(string variante, int stockActual) =>
        new(
            TipoError.Conflicto,
            StockInsuficiente,
            $"No hay stock suficiente de {variante}: quedan {stockActual}.",
            new Dictionary<string, object?> { ["stockActual"] = stockActual });
}
