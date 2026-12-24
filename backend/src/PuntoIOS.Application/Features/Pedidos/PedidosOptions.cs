using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>
/// Configuración de los pedidos de la tienda (sección <c>Pedidos</c>, S23.10). La API la enlaza y la registra para los
/// casos de uso; el vigilante y el límite por IP leen el resto.
/// </summary>
public sealed class PedidosOptions
{
    public const string Seccion = "Pedidos";

    /// <summary>Cuántas horas dura la reserva de un pedido pendiente (por defecto, 12). Un valor menor a 1 se trata como 1.</summary>
    public int HorasDeReserva { get; set; } = PedidoDeTienda.HorasDeReservaPorDefecto;

    /// <summary>Horas sin revisar un comprobante hasta recordárselo al local (por defecto, 24). Un valor menor a 1 se trata como 1.</summary>
    public int HorasParaRecordarComprobante { get; set; } = PedidoDeTienda.HorasParaRecordarComprobantePorDefecto;

    /// <summary>
    /// Horas desde ese recordatorio hasta volver a vender los iPhones de un pedido pendiente (por defecto, 48). Un valor menor a 1
    /// se trata como 1: nunca se liberan sin haber avisado antes.
    /// </summary>
    public int HorasParaLiberarCelulares { get; set; } = PedidoDeTienda.HorasParaLiberarCelularesPorDefecto;

    /// <summary>Registra el vigilante de pedidos vencidos. Las pruebas de integración lo desactivan.</summary>
    public bool VigilanteHabilitado { get; set; } = true;

    /// <summary>Cada cuántos minutos el vigilante cancela los pedidos pendientes vencidos (por defecto, 5).</summary>
    public int IntervaloMinutos { get; set; } = 5;

    /// <summary>Pedidos que se pueden crear por IP en cada minuto (por defecto, 10).</summary>
    public int PedidosPorMinutoPorIp { get; set; } = 10;

    /// <summary>
    /// Pedidos con algún celular que se pueden hacer desde una misma conexión en 24 horas, además del tope por cuenta. Es alto
    /// a propósito: detrás de una misma conexión puede haber una familia, un comercio o muchos teléfonos con datos móviles.
    /// </summary>
    public int PedidosConCelularPorDiaPorIp { get; set; } = 15;

    /// <summary>Lo mismo con un mismo teléfono de contacto, aunque sea desde cuentas distintas. También cuentan los cancelados.</summary>
    public int PedidosConCelularPorDiaPorTelefono { get; set; } = 5;
}
