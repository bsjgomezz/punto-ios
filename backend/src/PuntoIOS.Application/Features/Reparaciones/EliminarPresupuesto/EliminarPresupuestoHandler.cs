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
using PuntoIOS.Application.Features.Reparaciones.CambiarEstado;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Reservas;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.EliminarPresupuesto;

/// <summary>
/// Elimina la versión vigente del presupuesto de la orden. Es un borrado lógico: la versión queda guardada con quién y
/// cuándo la eliminó (el personal la sigue viendo como "Eliminada"; el portal del cliente no) y su número no se reutiliza.
/// La vigente pasa a ser la versión anterior no eliminada, si hay.
/// <para>
/// No se puede eliminar un presupuesto aprobado (para cambiarlo se crea una versión nueva) ni tocar el presupuesto fuera
/// de los estados en que se presupuesta (<see cref="OrdenReparacion.PresupuestoEditable"/>: diagnosticando, esperando
/// aprobación o aprobado); si no, 409 <c>presupuesto_no_editable</c>.
/// </para>
/// <para>
/// Estado: eliminar un borrador nunca lo cambia. Eliminar la versión enviada con la orden esperando aprobación la lleva
/// a lo que corresponde según la enviada que queda vigente (ninguna o rechazada → diagnosticando; aprobada → aprobado;
/// sin respuesta → queda esperando aprobación). Ver <see cref="OrdenReparacion.AjustarEstadoTrasEliminarPresupuesto"/>:
/// esas vueltas atrás no están en la tabla de transiciones y se aplican como transición del sistema. El cambio de estado
/// se registra igual que en <see cref="CambiarEstado.CambiarEstadoOrdenHandler"/> y avisa al técnico igual que un cambio
/// de estado.
/// </para>
/// <para>
/// Repuestos: al enviar la versión que se elimina se habían liberado los de la aprobada. Si la orden vuelve a "aprobado", se
/// apartan otra vez en la misma transacción (orden y después variantes, por id). Si ya no está lo que tenía apartado, 409
/// <c>repuesto_sin_stock</c> con el repuesto que falta, y no se elimina nada.
/// </para>
/// <para>
/// Concurrencia: igual que <see cref="CrearVersionPresupuesto.CrearVersionPresupuestoHandler"/>, todo corre con la orden
/// bloqueada, así no se cruza con una respuesta desde el portal o con la creación de otra versión.
/// </para>
/// </summary>
public sealed class EliminarPresupuestoHandler(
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
    public const string PresupuestoAprobado = "presupuesto_aprobado";
    public const string PresupuestoNoEditable = CrearVersionPresupuesto.CrearVersionPresupuestoHandler.PresupuestoNoEditable;

    public async Task<Resultado<OrdenReparacionDto>> HandleAsync(Guid ordenId, CancellationToken ct)
    {
        var resultado = await ordenes.EjecutarConOrdenBloqueadaAsync(
            ordenId, token => EliminarConOrdenBloqueadaAsync(ordenId, token), ct);
        if (resultado.Error is { } error)
        {
            return Resultado<OrdenReparacionDto>.Falla(error);
        }

        // Ya confirmado, fuera del bloqueo. El armador lee la vigente ya confirmada (la anterior no eliminada, o ninguna).
        var armador = new ArmadorDeOrdenes(ordenes, clientes, dispositivos, directorio, usuarioActual);
        return Resultado<OrdenReparacionDto>.Ok((await armador.CompletasAsync([resultado.Valor!], ct))[0]);
    }

    /// <summary>
    /// Corre con la orden bloqueada: la orden y sus versiones se leen acá adentro. Valida todo antes de tocar nada; si algo
    /// no da, devuelve el error sin haber modificado nada. Si todo da, devuelve la orden ya guardada.
    /// </summary>
    private async Task<Resultado<OrdenReparacion>> EliminarConOrdenBloqueadaAsync(Guid ordenId, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(ordenId, ct);
        if (orden is null)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.NoEncontrado, "orden_inexistente", "La orden no existe.");
        }

        if (!orden.PresupuestoEditable)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto, PresupuestoNoEditable, CrearVersionPresupuesto.CrearVersionPresupuestoHandler.MensajeNoEditable);
        }

        var versiones = await ordenes.ListarVersionesPresupuestoAsync(orden.Id, ct);
        var vigente = VersionDePresupuesto.VigenteEntre(versiones);
        if (vigente is null)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto, SinPresupuestoVigente, "La orden no tiene ningún presupuesto para eliminar.");
        }

        if (vigente.RespuestaAprobada == true)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto,
                PresupuestoAprobado,
                "No se puede eliminar un presupuesto aprobado. Editalo para crear una versión nueva.");
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var lasDemas = versiones.Where(v => v.Id != vigente.Id).ToList();
        var nuevaVigente = VersionDePresupuesto.VigenteEntre(lasDemas);
        var nuevaEnviadaVigente = VersionDePresupuesto.EnviadaVigenteEntre(lasDemas);

        if (orden.EstadoTrasEliminarPresupuesto(vigente, nuevaEnviadaVigente) == EstadosDeReparacion.Aprobado)
        {
            var faltantes = await new ReservasDeRepuestos(ordenes, productos, notificador)
                .VolverAlAprobadoAsync(orden, nuevaEnviadaVigente!, ahora, ct);
            if (faltantes.Count > 0)
            {
                return Resultado<OrdenReparacion>.Falla(
                    TipoError.Conflicto,
                    CambiarEstadoOrdenHandler.RepuestoSinStock,
                    $"No se puede volver al presupuesto aprobado: ya no están sus repuestos: {string.Join("; ", faltantes)}. " +
                    "Cargá la compra o ajustá el stock, y probá de nuevo. No se eliminó nada.");
            }
        }

        vigente.Eliminar(usuarioId, ahora);

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.PresupuestoEliminado,
            usuarioId,
            ahora,
            [
                new CambioDeCampo(
                    "version_presupuesto",
                    vigente.Numero.ToString(CultureInfo.InvariantCulture),
                    nuevaVigente?.Numero.ToString(CultureInfo.InvariantCulture)),
            ]));

        var estadoAnterior = orden.Estado;
        if (orden.AjustarEstadoTrasEliminarPresupuesto(vigente, nuevaEnviadaVigente, ahora))
        {
            // Registrado exactamente como CambiarEstadoOrdenHandler (y como CrearVersionPresupuestoHandler.Avanzar).
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Reparacion,
                orden.Id,
                AccionesAuditadas.EstadoCambiado,
                usuarioId,
                ahora,
                [new CambioDeCampo("estado", estadoAnterior, orden.Estado)]));
        }

        // Aviso de cambio de estado al técnico (no hace nada si el estado no cambió).
        await notificador.EstadoCambiadoAsync(orden, estadoAnterior, usuarioId, ahora, ct);

        // La versión eliminada, el cambio de estado, sus registros y el aviso se guardan juntos, dentro del bloqueo.
        await ordenes.GuardarCambiosAsync(ct);
        return Resultado<OrdenReparacion>.Ok(orden);
    }
}
