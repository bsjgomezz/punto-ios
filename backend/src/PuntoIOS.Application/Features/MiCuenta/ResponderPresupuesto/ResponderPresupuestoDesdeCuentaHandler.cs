using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Portal.ResponderPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.Puertos;

namespace PuntoIOS.Application.Features.MiCuenta.ResponderPresupuesto;

/// <summary>Igual que la respuesta del portal, sin código: el cliente sale de la ficha vinculada a la cuenta.</summary>
public sealed record ResponderPresupuestoDesdeCuentaCommand(
    string Uid, long? NumeroOrden, int? VersionPresupuesto, bool? Aprobado);

/// <summary>
/// El cliente aprueba o rechaza desde "Mis reparaciones" la versión vigente del presupuesto de una de sus órdenes
/// (<c>POST /mi-cuenta/presupuesto/respuesta</c>, S23.8), sin volver a escribir el código. Usa la MISMA lógica que el
/// portal (<see cref="RespuestaDelClienteAlPresupuesto"/>): orden solo entre las de la ficha vinculada (404
/// <c>orden_inexistente</c>, igual exista o no en otro cliente), bloqueo de la orden, idempotencia (la misma respuesta →
/// 200 sin escribir), 409 <c>presupuesto_ya_respondido</c> / <c>presupuesto_desactualizado</c> /
/// <c>fuera_de_esperando_aprobacion</c> / <c>sin_presupuesto_vigente</c>, auditoría sin usuario y avisos. La auditoría
/// lleva <c>canal = cuenta</c>. No pasa por el control de intentos del portal: la cuenta ya está autenticada (el límite
/// de escrituras lo pone la sección <c>MiCuenta</c> de la API).
/// <para>
/// Orden: cuenta (404 <c>cuenta_inexistente</c>) → vínculo (404 <c>sin_vincular</c>) → datos (400
/// <c>solicitud_invalida</c>) → orden y respuesta. Devuelve el mismo <see cref="PortalDto"/> que
/// <c>GET /mi-cuenta/reparaciones</c>, ya con la respuesta.
/// </para>
/// </summary>
public sealed class ResponderPresupuestoDesdeCuentaHandler(
    ICuentaClienteRepositorio cuentas,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IOrdenReparacionRepositorio ordenes,
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    TimeProvider reloj,
    NotificadorDeReparaciones notificador)
{
    private static readonly Error ErrorSolicitudInvalida =
        new(
            TipoError.Validacion,
            ResponderPresupuestoPortalHandler.SolicitudInvalida,
            "Faltan datos de la respuesta o no son válidos.");

    public async Task<Resultado<PortalDto>> HandleAsync(ResponderPresupuestoDesdeCuentaCommand command, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(command.Uid, ct);
        if (cuenta is null)
        {
            return Resultado<PortalDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var cliente = cuenta.ClienteId is { } clienteId ? await clientes.ObtenerPorIdAsync(clienteId, ct) : null;
        if (cliente is null)
        {
            return Resultado<PortalDto>.Falla(CuentaDelCliente.ErrorSinVincular);
        }

        if (command.NumeroOrden is not { } numeroOrden || numeroOrden < 1
            || command.VersionPresupuesto is not { } numeroVersion || numeroVersion < 1
            || command.Aprobado is not { } aprobado)
        {
            return Resultado<PortalDto>.Falla(ErrorSolicitudInvalida);
        }

        var desenlace = await new RespuestaDelClienteAlPresupuesto(ordenes, productos, auditoria, reloj, notificador)
            .ResponderAsync(cliente.Id, numeroOrden, numeroVersion, aprobado, CuentaDelCliente.CanalCuenta, ct);
        if (desenlace is not (DesenlaceDeRespuesta.Aplicada or DesenlaceDeRespuesta.Repetida))
        {
            return Resultado<PortalDto>.Falla(RespuestaDelClienteAlPresupuesto.ErrorDe(desenlace));
        }

        return Resultado<PortalDto>.Ok(await new ArmadorDelPortal(dispositivos, ordenes, reloj).ArmarAsync(cliente, ct));
    }
}
