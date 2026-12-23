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

    public static readonly IReadOnlyCollection<string> Todos =
        [Reparacion, Sena, VentaCelular, Mostrador, PedidoWeb, Compra, Gasto, Retiro, Transferencia, Cierre, EfectivoInicial];

    public static bool EsValido(string? origen) => origen is not null && Todos.Contains(origen);
}
