using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Portal.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Portal.ConsultarPortal;

/// <summary>
/// Consulta pública con el código de seguimiento. <c>Ip</c>: dirección de quien consulta, tal como la ve el servidor
/// (o "desconocida"); se usa como clave del control de intentos.
/// </summary>
public sealed record ConsultarPortalCommand(string? Codigo, string Ip);

/// <summary>
/// Portal público de seguimiento (SDD §7): con su código, el cliente ve sus equipos y reparaciones, sin cuenta.
/// <para>
/// Orden de los controles: primero el control de intentos de la IP (una IP bloqueada recibe 429 aunque traiga un código
/// válido), después el formato del código, después si existe y por último el cupo del código.
/// </para>
/// <para>
/// Anti-enumeración: formato inválido, código inexistente y código viejo (regenerado) devuelven exactamente el mismo
/// error (<see cref="CodigoInvalido"/>, mismo mensaje y mismo tipo), para que no se pueda distinguir un caso del otro.
/// El motivo real solo queda en la bitácora.
/// </para>
/// <para>
/// Se muestran como máximo <see cref="MaximoReparaciones"/> reparaciones: las más recientes por fecha de ingreso. Dentro
/// de ese tope van primero las activas y después las cerradas, y en cada grupo de la más nueva a la más vieja.
/// </para>
/// </summary>
public sealed class ConsultarPortalHandler(
    IControlDeIntentosDelPortal control,
    IBitacoraDelPortal bitacora,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IOrdenReparacionRepositorio ordenes,
    TimeProvider reloj)
{
    public const int MaximoReparaciones = 200;

    public const string CodigoInvalido = "codigo_invalido";

    public const string DemasiadosIntentos = "demasiados_intentos";

    /// <summary>Clave del control de intentos cuando no se conoce la IP: todas esas consultas comparten cupo y bloqueo.</summary>
    public const string IpDesconocida = "desconocida";

    /// <summary>Caracteres de la huella que se registran en la bitácora de una consulta válida (nunca el código ni la huella completa).</summary>
    public const int CaracteresDeHuellaEnBitacora = 8;

    /// <summary>
    /// Un código formateado mide 34 caracteres (28 más 6 guiones). Con más de esto ni se intenta normalizar: es formato
    /// inválido, y se evita procesar textos enormes.
    /// </summary>
    internal const int LargoMaximoDelTexto = 64;

    /// <summary>
    /// Error uniforme de código inválido. La respuesta al presupuesto (<c>ResponderPresupuestoPortalHandler</c>) usa esta
    /// misma instancia, para que un código inválido se vea idéntico en los dos endpoints.
    /// </summary>
    internal static readonly Error ErrorCodigoInvalido =
        new(TipoError.NoEncontrado, CodigoInvalido, "El código no es válido o ya no está vigente.");

    public async Task<Resultado<PortalDto>> HandleAsync(ConsultarPortalCommand command, CancellationToken ct)
    {
        var ip = string.IsNullOrWhiteSpace(command.Ip) ? IpDesconocida : command.Ip;

        var admision = control.AdmitirConsulta(ip);
        if (!admision.Permitida)
        {
            return Rechazar(ip, admision);
        }

        var normalizado = command.Codigo is { Length: <= LargoMaximoDelTexto } texto ? CodigoSeguimiento.Normalizar(texto) : null;
        if (normalizado is null || !CodigoSeguimiento.EsValido(normalizado))
        {
            return Invalido(ip, MotivoDeRechazo.Formato);
        }

        var huella = CodigoSeguimiento.Huella(normalizado);
        var cliente = await clientes.ObtenerPorHuellaDeCodigoAsync(huella, ct);
        if (cliente is null)
        {
            return Invalido(ip, MotivoDeRechazo.Inexistente);
        }

        var cupoDelCodigo = control.AdmitirConsultaDeCodigo(huella);
        if (!cupoDelCodigo.Permitida)
        {
            return Rechazar(ip, cupoDelCodigo);
        }

        bitacora.ConsultaValida(ip, huella[..CaracteresDeHuellaEnBitacora]);
        return Resultado<PortalDto>.Ok(await new ArmadorDelPortal(dispositivos, ordenes, reloj).ArmarAsync(cliente, ct));
    }

    /// <summary>Activa = todavía no se entregó ni se canceló (los dos estados terminales).</summary>
    public static bool EstaActiva(string estado) =>
        estado is not (EstadosDeReparacion.Entregado or EstadosDeReparacion.Cancelado);

    private Resultado<PortalDto> Invalido(string ip, MotivoDeRechazo motivo)
    {
        control.RegistrarCodigoInvalido(ip);
        bitacora.ConsultaRechazada(ip, motivo);
        return Resultado<PortalDto>.Falla(ErrorCodigoInvalido);
    }

    private Resultado<PortalDto> Rechazar(string ip, DecisionDelControl decision)
    {
        bitacora.ConsultaRechazada(ip, decision.Motivo ?? MotivoDeRechazo.Cupo);
        return Resultado<PortalDto>.Falla(ErrorDemasiadosIntentos(decision));
    }

    /// <summary>429 con los segundos a esperar (que la API copia a Retry-After). Lo comparten consulta y respuesta.</summary>
    internal static Error ErrorDemasiadosIntentos(DecisionDelControl decision) =>
        new(
            TipoError.DemasiadasSolicitudes,
            DemasiadosIntentos,
            "Hiciste demasiadas consultas. Esperá un momento y volvé a intentar.",
            new Dictionary<string, object?> { [Error.ClaveReintentarEnSegundos] = decision.ReintentarEnSegundos });
}
