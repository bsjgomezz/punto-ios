using PuntoIOS.Domain.Reparaciones;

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
/// Entregado y cancelado son finales; quedarse en el mismo estado también se rechaza. Deshacer una entrega (entregado →
/// preparado) no es una transición de esta tabla: tiene su caso de uso y su permiso.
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

/// <summary>Cómo eligió pagar el cliente: coordinando por WhatsApp o por transferencia (sube el comprobante).</summary>
public static class FormasDePago
{
    public const string Whatsapp = "whatsapp";
    public const string Transferencia = "transferencia";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Whatsapp] = "Coordinar por WhatsApp",
        [Transferencia] = "Transferencia",
    };
}

/// <summary>
/// Estado del pago de un pedido, separado del estado del pedido: sin pagar → informado (subió el comprobante) → pagado o
/// rechazado (puede subir otro). Cancelar un pagado lo deja a devolver, y después devuelto.
/// </summary>
public static class EstadosDePago
{
    public const string SinPagar = "sin_pagar";
    public const string Informado = "informado";
    public const string Pagado = "pagado";
    public const string Rechazado = "rechazado";
    public const string ADevolver = "a_devolver";
    public const string Devuelto = "devuelto";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [SinPagar] = "Sin pagar",
        [Informado] = "Pago informado",
        [Pagado] = "Pagado",
        [Rechazado] = "Comprobante rechazado",
        [ADevolver] = "A devolver",
        [Devuelto] = "Devuelto",
    };

    /// <summary>La reserva de un pedido pendiente vence solo si está sin pagar o con el comprobante rechazado.</summary>
    public static bool PuedeVencer(string estado) => estado is SinPagar or Rechazado;

    public static string Nombre(string estado) => Catalogo.GetValueOrDefault(estado, estado);
}

/// <summary>Con qué se pagó el pedido.</summary>
public static class MediosDePago
{
    public const string Transferencia = "transferencia";
    public const string Efectivo = "efectivo";
    public const string Otro = "otro";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Transferencia] = "Transferencia",
        [Efectivo] = "Efectivo",
        [Otro] = "Otro",
    };

    /// <summary>El medio que corresponde al método del cobro al entregar (<see cref="MetodosDePago"/>).</summary>
    public static string DesdeMetodoDeCobro(string metodoPago) => metodoPago switch
    {
        MetodosDePago.TransferenciaBancaria => Transferencia,
        MetodosDePago.Efectivo => Efectivo,
        _ => Otro,
    };
}

/// <summary>Revisión de un comprobante de transferencia por parte del local.</summary>
public static class EstadosDeComprobante
{
    public const string Pendiente = "pendiente";
    public const string Aceptado = "aceptado";
    public const string Rechazado = "rechazado";
}
