using PuntoIOS.Application.Features.Portal.Puertos;

namespace PuntoIOS.Api.Portal;

/// <summary>
/// Bitácora del portal público con logs estructurados. Nunca escribe el código de seguimiento: el puerto no lo recibe.
/// De una consulta válida solo queda un prefijo de la huella (para correlacionar), nunca la huella completa.
/// Rechazos como Warning (para detectar a quien prueba códigos) y consultas válidas como Information. Las respuestas al
/// presupuesto registran IP, número de orden y de versión y el resultado (aplicada, repetida o rechazada con motivo).
/// </summary>
public sealed class BitacoraDelPortalConLogger(ILogger<BitacoraDelPortalConLogger> logger) : IBitacoraDelPortal
{
    public void ConsultaRechazada(string ip, MotivoDeRechazo motivo) =>
        logger.LogWarning("Portal: consulta rechazada desde {Ip}. Motivo: {Motivo}.", ip, Texto(motivo));

    public void ConsultaValida(string ip, string prefijoDeHuella) =>
        logger.LogInformation("Portal: consulta válida desde {Ip}. Huella: {PrefijoHuella}…", ip, prefijoDeHuella);

    public void RespuestaAplicada(string ip, string prefijoDeHuella, long numeroOrden, int versionPresupuesto, bool aprobado) =>
        logger.LogInformation(
            "Portal: presupuesto {Respuesta} desde {Ip}. Orden {NumeroOrden}, versión {VersionPresupuesto}. Huella: {PrefijoHuella}…",
            aprobado ? "aprobado" : "rechazado", ip, numeroOrden, versionPresupuesto, prefijoDeHuella);

    public void RespuestaRepetida(string ip, string prefijoDeHuella, long numeroOrden, int versionPresupuesto, bool aprobado) =>
        logger.LogInformation(
            "Portal: respuesta repetida ({Respuesta}) desde {Ip}, sin cambios. Orden {NumeroOrden}, versión {VersionPresupuesto}. Huella: {PrefijoHuella}…",
            aprobado ? "aprobado" : "rechazado", ip, numeroOrden, versionPresupuesto, prefijoDeHuella);

    public void RespuestaRechazada(
        string ip, MotivoDeRechazoDeRespuesta motivo, string? prefijoDeHuella, long? numeroOrden, int? versionPresupuesto) =>
        logger.LogWarning(
            "Portal: respuesta al presupuesto rechazada desde {Ip}. Motivo: {Motivo}. Orden {NumeroOrden}, versión {VersionPresupuesto}. Huella: {PrefijoHuella}",
            ip, Texto(motivo), numeroOrden, versionPresupuesto, prefijoDeHuella is null ? "-" : prefijoDeHuella + "…");

    private static string Texto(MotivoDeRechazoDeRespuesta motivo) =>
        motivo switch
        {
            MotivoDeRechazoDeRespuesta.Bloqueado => "bloqueado",
            MotivoDeRechazoDeRespuesta.Cupo => "cupo",
            MotivoDeRechazoDeRespuesta.SolicitudInvalida => "solicitud_invalida",
            MotivoDeRechazoDeRespuesta.CodigoConFormatoInvalido => "formato",
            MotivoDeRechazoDeRespuesta.CodigoInexistente => "inexistente",
            MotivoDeRechazoDeRespuesta.OrdenInexistente => "orden_inexistente",
            MotivoDeRechazoDeRespuesta.SinPresupuestoVigente => "sin_presupuesto_vigente",
            MotivoDeRechazoDeRespuesta.PresupuestoDesactualizado => "presupuesto_desactualizado",
            MotivoDeRechazoDeRespuesta.PresupuestoYaRespondido => "presupuesto_ya_respondido",
            MotivoDeRechazoDeRespuesta.FueraDeEsperandoAprobacion => "fuera_de_esperando_aprobacion",
            _ => "otro",
        };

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
