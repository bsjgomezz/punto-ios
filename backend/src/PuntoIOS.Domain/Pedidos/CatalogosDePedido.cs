namespace PuntoIOS.Domain.Pedidos;

/// <summary>
/// Estados de un pedido de la tienda (S23.10). Nace pendiente (con el stock reservado); el local lo prepara y lo entrega
/// (o lo entrega directo). Entregado y cancelado son finales.
/// </summary>
public static class EstadosDePedido
{
    public const string Pendiente = "pendiente";
    public const string Preparado = "preparado";
    public const string Entregado = "entregado";
    public const string Cancelado = "cancelado";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Pendiente] = "Pendiente",
        [Preparado] = "Preparado",
        [Entregado] = "Entregado",
        [Cancelado] = "Cancelado",
    };

    /// <summary>Activo: todavía reserva stock (pendiente o preparado).</summary>
    public static bool EsActivo(string estado) => estado is Pendiente or Preparado;

    public static string Nombre(string estado) => Catalogo.GetValueOrDefault(estado, estado);
}

/// <summary>
/// Transiciones: pendiente → preparado, entregado (venta directa) o cancelado; preparado → entregado o cancelado.
/// Entregado y cancelado son finales; quedarse en el mismo estado también se rechaza.
/// </summary>
public static class MaquinaDeEstadosDePedido
{
    public static readonly IReadOnlyDictionary<string, string[]> Transiciones = new Dictionary<string, string[]>
    {
        [EstadosDePedido.Pendiente] = [EstadosDePedido.Preparado, EstadosDePedido.Entregado, EstadosDePedido.Cancelado],
        [EstadosDePedido.Preparado] = [EstadosDePedido.Entregado, EstadosDePedido.Cancelado],
        [EstadosDePedido.Entregado] = [],
        [EstadosDePedido.Cancelado] = [],
    };

    public static bool PuedeTransicionar(string desde, string hacia) =>
        Transiciones.TryGetValue(desde, out var permitidos) && permitidos.Contains(hacia);
}

/// <summary>Cómo recibe el cliente el pedido: retiro en el local o envío (con costo a coordinar por WhatsApp).</summary>
public static class TiposDeEntrega
{
    public const string Retiro = "retiro";
    public const string Envio = "envio";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Retiro] = "Retiro en el local",
        [Envio] = "Envío",
    };

    public static string Nombre(string entrega) => Catalogo.GetValueOrDefault(entrega, entrega);
}

/// <summary>Quién canceló el pedido: el cliente (solo pendiente), el local o el vencimiento de la reserva.</summary>
public static class OrigenesDeCancelacion
{
    public const string Cliente = "cliente";
    public const string Local = "local";
    public const string Vencimiento = "vencimiento";

    public static readonly IReadOnlySet<string> Todos =
        new HashSet<string>(StringComparer.Ordinal) { Cliente, Local, Vencimiento };
}
