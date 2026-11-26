namespace PuntoIOS.Application.Features.Portal.Puertos;

/// <summary>
/// Registro (logs) de las consultas al portal público. Por diseño ningún método recibe el código ni nada derivado del
/// texto que mandó el cliente: así es imposible que un código termine escrito en los logs. De una consulta válida solo
/// llega un prefijo corto de la huella, que alcanza para correlacionar consultas pero no para reconstruir el código.
/// </summary>
public interface IBitacoraDelPortal
{
    void ConsultaRechazada(string ip, MotivoDeRechazo motivo);

    void ConsultaValida(string ip, string prefijoDeHuella);

    /// <summary>
    /// Se registró la respuesta del cliente al presupuesto desde el portal (primera vez: hubo escritura).
    /// Número de orden y de versión no son secretos: sin el código no sirven para nada.
    /// </summary>
    void RespuestaAplicada(string ip, string prefijoDeHuella, long numeroOrden, int versionPresupuesto, bool aprobado);

    /// <summary>La misma respuesta ya estaba registrada (doble clic, reintento): se devolvió OK sin escribir nada.</summary>
    void RespuestaRepetida(string ip, string prefijoDeHuella, long numeroOrden, int versionPresupuesto, bool aprobado);

    /// <summary>
    /// Respuesta rechazada. <paramref name="prefijoDeHuella"/> solo viene si el código ya se había validado; número de
    /// orden y versión, tal como llegaron (null si faltaban).
    /// </summary>
    void RespuestaRechazada(
        string ip, MotivoDeRechazoDeRespuesta motivo, string? prefijoDeHuella, long? numeroOrden, int? versionPresupuesto);
}

/// <summary>Por qué se rechazó una respuesta al presupuesto desde el portal. Solo para la bitácora.</summary>
public enum MotivoDeRechazoDeRespuesta
{
    /// <summary>IP bloqueada por acumular códigos inválidos.</summary>
    Bloqueado,

    /// <summary>Se superó el cupo de solicitudes por minuto de la IP o del código.</summary>
    Cupo,

    /// <summary>Faltan datos o no son válidos (número de orden o versión menores a 1, sin respuesta, sin cuerpo).</summary>
    SolicitudInvalida,

    /// <summary>El texto no tiene el formato de un código.</summary>
    CodigoConFormatoInvalido,

    /// <summary>Formato correcto, pero ningún cliente tiene ese código vigente.</summary>
    CodigoInexistente,

    /// <summary>El cliente no tiene una orden con ese número (no existe o es de otro cliente: no se distingue).</summary>
    OrdenInexistente,

    /// <summary>La orden no tiene ningún presupuesto.</summary>
    SinPresupuestoVigente,

    /// <summary>La versión respondida no es la vigente: el taller creó una nueva.</summary>
    PresupuestoDesactualizado,

    /// <summary>La versión vigente ya tenía la respuesta contraria.</summary>
    PresupuestoYaRespondido,

    /// <summary>Sin respuesta previa, pero la orden no está esperando aprobación.</summary>
    FueraDeEsperandoAprobacion,
}
