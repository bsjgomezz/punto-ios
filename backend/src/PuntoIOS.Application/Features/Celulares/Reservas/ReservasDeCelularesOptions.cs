namespace PuntoIOS.Application.Features.Celulares.Reservas;

/// <summary>
/// Configuración del vigilante de reservas de celulares vencidas (sección <c>ReservasDeCelulares</c>, Fase 9). El
/// porcentaje de seña y las horas por defecto NO van acá: son ajustes del local que el personal cambia desde el panel.
/// </summary>
public sealed class ReservasDeCelularesOptions
{
    public const string Seccion = "ReservasDeCelulares";

    /// <summary>Registra el vigilante de reservas vencidas. Las pruebas de integración lo desactivan.</summary>
    public bool VigilanteHabilitado { get; set; } = true;

    /// <summary>Cada cuántos minutos el vigilante vence las reservas activas con el vencimiento pasado (por defecto, 5).</summary>
    public int IntervaloMinutos { get; set; } = 5;
}
