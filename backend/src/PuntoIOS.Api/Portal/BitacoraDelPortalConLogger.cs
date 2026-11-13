using PuntoIOS.Application.Features.Portal.Puertos;

namespace PuntoIOS.Api.Portal;

/// <summary>
/// Bitácora del portal público con logs estructurados. Nunca escribe el código de seguimiento: el puerto no lo recibe.
/// De una consulta válida solo queda un prefijo de la huella (para correlacionar), nunca la huella completa.
/// Rechazos como Warning (para detectar a quien prueba códigos) y consultas válidas como Information.
/// </summary>
public sealed class BitacoraDelPortalConLogger(ILogger<BitacoraDelPortalConLogger> logger) : IBitacoraDelPortal
{
    public void ConsultaRechazada(string ip, MotivoDeRechazo motivo) =>
        logger.LogWarning("Portal: consulta rechazada desde {Ip}. Motivo: {Motivo}.", ip, Texto(motivo));

    public void ConsultaValida(string ip, string prefijoDeHuella) =>
        logger.LogInformation("Portal: consulta válida desde {Ip}. Huella: {PrefijoHuella}…", ip, prefijoDeHuella);

    private static string Texto(MotivoDeRechazo motivo) =>
        motivo switch
        {
            MotivoDeRechazo.Formato => "formato",
            MotivoDeRechazo.Inexistente => "inexistente",
            MotivoDeRechazo.Bloqueado => "bloqueado",
            MotivoDeRechazo.Cupo => "cupo",
            _ => "otro",
        };
}
