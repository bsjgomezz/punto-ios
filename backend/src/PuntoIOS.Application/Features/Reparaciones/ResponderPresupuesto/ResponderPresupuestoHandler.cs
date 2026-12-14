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
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Reservas;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto;

public sealed record ResponderPresupuestoCommand(Guid OrdenId, bool Aprobado);

/// <summary>
/// Registra la respuesta (aprobado o rechazado) a la versión ENVIADA vigente del presupuesto (la que ve el cliente; los
/// borradores no se responden) y mueve el estado de la orden: aprobado → "aprobado"; rechazado → "devolución sin
/// reparar" (corre el plazo de retiro). Solo se puede responder mientras la orden está "esperando_aprobacion", y solo
/// una vez por versión. Todo se valida antes de tocar nada, igual que
/// <see cref="CambiarEstado.CambiarEstadoOrdenHandler"/>; el cambio de estado se registra igual que ahí.
/// <para>
/// Concurrencia: la lectura, las validaciones y la escritura corren con la orden bloqueada
/// (<see cref="IOrdenReparacionRepositorio.EjecutarConOrdenBloqueadaAsync{T}"/>), porque el cliente puede estar
/// respondiendo la misma versión desde el portal, otro usuario del personal respondiéndola también, o alguien creando
/// una versión nueva. Así se atienden de a una: la segunda ve lo que confirmó la primera y recibe el 409 que corresponde,
/// nunca dos respuestas, auditoría duplicada ni "aprobado" con una versión más nueva pendiente.
/// </para>
/// </summary>
public sealed class ResponderPresupuestoHandler(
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
    public async Task<Resultado<OrdenReparacionDto>> HandleAsync(ResponderPresupuestoCommand comando, CancellationToken ct)
    {
        var resultado = await ordenes.EjecutarConOrdenBloqueadaAsync(
            comando.OrdenId, token => ResponderConOrdenBloqueadaAsync(comando, token), ct);
        if (resultado.Error is { } error)
        {
            return Resultado<OrdenReparacionDto>.Falla(error);
        }

        // Ya confirmado, fuera del bloqueo (armar el DTO no necesita retenerlo). La orden es la que leyó y guardó la
        // operación: sigue seguida por el contexto, así que el armador ve la respuesta recién registrada.
        var armador = new ArmadorDeOrdenes(ordenes, clientes, dispositivos, directorio, usuarioActual);
        return Resultado<OrdenReparacionDto>.Ok((await armador.CompletasAsync([resultado.Valor!], ct))[0]);
    }

    /// <summary>
    /// Corre con la orden bloqueada: la orden y su versión vigente se leen acá adentro (no antes), así se valida contra lo
    /// último confirmado. Valida todo antes de tocar nada; si algo no da, devuelve el error sin haber modificado ninguna
    /// entidad ni guardado nada. Si todo da, devuelve la orden ya guardada.
    /// </summary>
    private async Task<Resultado<OrdenReparacion>> ResponderConOrdenBloqueadaAsync(
        ResponderPresupuestoCommand comando, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(comando.OrdenId, ct);
        if (orden is null)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.NoEncontrado, "orden_inexistente", "La orden no existe.");
        }

        if (orden.Estado != EstadosDeReparacion.EsperandoAprobacion)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto,
                "fuera_de_esperando_aprobacion",
                "Solo se puede responder el presupuesto mientras la orden está esperando aprobación.");
        }

        var vigente = await ordenes.ObtenerVersionEnviadaVigenteAsync(orden.Id, ct);
        if (vigente is null)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto, "sin_presupuesto_vigente", "La orden no tiene ningún presupuesto enviado para responder.");
        }

        if (vigente.RespuestaAprobada is not null)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto, "presupuesto_ya_respondido", "Esta versión del presupuesto ya tiene una respuesta registrada.");
        }

        var accion = comando.Aprobado ? AccionDeEstado.AprobarPresupuesto : AccionDeEstado.RechazarPresupuesto;
        var nuevoEstado = MaquinaDeEstados.Destino(accion);
        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var estadoAnterior = orden.Estado;

        vigente.RegistrarRespuesta(comando.Aprobado, usuarioId, ahora);
        orden.Ejecutar(accion, ahora);

        if (comando.Aprobado)
        {
            // S30a: aparta del stock los repuestos del presupuesto aprobado. La aprobación no se rechaza por falta de
            // stock: lo que no alcanza queda faltante y se avisa a Compras.
            await new ReservasDeRepuestos(ordenes, productos, notificador)
                .AprobarAsync(orden, vigente, ahora, ct);
        }
        else
        {
            // Libera las reservas de una aprobación anterior, si quedó alguna (p. ej. una versión rechazada después de
            // haber estado aprobada).
            await ReservasDeRepuestos.LiberarAsync(ordenes, productos, orden, ahora, ct);
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.PresupuestoRespondido,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("version_presupuesto", null, vigente.Numero.ToString(CultureInfo.InvariantCulture)),
                new CambioDeCampo("respuesta", null, comando.Aprobado ? "aprobado" : "rechazado"),
            ]));

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.EstadoCambiado,
            usuarioId,
            ahora,
            [new CambioDeCampo("estado", estadoAnterior, nuevoEstado)]));

        await notificador.EstadoCambiadoAsync(orden, estadoAnterior, usuarioId, ahora, ct);

        // La respuesta, el cambio de estado, sus registros de auditoría y los avisos se guardan juntos, dentro de la
        // transacción del bloqueo (se confirman al terminar la operación).
        await ordenes.GuardarCambiosAsync(ct);
        return Resultado<OrdenReparacion>.Ok(orden);
    }
}
