using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Operaciones;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Entregas;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Operaciones;

namespace PuntoIOS.Application.Features.Celulares.Ventas;

/// <summary>
/// Deshace la venta de un celular hecha desde su ficha (<c>POST /celulares/{id}/venta/deshacer</c>, entregas.anular): la venta y su
/// garantía quedan anuladas y lo cobrado al vender sale del libro con un movimiento contrario, de hoy y en la misma cuenta. Una venta
/// directa deja el celular oculto para volver a publicarlo. Si venía de una reserva, la seña no se toca (sigue cobrada) y la reserva
/// vuelve a estar activa: se vende de nuevo descontándola, o se cancela. 400 <c>motivo_requerido</c> o <c>motivo_invalido</c>; 404
/// <c>celular_inexistente</c>; 409 <c>sin_venta</c>, <c>entrega_cambio</c>, <c>venta_de_pedido</c> o <c>venta_de_mostrador</c> (se
/// deshacen desde ahí) y <c>celular_recomprado</c>. Corre con el celular bloqueado y después su reserva.
/// </summary>
public sealed class DeshacerVentaHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    OperacionesUnicas operaciones,
    RegistradorDeMovimientosDeDinero movimientos,
    NotificadorDeEntregasDeshechas notificador)
{
    public async Task<Resultado<CelularDto>> HandleAsync(DeshacerCommand comando, CancellationToken ct)
    {
        if (ReglasParaDeshacer.ValidarMotivo(comando.Motivo) is { } motivoInvalido)
        {
            return Resultado<CelularDto>.Falla(motivoInvalido);
        }

        try
        {
            return await UnaVezAsync(comando, ct);
        }
        catch (ConflictoDeImeiException)
        {
            // Alguien volvió a cargar el equipo entre la verificación y el guardado (índice único): ahora se ve en la base.
            return await UnaVezAsync(comando, ct);
        }
    }

    private Task<Resultado<CelularDto>> UnaVezAsync(DeshacerCommand comando, CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(
            comando.Id,
            token => DeshacerAsync(comando, token),
            (conElCelular, token) => operaciones.EjecutarAsync(
                comando.OperacionId,
                TiposDeOperacion.DeshacerVentaCelular,
                comando with { OperacionId = null },
                celular => celular.Id,
                async (id, t) => Resultado<CelularDto>.Ok(await FichaAsync((await celulares.ObtenerPorIdAsync(id, t))!, t)),
                conElCelular,
                token),
            ct);

    private async Task<CelularDto> FichaAsync(CelularEnVenta celular, CancellationToken ct) =>
        await FichaDeCelular.ArmarAsync(celulares, celular, await celulares.ListarFotosAsync(celular.Id, ct), usuarioActual, ct);

    private async Task<Resultado<CelularDto>> DeshacerAsync(DeshacerCommand comando, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(comando.Id, ct);
        if (celular is null)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.Inexistente());
        }

        if (await FichaDeCelular.VentaDeAsync(celulares, celular, ct) is not { } venta)
        {
            return Resultado<CelularDto>.Falla(new Error(
                TipoError.Conflicto,
                ReservasYVentasErrores.SinVenta,
                "El celular ya no figura vendido: puede que otra persona ya lo haya deshecho. Actualizá la página."));
        }

        if (!ReglasParaDeshacer.EsLaVista(comando.Visto, venta.VendidaEn))
        {
            return Resultado<CelularDto>.Falla(ReglasParaDeshacer.Cambio());
        }

        if (venta.PedidoId is { } pedidoId)
        {
            var pedido = PedidoDelCelularDto.Desde(pedidoId, await celulares.ObtenerNumerosDePedidoAsync([pedidoId], ct))!;
            return Resultado<CelularDto>.Falla(new Error(
                TipoError.Conflicto,
                "venta_de_pedido",
                $"Se vendió con el pedido {pedido.Numero}: deshacé la entrega desde ese pedido.",
                new Dictionary<string, object?> { ["pedidoId"] = pedido.Id, ["pedidoNumero"] = pedido.Numero }));
        }

        if (venta.VentaMostradorId is { } ventaMostradorId)
        {
            return Resultado<CelularDto>.Falla(new Error(
                TipoError.Conflicto,
                "venta_de_mostrador",
                "Se vendió en el mostrador: anulá esa venta desde Ventas de mostrador.",
                new Dictionary<string, object?> { ["ventaMostradorId"] = ventaMostradorId }));
        }

        if ((await celulares.ObtenerRecompradosAsync([celular.Id], ct)).Count > 0)
        {
            return Resultado<CelularDto>.Falla(
                ReglasParaDeshacer.Recomprado([new CelularConProblemaDto(celular.Id, celular.NombreComercial)]));
        }

        ReservaDeCelular? reserva = null;
        if (venta.ReservaId is { } reservaId)
        {
            await celulares.BloquearReservaAsync(reservaId, ct);
            reserva = await celulares.ObtenerReservaAsync(reservaId, ct);
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var motivo = comando.Motivo!.Trim();

        // Solo lo que entró al vender: la seña había entrado al reservar y sigue en el local.
        var errorMovimiento = await movimientos.RevertirAsync(
            OrigenesDeMovimientoDeDinero.VentaCelular,
            venta.Id,
            TiposDeMovimientoDeDinero.Ingreso,
            $"Venta deshecha: {celular.NombreComercial}",
            usuarioId,
            ahora,
            ct);
        if (errorMovimiento is not null)
        {
            return Resultado<CelularDto>.Falla(errorMovimiento);
        }

        venta.DeshacerDeLaFicha(celular, reserva, ahora);
        var cambios = new List<CambioDeCampo> { new("venta", null, venta.Id.ToString()) };
        if (reserva is not null)
        {
            cambios.Add(new CambioDeCampo("reserva", null, reserva.Id.ToString()));
            cambios.Add(new CambioDeCampo("destino_sena", DestinosDeSena.Aplicada, reserva.DestinoSena));
        }

        cambios.Add(new CambioDeCampo("motivo", null, motivo));
        cambios.Add(new CambioDeCampo("monto_devuelto", null, ReglasParaDeshacer.Monto(venta.Saldo)));
        cambios.Add(new CambioDeCampo("estado", EstadosDeCelular.Vendido, celular.Estado));
        auditoria.Agregar(AuditoriaDeReservas.Registrar(celular, AccionesAuditadas.VentaAnulada, usuarioId, ahora, cambios));
        await notificador.AvisarAsync(
            celular.LocalId,
            $"la venta del {celular.NombreComercial}",
            venta.Saldo,
            motivo,
            NotificadorDeReservas.Enlace(celular.Id),
            celular.Id,
            ahora,
            ct);
        await celulares.GuardarCambiosAsync(ct);
        return Resultado<CelularDto>.Ok(await FichaAsync(celular, ct));
    }
}
