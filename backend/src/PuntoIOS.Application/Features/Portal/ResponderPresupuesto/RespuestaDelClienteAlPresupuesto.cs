using System.Globalization;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Reservas;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Portal.ResponderPresupuesto;

/// <summary>Cómo terminó la respuesta del cliente al presupuesto (la parte común a portal y cuenta).</summary>
internal enum DesenlaceDeRespuesta
{
    Aplicada,
    Repetida,
    OrdenInexistente,
    SinPresupuestoVigente,
    PresupuestoDesactualizado,
    PresupuestoYaRespondido,
    FueraDeEsperandoAprobacion,
}

/// <summary>
/// Lógica común de la respuesta del propio cliente al presupuesto, una vez que se sabe QUIÉN es el cliente: por su código
/// de seguimiento (portal, <see cref="ResponderPresupuestoPortalHandler"/>) o por la ficha vinculada a su cuenta
/// (<c>ResponderPresupuestoDesdeCuentaHandler</c>, S23.8). Busca la orden solo entre las del cliente, la bloquea, valida
/// versión vigente, idempotencia y estado, escribe la respuesta con el cambio de estado, las dos auditorías (con el
/// <c>canal</c> que corresponda) y los avisos. Reglas completas: ver <see cref="ResponderPresupuestoPortalHandler"/>.
/// </summary>
internal sealed class RespuestaDelClienteAlPresupuesto(
    IOrdenReparacionRepositorio ordenes,
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    TimeProvider reloj,
    NotificadorDeReparaciones notificador)
{
    private const long TicksPorMicrosegundo = TimeSpan.TicksPerMillisecond / 1000;

    /// <summary>Mismo error (misma instancia) exista o no el número en otro cliente: no se puede distinguir un caso del otro.</summary>
    internal static readonly Error ErrorOrdenInexistente =
        new(TipoError.NoEncontrado, ResponderPresupuestoPortalHandler.OrdenInexistente, "No encontramos esa reparación.");

    private static readonly Error ErrorSinPresupuestoVigente =
        new(
            TipoError.Conflicto,
            ResponderPresupuestoPortalHandler.SinPresupuestoVigente,
            "Esta reparación todavía no tiene un presupuesto para responder.");

    private static readonly Error ErrorPresupuestoDesactualizado =
        new(
            TipoError.Conflicto,
            ResponderPresupuestoPortalHandler.PresupuestoDesactualizado,
            "El presupuesto cambió. Actualizá la página para ver el nuevo antes de responder.");

    private static readonly Error ErrorPresupuestoYaRespondido =
        new(
            TipoError.Conflicto,
            ResponderPresupuestoPortalHandler.PresupuestoYaRespondido,
            "Este presupuesto ya tiene otra respuesta registrada.");

    private static readonly Error ErrorFueraDeEsperandoAprobacion =
        new(
            TipoError.Conflicto,
            ResponderPresupuestoPortalHandler.FueraDeEsperandoAprobacion,
            "Este presupuesto no está esperando una respuesta.");

    /// <summary>
    /// Busca la orden <paramref name="numeroOrden"/> solo entre las de <paramref name="clienteId"/> y, con la orden
    /// bloqueada, aplica la respuesta (o explica por qué no). <paramref name="canal"/> va en la auditoría.
    /// </summary>
    public async Task<DesenlaceDeRespuesta> ResponderAsync(
        Guid clienteId, long numeroOrden, int numeroVersion, bool aprobado, string canal, CancellationToken ct)
    {
        // La orden, solo entre las del cliente. No existe y es de otro cliente se ven igual.
        if (await ordenes.ObtenerIdPorNumeroDeClienteAsync(clienteId, numeroOrden, ct) is not { } ordenId)
        {
            return DesenlaceDeRespuesta.OrdenInexistente;
        }

        // Con la orden bloqueada: validar contra lo que hay en la base en este momento y escribir (o no).
        return await ordenes.EjecutarConOrdenBloqueadaAsync(
            ordenId, token => ResponderConOrdenBloqueadaAsync(ordenId, clienteId, numeroVersion, aprobado, canal, token), ct);
    }

    /// <summary>Error de un desenlace que no es <see cref="DesenlaceDeRespuesta.Aplicada"/> ni <see cref="DesenlaceDeRespuesta.Repetida"/>.</summary>
    public static Error ErrorDe(DesenlaceDeRespuesta desenlace) =>
        desenlace switch
        {
            DesenlaceDeRespuesta.OrdenInexistente => ErrorOrdenInexistente,
            DesenlaceDeRespuesta.SinPresupuestoVigente => ErrorSinPresupuestoVigente,
            DesenlaceDeRespuesta.PresupuestoDesactualizado => ErrorPresupuestoDesactualizado,
            DesenlaceDeRespuesta.PresupuestoYaRespondido => ErrorPresupuestoYaRespondido,
            DesenlaceDeRespuesta.FueraDeEsperandoAprobacion => ErrorFueraDeEsperandoAprobacion,
            _ => throw new ArgumentOutOfRangeException(nameof(desenlace), desenlace, "No es un rechazo."),
        };

    /// <summary>
    /// Corre con la orden bloqueada: todo se lee acá adentro (no antes), así se valida contra lo último confirmado.
    /// Valida todo antes de tocar nada; si algo no da, devuelve el motivo sin haber modificado ninguna entidad.
    /// </summary>
    private async Task<DesenlaceDeRespuesta> ResponderConOrdenBloqueadaAsync(
        Guid ordenId, Guid clienteId, int numeroVersion, bool aprobado, string canal, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(ordenId, ct);
        if (orden is null || orden.ClienteId != clienteId)
        {
            return DesenlaceDeRespuesta.OrdenInexistente;
        }

        // Vigente = la enviada de número más alto sin eliminar: los borradores no existen para el cliente. Si responde una
        // versión enviada que el taller eliminó, es un presupuesto viejo (desactualizado), haya o no otra vigente; el
        // número de un borrador se trata como uno que no existe.
        var vigente = await ordenes.ObtenerVersionEnviadaVigenteAsync(orden.Id, ct);
        if (vigente is null)
        {
            var versiones = await ordenes.ListarVersionesPresupuestoAsync(orden.Id, ct);
            return versiones.Any(v => v.Numero == numeroVersion && v.EstaEnviada)
                ? DesenlaceDeRespuesta.PresupuestoDesactualizado
                : DesenlaceDeRespuesta.SinPresupuestoVigente;
        }

        if (vigente.Numero != numeroVersion)
        {
            return DesenlaceDeRespuesta.PresupuestoDesactualizado;
        }

        // Idempotencia: la misma respuesta ya registrada (por el portal, la cuenta o el personal) es éxito sin escribir
        // nada, aunque la orden ya haya seguido avanzando.
        if (vigente.RespuestaAprobada is { } respuestaPrevia)
        {
            return respuestaPrevia == aprobado ? DesenlaceDeRespuesta.Repetida : DesenlaceDeRespuesta.PresupuestoYaRespondido;
        }

        if (orden.Estado != EstadosDeReparacion.EsperandoAprobacion)
        {
            return DesenlaceDeRespuesta.FueraDeEsperandoAprobacion;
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

        if (aprobado)
        {
            await new ReservasDeRepuestos(ordenes, productos, notificador)
                .AprobarAsync(orden, vigente, ahora, ct);
        }
        else
        {
            await ReservasDeRepuestos.LiberarAsync(ordenes, productos, orden, ahora, ct);
        }

        // El local es el de la orden: el cliente no es un usuario del personal del que tomarlo.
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
                new CambioDeCampo(ResponderPresupuestoPortalHandler.CampoCanal, null, canal),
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
        return DesenlaceDeRespuesta.Aplicada;
    }
}
