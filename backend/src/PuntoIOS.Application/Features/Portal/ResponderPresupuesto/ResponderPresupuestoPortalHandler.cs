using System.Globalization;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Portal.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Portal.ResponderPresupuesto;

/// <summary>
/// Respuesta del cliente al presupuesto desde el portal público. Los números vienen nullable a propósito: si falta alguno
/// se responde 400 desde el caso de uso, DESPUÉS del control de intentos de la IP (y no antes, en la validación automática).
/// <c>Ip</c>: como en <see cref="ConsultarPortalCommand"/>.
/// </summary>
public sealed record ResponderPresupuestoPortalCommand(
    string? Codigo, long? NumeroOrden, int? VersionPresupuesto, bool? Aprobado, string Ip);

/// <summary>
/// El cliente aprueba o rechaza, con su código, la versión vigente del presupuesto de una de sus órdenes (SDD §7).
/// <para>
/// Orden de los controles (el mismo de <see cref="ConsultarPortalHandler"/> más los propios): control de intentos de la
/// IP (429) → datos de la solicitud (400) → formato y existencia del código (404 uniforme, suma al bloqueo de la IP) →
/// cupo del código (429) → la orden, solo entre las del dueño del código (404 <c>orden_inexistente</c>, idéntico exista o
/// no el número en otro cliente; no suma al bloqueo) → con la orden bloqueada: versión vigente (409), respuesta previa
/// (idempotencia o 409), estado de la orden (409) y por último la escritura.
/// </para>
/// <para>
/// Idempotente: si la versión vigente ya tiene la MISMA respuesta (doble clic, reintento del navegador, otra pestaña, o
/// la cargó el personal) se devuelve 200 con el portal actual sin escribir nada (ni auditoría ni hora nueva), aunque la
/// orden ya haya avanzado de estado. Si tiene la contraria: 409 <c>presupuesto_ya_respondido</c>.
/// </para>
/// <para>
/// Concurrencia: la lectura, las validaciones y la escritura corren con la orden bloqueada
/// (<see cref="IOrdenReparacionRepositorio.EjecutarConOrdenBloqueadaAsync{T}"/>). Dos solicitudes simultáneas sobre la
/// misma orden se atienden de a una: la segunda ve la respuesta de la primera y cae en la regla de idempotencia (misma
/// respuesta → 200 sin escribir; contraria → 409). Nunca hay dos escrituras ni auditoría duplicada.
/// </para>
/// <para>
/// La hora de la respuesta es la del servidor (<see cref="TimeProvider"/>); el cliente no manda ninguna. La respuesta
/// queda sin usuario (<c>RespondidoPorUsuarioId</c> null: la dio el cliente, no alguien del personal) y la auditoría,
/// también sin usuario, lleva el cambio extra <c>canal = portal</c>.
/// </para>
/// </summary>
public sealed class ResponderPresupuestoPortalHandler(
    IControlDeIntentosDelPortal control,
    IBitacoraDelPortal bitacora,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IOrdenReparacionRepositorio ordenes,
    IAuditoriaRepositorio auditoria,
    TimeProvider reloj,
    NotificadorDeReparaciones notificador)
{
    public const string SolicitudInvalida = "solicitud_invalida";
    public const string OrdenInexistente = "orden_inexistente";
    public const string SinPresupuestoVigente = "sin_presupuesto_vigente";
    public const string PresupuestoDesactualizado = "presupuesto_desactualizado";
    public const string PresupuestoYaRespondido = "presupuesto_ya_respondido";
    public const string FueraDeEsperandoAprobacion = "fuera_de_esperando_aprobacion";

    /// <summary>Campo extra de la auditoría que distingue una respuesta del portal de una cargada por el personal.</summary>
    public const string CampoCanal = "canal";

    public const string CanalPortal = "portal";

    private const long TicksPorMicrosegundo = TimeSpan.TicksPerMillisecond / 1000;

    private static readonly Error ErrorSolicitudInvalida =
        new(TipoError.Validacion, SolicitudInvalida, "Faltan datos de la respuesta o no son válidos.");

    /// <summary>Mismo error (misma instancia) exista o no el número en otro cliente: no se puede distinguir un caso del otro.</summary>
    private static readonly Error ErrorOrdenInexistente =
        new(TipoError.NoEncontrado, OrdenInexistente, "No encontramos esa reparación.");

    private static readonly Error ErrorSinPresupuestoVigente =
        new(TipoError.Conflicto, SinPresupuestoVigente, "Esta reparación todavía no tiene un presupuesto para responder.");

    private static readonly Error ErrorPresupuestoDesactualizado =
        new(
            TipoError.Conflicto,
            PresupuestoDesactualizado,
            "El presupuesto cambió. Actualizá la página para ver el nuevo antes de responder.");

    private static readonly Error ErrorPresupuestoYaRespondido =
        new(TipoError.Conflicto, PresupuestoYaRespondido, "Este presupuesto ya tiene otra respuesta registrada.");

    private static readonly Error ErrorFueraDeEsperandoAprobacion =
        new(TipoError.Conflicto, FueraDeEsperandoAprobacion, "Este presupuesto no está esperando una respuesta.");

    /// <summary>Cómo terminó la parte que corre con la orden bloqueada.</summary>
    private enum Desenlace
    {
        Aplicada,
        Repetida,
        OrdenInexistente,
        SinPresupuestoVigente,
        PresupuestoDesactualizado,
        PresupuestoYaRespondido,
        FueraDeEsperandoAprobacion,
    }

    public async Task<Resultado<PortalDto>> HandleAsync(ResponderPresupuestoPortalCommand command, CancellationToken ct)
    {
        var ip = string.IsNullOrWhiteSpace(command.Ip) ? ConsultarPortalHandler.IpDesconocida : command.Ip;

        // 1. Control de la IP, antes que nada: una IP bloqueada recibe 429 aunque la solicitud sea perfecta.
        var admision = control.AdmitirConsulta(ip);
        if (!admision.Permitida)
        {
            return Rechazar(ip, admision, null, command.NumeroOrden, command.VersionPresupuesto);
        }

        // 2. Datos de la solicitud. No cuenta como código inválido: no se miró el código.
        if (command.NumeroOrden is not { } numeroOrden || numeroOrden < 1
            || command.VersionPresupuesto is not { } numeroVersion || numeroVersion < 1
            || command.Aprobado is not { } aprobado)
        {
            bitacora.RespuestaRechazada(
                ip, MotivoDeRechazoDeRespuesta.SolicitudInvalida, null, command.NumeroOrden, command.VersionPresupuesto);
            return Resultado<PortalDto>.Falla(ErrorSolicitudInvalida);
        }

        // 3. Código: mismas reglas y mismo error uniforme que la consulta.
        var normalizado = command.Codigo is { Length: <= ConsultarPortalHandler.LargoMaximoDelTexto } texto
            ? CodigoSeguimiento.Normalizar(texto)
            : null;
        if (normalizado is null || !CodigoSeguimiento.EsValido(normalizado))
        {
            return Invalido(ip, MotivoDeRechazoDeRespuesta.CodigoConFormatoInvalido, numeroOrden, numeroVersion);
        }

        var huella = CodigoSeguimiento.Huella(normalizado);
        var cliente = await clientes.ObtenerPorHuellaDeCodigoAsync(huella, ct);
        if (cliente is null)
        {
            return Invalido(ip, MotivoDeRechazoDeRespuesta.CodigoInexistente, numeroOrden, numeroVersion);
        }

        var prefijo = huella[..ConsultarPortalHandler.CaracteresDeHuellaEnBitacora];
        var cupoDelCodigo = control.AdmitirConsultaDeCodigo(huella);
        if (!cupoDelCodigo.Permitida)
        {
            return Rechazar(ip, cupoDelCodigo, prefijo, numeroOrden, numeroVersion);
        }

        // 4. La orden, solo entre las del dueño del código. No suma al bloqueo: el código es válido.
        if (await ordenes.ObtenerIdPorNumeroDeClienteAsync(cliente.Id, numeroOrden, ct) is not { } ordenId)
        {
            return Fallo(ip, MotivoDeRechazoDeRespuesta.OrdenInexistente, ErrorOrdenInexistente, prefijo, numeroOrden, numeroVersion);
        }

        // 5 a 8. Con la orden bloqueada: validar contra lo que hay en la base en este momento y escribir (o no).
        var clienteId = cliente.Id;
        var desenlace = await ordenes.EjecutarConOrdenBloqueadaAsync(
            ordenId, token => ResponderConOrdenBloqueadaAsync(ordenId, clienteId, numeroVersion, aprobado, token), ct);

        switch (desenlace)
        {
            case Desenlace.Aplicada:
                bitacora.RespuestaAplicada(ip, prefijo, numeroOrden, numeroVersion, aprobado);
                break;
            case Desenlace.Repetida:
                bitacora.RespuestaRepetida(ip, prefijo, numeroOrden, numeroVersion, aprobado);
                break;
            default:
                var (motivo, error) = Rechazo(desenlace);
                return Fallo(ip, motivo, error, prefijo, numeroOrden, numeroVersion);
        }

        // 9. El portal tal como lo devuelve la consulta (mismo armador), ya con la respuesta aplicada.
        return Resultado<PortalDto>.Ok(await new ArmadorDelPortal(dispositivos, ordenes, reloj).ArmarAsync(cliente, ct));
    }

    /// <summary>
    /// Corre con la orden bloqueada: todo se lee acá adentro (no antes), así se valida contra lo último confirmado.
    /// Valida todo antes de tocar nada; si algo no da, devuelve el motivo sin haber modificado ninguna entidad.
    /// </summary>
    private async Task<Desenlace> ResponderConOrdenBloqueadaAsync(
        Guid ordenId, Guid clienteId, int numeroVersion, bool aprobado, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(ordenId, ct);
        if (orden is null || orden.ClienteId != clienteId)
        {
            return Desenlace.OrdenInexistente;
        }

        // Vigente = la enviada de número más alto sin eliminar: los borradores no existen para el cliente. Si responde una
        // versión enviada que el taller eliminó, es un presupuesto viejo (desactualizado), haya o no otra vigente; el
        // número de un borrador se trata como uno que no existe.
        var vigente = await ordenes.ObtenerVersionEnviadaVigenteAsync(orden.Id, ct);
        if (vigente is null)
        {
            var versiones = await ordenes.ListarVersionesPresupuestoAsync(orden.Id, ct);
            return versiones.Any(v => v.Numero == numeroVersion && v.EstaEnviada)
                ? Desenlace.PresupuestoDesactualizado
                : Desenlace.SinPresupuestoVigente;
        }

        if (vigente.Numero != numeroVersion)
        {
            return Desenlace.PresupuestoDesactualizado;
        }

        // Idempotencia: la misma respuesta ya registrada (por el portal o por el personal) es éxito sin escribir nada,
        // aunque la orden ya haya seguido avanzando.
        if (vigente.RespuestaAprobada is { } respuestaPrevia)
        {
            return respuestaPrevia == aprobado ? Desenlace.Repetida : Desenlace.PresupuestoYaRespondido;
        }

        if (orden.Estado != EstadosDeReparacion.EsperandoAprobacion)
        {
            return Desenlace.FueraDeEsperandoAprobacion;
        }

        // Truncada a microsegundos, la precisión con que PostgreSQL guarda la hora: así el portal que devuelve esta misma
        // solicitud (armado con las entidades en memoria) es idéntico al que devuelven después la consulta y las
        // repeticiones idempotentes (leídos de la base).
        var hora = reloj.GetUtcNow();
        var ahora = hora.AddTicks(-(hora.Ticks % TicksPorMicrosegundo));
        var estadoAnterior = orden.Estado;
        // Aceptar → aprobado; rechazar → devolución sin reparar (corre el plazo de retiro).
        var accion = aprobado ? AccionDeEstado.AprobarPresupuesto : AccionDeEstado.RechazarPresupuesto;
        var nuevoEstado = MaquinaDeEstados.Destino(accion);

        // Mismo patrón que ResponderPresupuestoHandler (respuesta + cambio de estado + dos auditorías), sin usuario.
        vigente.RegistrarRespuesta(aprobado, usuarioId: null, ahora);
        orden.Ejecutar(accion, ahora);

        // El local es el de la orden: en el portal no hay usuario del personal del que tomarlo.
        auditoria.Agregar(RegistroAuditoria.Registrar(
            orden.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.PresupuestoRespondido,
            null,
            ahora,
            [
                new CambioDeCampo("version_presupuesto", null, vigente.Numero.ToString(CultureInfo.InvariantCulture)),
                new CambioDeCampo("respuesta", null, aprobado ? "aprobado" : "rechazado"),
                new CambioDeCampo(CampoCanal, null, CanalPortal),
            ]));

        auditoria.Agregar(RegistroAuditoria.Registrar(
            orden.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.EstadoCambiado,
            null,
            ahora,
            [new CambioDeCampo("estado", estadoAnterior, nuevoEstado)]));

        // Aviso al técnico y a Recepción. Solo acá, cuando la respuesta se aplica: la repetición idempotente y los rechazos
        // salen antes. Reemplaza al aviso genérico de cambio de estado (el técnico recibe uno solo).
        await notificador.PresupuestoRespondidoPorPortalAsync(orden, vigente, aprobado, ahora, ct);

        // Respuesta, cambio de estado, auditoría y avisos en un solo guardado, dentro de la transacción del bloqueo.
        await ordenes.GuardarCambiosAsync(ct);
        return Desenlace.Aplicada;
    }

    private static (MotivoDeRechazoDeRespuesta Motivo, Error Error) Rechazo(Desenlace desenlace) =>
        desenlace switch
        {
            Desenlace.OrdenInexistente => (MotivoDeRechazoDeRespuesta.OrdenInexistente, ErrorOrdenInexistente),
            Desenlace.SinPresupuestoVigente => (MotivoDeRechazoDeRespuesta.SinPresupuestoVigente, ErrorSinPresupuestoVigente),
            Desenlace.PresupuestoDesactualizado =>
                (MotivoDeRechazoDeRespuesta.PresupuestoDesactualizado, ErrorPresupuestoDesactualizado),
            Desenlace.PresupuestoYaRespondido => (MotivoDeRechazoDeRespuesta.PresupuestoYaRespondido, ErrorPresupuestoYaRespondido),
            Desenlace.FueraDeEsperandoAprobacion =>
                (MotivoDeRechazoDeRespuesta.FueraDeEsperandoAprobacion, ErrorFueraDeEsperandoAprobacion),
            _ => throw new ArgumentOutOfRangeException(nameof(desenlace), desenlace, "No es un rechazo."),
        };

    private Resultado<PortalDto> Fallo(
        string ip, MotivoDeRechazoDeRespuesta motivo, Error error, string? prefijo, long? numeroOrden, int? numeroVersion)
    {
        bitacora.RespuestaRechazada(ip, motivo, prefijo, numeroOrden, numeroVersion);
        return Resultado<PortalDto>.Falla(error);
    }

    /// <summary>Código inválido: suma al bloqueo de la IP y responde el mismo error uniforme que la consulta.</summary>
    private Resultado<PortalDto> Invalido(string ip, MotivoDeRechazoDeRespuesta motivo, long numeroOrden, int numeroVersion)
    {
        control.RegistrarCodigoInvalido(ip);
        return Fallo(ip, motivo, ConsultarPortalHandler.ErrorCodigoInvalido, null, numeroOrden, numeroVersion);
    }

    private Resultado<PortalDto> Rechazar(
        string ip, DecisionDelControl decision, string? prefijo, long? numeroOrden, int? numeroVersion)
    {
        var motivo = decision.Motivo == MotivoDeRechazo.Bloqueado
            ? MotivoDeRechazoDeRespuesta.Bloqueado
            : MotivoDeRechazoDeRespuesta.Cupo;
        return Fallo(ip, motivo, ConsultarPortalHandler.ErrorDemasiadosIntentos(decision), prefijo, numeroOrden, numeroVersion);
    }
}
