namespace PuntoIOS.Application.Features.Portal;

/// <summary>
/// Límites del portal público de seguimiento (sección <c>Portal</c> de la configuración). Son estrictos a propósito:
/// el portal no pide cuenta, así que la única barrera contra quien prueba códigos al azar es limitar cuántas consultas
/// se aceptan y bloquear a quien se equivoca seguido. Un valor menor a 1 se trata como 1.
/// </summary>
public sealed class PortalOptions
{
    public const string Seccion = "Portal";

    /// <summary>Consultas aceptadas por IP en cada ventana de 60 segundos, válidas o no.</summary>
    public int ConsultasPorMinutoPorIp { get; set; } = 5;

    /// <summary>
    /// Consultas aceptadas por código (por su huella) en cada ventana de 60 segundos, sin importar desde qué IP llegan.
    /// Protege un código válido contra el abuso distribuido (muchas IPs consultando el mismo código).
    /// </summary>
    public int ConsultasPorMinutoPorCodigo { get; set; } = 20;

    /// <summary>
    /// Códigos inválidos desde una misma IP a partir de los cuales la IP queda bloqueada. El bloqueo es progresivo:
    /// al llegar a este número, 1 minuto; uno más, 5 minutos; otro más, 15 minutos; desde ahí, 60 minutos cada vez.
    /// </summary>
    public int IntentosInvalidosParaBloquear { get; set; } = 3;
}
