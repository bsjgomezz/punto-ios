using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.EntregarOrden;

/// <summary>
/// <paramref name="MontoCobrado"/> null = sin cobro (solo válido en una devolución sin reparar).
/// </summary>
public sealed record EntregarOrdenCommand(Guid OrdenId, string? GarantiaCodigo, decimal? MontoCobrado, string? MetodoPago);

/// <summary>
/// "Dispositivo entregado": registra la garantía y el cobro, y mueve el estado a "entregado". Solo desde
/// "listo_para_retirar" (reparado: garantía, monto y método obligatorios) o "devolucion_sin_reparar" (sin garantía y
/// cobro opcional), las únicas que la máquina de estados deja llegar a "entregado". Ver
/// <see cref="OrdenReparacion.RegistrarEntrega"/>. Es la única forma de llegar a "entregado": así nunca queda una entrega
/// sin su registro. Cobrar otro monto que el total del presupuesto aprobado pide precios.definir (403
/// <c>precio_no_permitido</c>).
/// <para>
/// Concurrencia: la lectura, las validaciones y la escritura corren con la orden bloqueada
/// (<see cref="IOrdenReparacionRepositorio.EjecutarConOrdenBloqueadaAsync{T}"/>), porque dos usuarios del personal (o
/// un doble envío) pueden entregar la misma orden a la vez, o alguien moverla de estado mientras tanto. Así se atienden
/// de a una: la primera entrega gana y las demás ven la orden ya "entregado" y reciben 409
/// <c>fuera_de_estado_entregable</c>; nunca dos cobros ni registros de entrega duplicados.
/// </para>
/// </summary>
public sealed class EntregarOrdenHandler(
    IOrdenReparacionRepositorio ordenes,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    NotificadorDeReparaciones notificador,
    RegistradorDeMovimientosDeDinero movimientos)
{
    public async Task<Resultado<OrdenReparacionDto>> HandleAsync(EntregarOrdenCommand comando, CancellationToken ct)
    {
        var resultado = await ordenes.EjecutarConOrdenBloqueadaAsync(
            comando.OrdenId, token => EntregarConOrdenBloqueadaAsync(comando, token), ct);
        if (resultado.Error is { } error)
        {
            return Resultado<OrdenReparacionDto>.Falla(error);
        }

        // Ya confirmado, fuera del bloqueo (armar el DTO no necesita retenerlo). La orden es la que leyó y guardó la
        // operación, que sigue seguida por el contexto (con el cobro y la garantía recién registrados).
        var armador = new ArmadorDeOrdenes(ordenes, clientes, dispositivos, directorio, usuarioActual);
        return Resultado<OrdenReparacionDto>.Ok((await armador.CompletasAsync([resultado.Valor!], ct))[0]);
    }

    /// <summary>
    /// Corre con la orden bloqueada: la orden se lee acá adentro (no antes), así el estado entregable se valida contra lo
    /// ya confirmado. El dominio valida garantía, monto y método de pago antes de cambiar algún campo: si algo no da, se
    /// devuelve el error sin haber modificado nada. Si todo da, devuelve la orden ya guardada.
    /// </summary>
    private async Task<Resultado<OrdenReparacion>> EntregarConOrdenBloqueadaAsync(EntregarOrdenCommand comando, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(comando.OrdenId, ct);
        if (orden is null)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.NoEncontrado, "orden_inexistente", "La orden no existe.");
        }

        if (!MaquinaDeEstados.PuedeEjecutar(AccionDeEstado.Entregar, orden.Estado))
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Conflicto,
                "fuera_de_estado_entregable",
                $"No se puede entregar una orden en estado \"{EstadosDeReparacion.Nombre(orden.Estado)}\".");
        }

        // Reparado y con presupuesto aprobado: se cobra ese total, salvo quien define precios.
        if (orden.Estado == EstadosDeReparacion.ListoParaRetirar
            && await ordenes.ObtenerVersionEnviadaVigenteAsync(orden.Id, ct) is { RespuestaAprobada: true } presupuesto
            && ReglaDePrecios.Exigir(usuarioActual, comando.MontoCobrado, presupuesto.Total) is { } sinPermiso)
        {
            return Resultado<OrdenReparacion>.Falla(sinPermiso);
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var estadoAnterior = orden.Estado;

        try
        {
            orden.RegistrarEntrega(comando.GarantiaCodigo, comando.MontoCobrado, comando.MetodoPago, ahora);
        }
        catch (ArgumentException ex)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.Validacion, "entrega_invalida", MensajeSinParametro(ex));
        }

        orden.Ejecutar(AccionDeEstado.Entregar, ahora);

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.EntregaRegistrada,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("garantia", null, OpcionesDeGarantia.Catalogo[orden.GarantiaCodigo!]),
                new CambioDeCampo("monto_cobrado", null, orden.MontoCobrado?.ToString(CultureInfo.InvariantCulture)),
                new CambioDeCampo("metodo_pago", null, orden.MetodoPago is { } metodo ? MetodosDePago.Catalogo[metodo] : null),
            ]));
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.EstadoCambiado,
            usuarioId,
            ahora,
            [new CambioDeCampo("estado", estadoAnterior, EstadosDeReparacion.Entregado)]));

        // El cobro entra al libro de dinero en la misma transacción (S31). Sin cobro (devolución sin reparar), nada.
        if (orden.MontoCobrado is > 0 && orden.MetodoPago is { } metodoPago)
        {
            var errorMovimiento = await movimientos.RegistrarIngresoPorMetodoPagoAsync(
                metodoPago,
                orden.MontoCobrado.Value,
                CategoriasDeMovimientoDeDinero.Reparacion,
                OrigenesDeMovimientoDeDinero.Reparacion,
                orden.OrigenDelCobro,
                $"Reparación {orden.Numero}",
                usuarioId,
                ahora,
                ct);
            if (errorMovimiento is not null)
            {
                return Resultado<OrdenReparacion>.Falla(errorMovimiento);
            }
        }

        await notificador.EstadoCambiadoAsync(orden, estadoAnterior, usuarioId, ahora, ct);

        // La entrega, el cambio de estado, su auditoría y los avisos se guardan juntos, dentro de la transacción del
        // bloqueo (se confirman al terminar la operación).
        await ordenes.GuardarCambiosAsync(ct);
        return Resultado<OrdenReparacion>.Ok(orden);
    }

    /// <summary>
    /// <see cref="ArgumentException.Message"/> le agrega " (Parameter 'x')" al mensaje: se lo saca para mostrarlo
    /// a quien usa la app. Si el runtime lo arma distinto, se deja el mensaje completo.
    /// </summary>
    private static string MensajeSinParametro(ArgumentException ex)
    {
        var sufijo = $" (Parameter '{ex.ParamName}')";
        return ex.ParamName is not null && ex.Message.EndsWith(sufijo, StringComparison.Ordinal)
            ? ex.Message[..^sufijo.Length]
            : ex.Message;
    }
}
