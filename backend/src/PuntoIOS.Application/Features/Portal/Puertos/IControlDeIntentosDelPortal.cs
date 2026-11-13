namespace PuntoIOS.Application.Features.Portal.Puertos;

/// <summary>Por qué se rechazó una consulta al portal. Solo se usa para registrarlo; el cliente no ve la diferencia.</summary>
public enum MotivoDeRechazo
{
    /// <summary>El texto no tiene el formato de un código (largo, caracteres o dígitos de control).</summary>
    Formato,

    /// <summary>Formato correcto, pero ningún cliente tiene ese código vigente (no existe o fue regenerado).</summary>
    Inexistente,

    /// <summary>La IP está bloqueada por acumular códigos inválidos.</summary>
    Bloqueado,

    /// <summary>Se superó el cupo de consultas por minuto de la IP o del código.</summary>
    Cupo,
}

/// <summary>
/// Resultado de un control: si se permite seguir y, si no, el motivo y cuántos segundos esperar (siempre 1 o más).
/// </summary>
public sealed record DecisionDelControl(bool Permitida, MotivoDeRechazo? Motivo, int ReintentarEnSegundos)
{
    public static DecisionDelControl Permitir { get; } = new(true, null, 0);

    /// <summary>Rechazo con la espera redondeada hacia arriba a segundos enteros (mínimo 1, para que Retry-After sea útil).</summary>
    public static DecisionDelControl Rechazar(MotivoDeRechazo motivo, TimeSpan espera) =>
        new(false, motivo, Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds)));
}

/// <summary>
/// Limita las consultas al portal público (cupo por IP y por código) y bloquea de forma progresiva a la IP que
/// acumula códigos inválidos (ver <see cref="PortalOptions"/>). Es un servicio de larga vida (singleton): guarda el
/// estado entre solicitudes.
/// </summary>
public interface IControlDeIntentosDelPortal
{
    /// <summary>
    /// Se llama antes de mirar el código. Rechaza si la IP está bloqueada o agotó su cupo del minuto; si la admite,
    /// la consulta cuenta para el cupo de la IP.
    /// </summary>
    DecisionDelControl AdmitirConsulta(string ip);

    /// <summary>
    /// Se llama solo con códigos válidos y existentes (por su huella). Rechaza si el código agotó su cupo del minuto;
    /// si lo admite, la consulta cuenta para ese cupo.
    /// </summary>
    DecisionDelControl AdmitirConsultaDeCodigo(string huella);

    /// <summary>
    /// Suma un código inválido a la IP y, al llegar al umbral, la bloquea. No suma nada mientras la IP ya está bloqueada.
    /// </summary>
    void RegistrarCodigoInvalido(string ip);
}
