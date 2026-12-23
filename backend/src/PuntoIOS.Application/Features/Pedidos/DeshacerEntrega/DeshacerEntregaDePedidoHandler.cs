using System.Globalization;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Operaciones;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Entregas;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Operaciones;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos.DeshacerEntrega;

/// <summary>
/// Deshace la entrega de un pedido web (<c>POST /pedidos/{id}/entrega/deshacer</c>, entregas.anular). Vuelve a preparado (que no
/// vence) con sus celulares y accesorios apartados otra vez, sus garantías anuladas y, de la plata, solo lo que registró esa entrega
/// dado vuelta: un pago confirmado antes sigue confirmado. Después se entrega de nuevo o se cancela. En una transacción con el pedido,
/// los celulares y las variantes bloqueados (en ese orden y cada grupo por id). 400 <c>motivo_requerido</c> o
/// <c>motivo_invalido</c>; 404 <c>pedido_inexistente</c>; 409 <c>no_esta_entregado</c>, <c>entrega_cambio</c>,
/// <c>celular_no_vendido</c>, <c>celular_recomprado</c> o <c>stock_maximo</c>, sin cambiar nada. No avisa al cliente.
/// </summary>
public sealed class DeshacerEntregaDePedidoHandler(
    IPedidoRepositorio pedidos,
    ICelularRepositorio celulares,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    IFinanzasRepositorio finanzas,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    OperacionesUnicas operaciones,
    RegistradorDeMovimientosDeDinero movimientos,
    NotificadorDeEntregasDeshechas notificador)
{
    public async Task<Resultado<PedidoPanelDto>> HandleAsync(DeshacerCommand comando, CancellationToken ct)
    {
        if (ReglasParaDeshacer.ValidarMotivo(comando.Motivo) is { } motivoInvalido)
        {
            return Resultado<PedidoPanelDto>.Falla(motivoInvalido);
        }

        Resultado<PedidoDeTienda> resultado;
        try
        {
            resultado = await UnaVezAsync(comando, ct);
        }
        catch (ConflictoDeImeiException)
        {
            // Alguien volvió a cargar un equipo entre la verificación y el guardado (índice único): ahora se ve en la base.
            resultado = await UnaVezAsync(comando, ct);
        }

        if (!resultado.EsExitoso)
        {
            return Resultado<PedidoPanelDto>.Falla(resultado.Error!);
        }

        var pedido = resultado.Valor!;
        return Resultado<PedidoPanelDto>.Ok(PedidoPanelDto.Desde(pedido, await cuentas.ObtenerPorIdAsync(pedido.CuentaClienteId, ct)));
    }

    private Task<Resultado<PedidoDeTienda>> UnaVezAsync(DeshacerCommand comando, CancellationToken ct) =>
        pedidos.EjecutarEnTransaccionAsync(
            transaccion => operaciones.EjecutarAsync(
                comando.OperacionId,
                TiposDeOperacion.DeshacerPedido,
                comando with { OperacionId = null },
                pedido => pedido.Id,
                async (id, token) => Resultado<PedidoDeTienda>.Ok((await pedidos.ObtenerPorIdAsync(id, token))!),
                token => DeshacerAsync(comando, token),
                transaccion),
            ct);

    private async Task<Resultado<PedidoDeTienda>> DeshacerAsync(DeshacerCommand comando, CancellationToken ct)
    {
        await pedidos.BloquearPedidoAsync(comando.Id, ct);
        var pedido = await pedidos.ObtenerPorIdAsync(comando.Id, ct);
        if (pedido is null)
        {
            return Resultado<PedidoDeTienda>.Falla(PedidosErrores.Inexistente());
        }

        if (pedido.Estado != EstadosDePedido.Entregado)
        {
            return Resultado<PedidoDeTienda>.Falla(ReglasParaDeshacer.NoEstaEntregado());
        }

        if (!ReglasParaDeshacer.EsLaVista(comando.Visto, pedido.EntregadoEn))
        {
            return Resultado<PedidoDeTienda>.Falla(ReglasParaDeshacer.Cambio());
        }

        // Primero se revisa todo: si algo no se puede, no cambia nada.
        var celularIds = pedido.Celulares.Select(c => c.CelularId).ToList();
        var enTienda = await ReservasDePedido.BloquearCelularesAsync(pedidos, celularIds, ct);
        var ventas = new Dictionary<Guid, VentaDeCelular>();
        foreach (var id in celularIds)
        {
            if (enTienda.GetValueOrDefault(id)?.Celular.Estado == EstadosDeCelular.Vendido
                && await celulares.ObtenerVentaAsync(id, ct) is { } venta
                && venta.PedidoId == pedido.Id)
            {
                ventas[id] = venta;
            }
        }

        if (ventas.Count < celularIds.Count)
        {
            return Resultado<PedidoDeTienda>.Falla(ReglasParaDeshacer.NoVendido(Nombrar(pedido, id => !ventas.ContainsKey(id))));
        }

        if (celularIds.Count > 0 && await celulares.ObtenerRecompradosAsync(celularIds, ct) is { Count: > 0 } recomprados)
        {
            return Resultado<PedidoDeTienda>.Falla(ReglasParaDeshacer.Recomprado(Nombrar(pedido, recomprados.Contains)));
        }

        var variantes = await ReservasDePedido.BloquearVariantesAsync(pedidos, pedido, ct);
        foreach (var item in pedido.Items)
        {
            if (!variantes.TryGetValue(item.VarianteId, out var enVenta)
                || !enVenta.Variante.AdmiteMovimiento(TiposDeMovimientoDeStock.Devolucion, item.Cantidad))
            {
                return Resultado<PedidoDeTienda>.Falla(ReglasParaDeshacer.StockMaximo(item.VarianteId, item.VarianteNombre));
            }
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var motivo = comando.Motivo!.Trim();
        foreach (var id in celularIds)
        {
            var celular = enTienda[id].Celular;
            ventas[id].DeshacerDelPedido(celular, ahora);
            auditoria.Agregar(AuditoriaDeReservas.Registrar(celular, AccionesAuditadas.VentaAnulada, usuarioId, ahora,
            [
                new CambioDeCampo("venta", null, ventas[id].Id.ToString()),
                new CambioDeCampo("pedido", null, pedido.Numero),
                new CambioDeCampo("motivo", null, motivo),
                new CambioDeCampo("estado", EstadosDeCelular.Vendido, celular.Estado),
            ]));
        }

        foreach (var item in pedido.Items)
        {
            Devolver(pedido, item, variantes[item.VarianteId], usuarioId, ahora);
        }

        var cobro = await finanzas.ObtenerMovimientoAsync(
            OrigenesDeMovimientoDeDinero.PedidoWeb, pedido.OrigenDelCobro, TiposDeMovimientoDeDinero.Ingreso, ct);
        var errorMovimiento = await movimientos.RevertirAsync(
            OrigenesDeMovimientoDeDinero.PedidoWeb,
            pedido.OrigenDelCobro,
            TiposDeMovimientoDeDinero.Ingreso,
            $"Entrega deshecha: pedido web {pedido.Numero}",
            usuarioId,
            ahora,
            ct);
        if (errorMovimiento is not null)
        {
            return Resultado<PedidoDeTienda>.Falla(errorMovimiento);
        }

        var pagoAnterior = pedido.EstadoDePago;
        pedido.DeshacerEntrega(ahora);
        var cambios = new List<CambioDeCampo> { new("estado", EstadosDePedido.Entregado, pedido.Estado) };
        if (pedido.EstadoDePago != pagoAnterior)
        {
            cambios.Add(new CambioDeCampo("estado_de_pago", pagoAnterior, pedido.EstadoDePago));
        }

        cambios.Add(new CambioDeCampo("motivo", null, motivo));
        cambios.Add(new CambioDeCampo("monto_devuelto", null, ReglasParaDeshacer.Monto(cobro?.Monto)));
        auditoria.Agregar(RegistroAuditoria.Registrar(
            pedido.LocalId, EntidadesAuditadas.Pedido, pedido.Id, AccionesAuditadas.EntregaDeshecha, usuarioId, ahora, cambios));
        await notificador.AvisarAsync(
            pedido.LocalId,
            $"la entrega del pedido {pedido.Numero}",
            cobro?.Monto,
            motivo,
            NotificadorDePedidos.Enlace(pedido.Id),
            pedido.Id,
            ahora,
            ct);

        // El que reconoce el IMEI repetido; es la misma unidad de trabajo.
        await celulares.GuardarCambiosAsync(ct);
        return Resultado<PedidoDeTienda>.Ok(pedido);
    }

    /// <summary>Vuelve al stock lo que se había vendido y queda apartado otra vez para el pedido.</summary>
    private void Devolver(PedidoDeTienda pedido, ItemDePedido item, VarianteEnVenta enVenta, Guid? usuarioId, DateTimeOffset ahora)
    {
        var variante = enVenta.Variante;
        var stockAnterior = variante.StockActual;
        var registrado = variante.RegistrarMovimiento(
            TiposDeMovimientoDeStock.Devolucion, item.Cantidad, $"Entrega deshecha {pedido.Numero}", null, usuarioId, ahora);
        variante.Reservar(item.Cantidad);
        pedidos.AgregarMovimiento(registrado.Movimiento);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            pedido.LocalId,
            EntidadesAuditadas.Producto,
            enVenta.Producto.Id,
            AccionesAuditadas.StockMovido,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("variante", null, variante.Id.ToString()),
                new CambioDeCampo("movimiento", null, TiposDeMovimientoDeStock.Devolucion),
                new CambioDeCampo("cantidad", null, Entero(item.Cantidad)),
                new CambioDeCampo("stock", Entero(stockAnterior), Entero(variante.StockActual)),
                new CambioDeCampo("pedido", null, pedido.Numero),
            ]));
    }

    private static List<CelularConProblemaDto> Nombrar(PedidoDeTienda pedido, Func<Guid, bool> cuales) => pedido.Celulares
        .Where(c => cuales(c.CelularId))
        .Select(c => new CelularConProblemaDto(
            c.CelularId, CelularEnVenta.NombreComercialDe(c.Marca, c.Modelo, c.Almacenamiento, c.Color)))
        .ToList();

    private static string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);
}
