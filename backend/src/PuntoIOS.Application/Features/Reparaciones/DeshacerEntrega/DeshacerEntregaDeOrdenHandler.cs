using PuntoIOS.Application.Common.Operaciones;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Entregas;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Operaciones;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.DeshacerEntrega;

/// <summary>
/// Deshace la entrega de una reparación (<c>POST /reparaciones/{id}/entrega/deshacer</c>, entregas.anular): la orden vuelve a esperar
/// el retiro, la garantía se anula y lo cobrado en esa entrega sale del libro con un movimiento contrario, de hoy y en la misma
/// cuenta. Los repuestos siguen usados y el desbloqueo no se recupera. No avisa al cliente. 400 <c>motivo_requerido</c> o
/// <c>motivo_invalido</c>; 404 <c>orden_inexistente</c>; 409 <c>no_esta_entregado</c> o <c>entrega_cambio</c>. Corre con la orden
/// bloqueada: de dos a la vez, la segunda ya no la encuentra entregada.
/// </summary>
public sealed class DeshacerEntregaDeOrdenHandler(
    IOrdenReparacionRepositorio ordenes,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    OperacionesUnicas operaciones,
    RegistradorDeMovimientosDeDinero movimientos,
    NotificadorDeEntregasDeshechas notificador)
{
    public async Task<Resultado<OrdenReparacionDto>> HandleAsync(DeshacerCommand comando, CancellationToken ct)
    {
        if (ReglasParaDeshacer.ValidarMotivo(comando.Motivo) is { } motivoInvalido)
        {
            return Resultado<OrdenReparacionDto>.Falla(motivoInvalido);
        }

        var resultado = await ordenes.EjecutarConOrdenBloqueadaAsync(
            comando.Id,
            token => DeshacerAsync(comando, token),
            (conLaOrden, token) => operaciones.EjecutarAsync(
                comando.OperacionId,
                TiposDeOperacion.DeshacerReparacion,
                comando with { OperacionId = null },
                orden => orden.Id,
                async (id, t) => Resultado<OrdenReparacion>.Ok((await ordenes.ObtenerPorIdAsync(id, t))!),
                conLaOrden,
                token),
            ct);
        if (resultado.Error is { } error)
        {
            return Resultado<OrdenReparacionDto>.Falla(error);
        }

        var armador = new ArmadorDeOrdenes(ordenes, clientes, dispositivos, directorio, usuarioActual);
        return Resultado<OrdenReparacionDto>.Ok((await armador.CompletasAsync([resultado.Valor!], ct))[0]);
    }

    private async Task<Resultado<OrdenReparacion>> DeshacerAsync(DeshacerCommand comando, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(comando.Id, ct);
        if (orden is null)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.NoEncontrado, "orden_inexistente", "La orden no existe.");
        }

        if (orden.Estado != EstadosDeReparacion.Entregado)
        {
            return Resultado<OrdenReparacion>.Falla(ReglasParaDeshacer.NoEstaEntregado());
        }

        if (!ReglasParaDeshacer.EsLaVista(comando.Visto, orden.EntregadoEn))
        {
            return Resultado<OrdenReparacion>.Falla(ReglasParaDeshacer.Cambio());
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var motivo = comando.Motivo!.Trim();
        var cobrado = orden.MontoCobrado;
        var errorMovimiento = await movimientos.RevertirAsync(
            OrigenesDeMovimientoDeDinero.Reparacion,
            orden.OrigenDelCobro,
            TiposDeMovimientoDeDinero.Ingreso,
            $"Entrega deshecha: reparación {orden.Numero}",
            usuarioId,
            ahora,
            ct);
        if (errorMovimiento is not null)
        {
            return Resultado<OrdenReparacion>.Falla(errorMovimiento);
        }

        orden.DeshacerEntrega(await EraDevolucionAsync(orden, ct), ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            orden.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.EntregaDeshecha,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("estado", EstadosDeReparacion.Entregado, orden.Estado),
                new CambioDeCampo("motivo", null, motivo),
                new CambioDeCampo("monto_devuelto", null, ReglasParaDeshacer.Monto(cobrado)),
            ]));
        await notificador.AvisarAsync(
            orden.LocalId,
            $"la entrega de la reparación {orden.Numero}",
            cobrado,
            motivo,
            $"/reparaciones/{orden.Id}",
            orden.Id,
            ahora,
            ct);
        await ordenes.GuardarCambiosAsync(ct);
        return Resultado<OrdenReparacion>.Ok(orden);
    }

    /// <summary>
    /// Si se había devuelto sin reparar. La orden entregada no guarda de qué estado vino, pero solo una devolución tiene el informe
    /// del técnico, el presupuesto rechazado o ningún cobro anotado (a una reparada se le anota siempre, aunque sea cero).
    /// </summary>
    private async Task<bool> EraDevolucionAsync(OrdenReparacion orden, CancellationToken ct) =>
        orden.InformeNoRealizado is not null
        || orden.MontoCobrado is null
        || await ordenes.ObtenerVersionEnviadaVigenteAsync(orden.Id, ct) is { RespuestaAprobada: false };
}
