using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>
/// Configuración de los pedidos de la tienda (sección <c>Pedidos</c>, S23.10). La API la enlaza y la registra para los
/// casos de uso; el vigilante y el límite por IP leen el resto.
/// </summary>
public sealed class PedidosOptions
{
    public const string Seccion = "Pedidos";

    /// <summary>Cuántas horas dura la reserva de un pedido pendiente (por defecto, 48). Un valor menor a 1 se trata como 1.</summary>
    public int HorasDeReserva { get; set; } = PedidoDeTienda.HorasDeReservaPorDefecto;

    /// <summary>Registra el vigilante de pedidos vencidos. Las pruebas de integración lo desactivan.</summary>
    public bool VigilanteHabilitado { get; set; } = true;

    /// <summary>Cada cuántos minutos el vigilante cancela los pedidos pendientes vencidos (por defecto, 5).</summary>
    public int IntervaloMinutos { get; set; } = 5;

    /// <summary>Pedidos que se pueden crear por IP en cada minuto (por defecto, 10).</summary>
    public int PedidosPorMinutoPorIp { get; set; } = 10;
}
