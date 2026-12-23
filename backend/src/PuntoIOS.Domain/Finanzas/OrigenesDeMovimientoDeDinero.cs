namespace PuntoIOS.Domain.Finanzas;

/// <summary>
/// Códigos de origen de un movimiento de dinero. Identifican de qué operación viene.
/// Junto con <see cref="MovimientoDeDinero.OrigenId"/> y el tipo forman la clave de idempotencia.
/// </summary>
public static class OrigenesDeMovimientoDeDinero
{
    public const string Reparacion = "reparacion";
    public const string Sena = "sena";
    public const string VentaCelular = "venta_celular";
    public const string Mostrador = "mostrador";
    public const string PedidoWeb = "pedido_web";
    public const string Compra = "compra";
    public const string Gasto = "gasto";
    public const string Retiro = "retiro";
    public const string Transferencia = "transferencia";
    public const string Cierre = "cierre";

    /// <summary>El ajuste del primer conteo de efectivo: el punto de partida, no algo que sobró o faltó.</summary>
    public const string EfectivoInicial = "efectivo_inicial";

    /// <summary>
    /// Lo que se pagó por un celular en venta. No es un gasto: la ganancia ya lo descuenta como costo al venderlo. El id del
    /// origen es el del pago (uno nuevo cada vez que cambia), no el del celular.
    /// </summary>
    public const string CompraCelular = "compra_celular";

    /// <summary>Lo que se pagó por un arreglo de un celular en venta. Igual que <see cref="CompraCelular"/>.</summary>
    public const string ArregloCelular = "arreglo_celular";

    public static readonly IReadOnlyCollection<string> Todos =
    [
        Reparacion, Sena, VentaCelular, Mostrador, PedidoWeb, Compra, Gasto, Retiro, Transferencia, Cierre, EfectivoInicial,
        CompraCelular, ArregloCelular,
    ];

    public static bool EsValido(string? origen) => origen is not null && Todos.Contains(origen);
}
