using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Reservas;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.EnviarPresupuesto;

/// <summary>
/// Envía al cliente una versión del presupuesto y mueve la orden si corresponde. Lo comparten "Guardar y enviar"
/// (<see cref="CrearVersionPresupuestoHandler"/>) y "Enviar presupuesto" sobre un borrador (<see cref="EnviarPresupuestoHandler"/>).
/// NO guarda: quien llama lo hace dentro de su bloqueo.
/// <list type="bullet">
/// <item>Diagnosticando o aprobado → esperando aprobación (todo cambio exige aprobar de nuevo), con su registro de cambio
/// de estado.</item>
/// <item>Esperando aprobación → queda igual: el cliente pasa a responder la versión nueva.</item>
/// </list>
/// Registra <see cref="AccionesAuditadas.PresupuestoEnviado"/> y avisa a Recepción (y al técnico si cambió el estado).
/// Si la orden estaba aprobada (S30a), antes del cambio libera las reservas de repuestos de la versión aprobada: el
/// presupuesto nuevo tiene que aprobarse de nuevo. Que la orden esté en un estado que permite presupuestar lo controla
/// quien llama.
/// </summary>
internal sealed class EnvioDePresupuesto(
    IOrdenReparacionRepositorio ordenes,
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    NotificadorDeReparaciones notificador)
{
    public async Task EnviarAsync(
        OrdenReparacion orden, VersionDePresupuesto version, Guid? usuarioId, DateTimeOffset ahora, CancellationToken ct)
    {
        var estadoInicial = orden.Estado;
        if (estadoInicial == EstadosDeReparacion.Aprobado)
        {
            await ReservasDeRepuestos.LiberarAsync(ordenes, productos, orden, ahora, ct);
        }

        version.Enviar(usuarioId, ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.PresupuestoEnviado,
            usuarioId,
            ahora,
            [new CambioDeCampo("version_presupuesto", null, version.Numero.ToString(CultureInfo.InvariantCulture))]));

        if (MaquinaDeEstados.PuedeEjecutar(AccionDeEstado.EnviarPresupuesto, orden.Estado))
        {
            orden.Ejecutar(AccionDeEstado.EnviarPresupuesto, ahora);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Reparacion,
                orden.Id,
                AccionesAuditadas.EstadoCambiado,
                usuarioId,
                ahora,
                [new CambioDeCampo("estado", estadoInicial, orden.Estado)]));
        }

        await notificador.PresupuestoEnviadoAsync(orden, version, estadoInicial, usuarioId, ahora, ct);
    }
}

/// <summary>
/// "Enviar presupuesto": envía al cliente la versión vigente si es un borrador (ver <see cref="EnvioDePresupuesto"/>).
/// Controles: la orden existe (404) → se puede presupuestar en su estado (409 <c>presupuesto_no_editable</c>) → hay una
/// versión vigente (409 <c>sin_presupuesto_vigente</c>) → es un borrador (409 <c>presupuesto_ya_enviado</c>, p. ej. un
/// doble clic). Todo corre con la orden bloqueada, igual que crear o eliminar una versión.
/// </summary>
public sealed class EnviarPresupuestoHandler(
    IOrdenReparacionRepositorio ordenes,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    NotificadorDeReparaciones notificador)
{
    public const string SinPresupuestoVigente = "sin_presupuesto_vigente";
    public const string PresupuestoYaEnviado = "presupuesto_ya_enviado";

    public async Task<Resultado<OrdenReparacionDto>> HandleAsync(Guid ordenId, CancellationToken ct)
    {
        var resultado = await ordenes.EjecutarConOrdenBloqueadaAsync(
            ordenId, token => EnviarConOrdenBloqueadaAsync(ordenId, token), ct);
        if (resultado.Error is { } error)
        {
            return Resultado<OrdenReparacionDto>.Falla(error);
        }

        var armador = new ArmadorDeOrdenes(ordenes, clientes, dispositivos, directorio, usuarioActual);
        return Resultado<OrdenReparacionDto>.Ok((await armador.CompletasAsync([resultado.Valor!], ct))[0]);
    }

    private async Task<Resultado<OrdenReparacion>> EnviarConOrdenBloqueadaAsync(Guid ordenId, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(ordenId, ct);
        if (orden is null)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.NoEncontrado, "orden_inexistente", "La orden no existe.");
        }

        if (!orden.PresupuestoEditable)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto, CrearVersionPresupuestoHandler.PresupuestoNoEditable, CrearVersionPresupuestoHandler.MensajeNoEditable);
        }

        var vigente = await ordenes.ObtenerVersionVigentePresupuestoAsync(orden.Id, ct);
        if (vigente is null)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto, SinPresupuestoVigente, "La orden no tiene ningún presupuesto para enviar.");
        }

        if (vigente.EstaEnviada)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto, PresupuestoYaEnviado, "Este presupuesto ya se envió al cliente.");
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        await new EnvioDePresupuesto(ordenes, productos, auditoria, local, notificador)
            .EnviarAsync(orden, vigente, usuarioId, ahora, ct);

        // El envío, el cambio de estado, sus registros y los avisos se guardan juntos, dentro del bloqueo.
        await ordenes.GuardarCambiosAsync(ct);
        return Resultado<OrdenReparacion>.Ok(orden);
    }
}
