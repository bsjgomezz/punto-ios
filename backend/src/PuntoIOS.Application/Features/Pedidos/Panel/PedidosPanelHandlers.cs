using System.Globalization;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Pedidos.Panel;

/// <summary>Filtro <c>estado</c> del listado: <c>activos</c> (pendientes y preparados) o uno de los estados.</summary>
public static class FiltrosDeEstadoDePedido
{
    public const string Activos = "activos";
}

public sealed record ListarPedidosQuery(string? Estado, string? Buscar, PageRequest Pagina, string? Pago = null);

/// <summary>
/// Pedidos del panel (<c>GET /pedidos</c>): pendientes primero (el que vence antes primero), después preparados y después
/// el resto, del más nuevo al más viejo. <c>estado</c>: vacío = todos; <c>activos</c> = pendiente y preparado; o
/// <c>pendiente</c>, <c>preparado</c>, <c>entregado</c>, <c>cancelado</c>; otro valor → 400 <c>estado_invalido</c>.
/// <c>pago</c>: vacío = todos o un estado de pago (otro valor → 400 <c>pago_invalido</c>); <c>sin_pagar</c> lista solo lo que
/// falta cobrar, sin los entregados ni los cancelados. <c>q</c>: número, nombre o teléfono, sin distinguir tildes.
/// </summary>
public sealed class ListarPedidosHandler(IPedidoRepositorio pedidos)
{
    public async Task<Resultado<PagedResult<PedidoPanelResumenDto>>> HandleAsync(ListarPedidosQuery consulta, CancellationToken ct)
    {
        string[]? estados = null;
        if (!string.IsNullOrWhiteSpace(consulta.Estado))
        {
            var estado = consulta.Estado.Trim();
            if (estado == FiltrosDeEstadoDePedido.Activos)
            {
                estados = [EstadosDePedido.Pendiente, EstadosDePedido.Preparado];
            }
            else if (EstadosDePedido.Catalogo.ContainsKey(estado))
            {
                estados = [estado];
            }
        }

        if (!string.IsNullOrWhiteSpace(consulta.Estado) && estados is null)
        {
            return Resultado<PagedResult<PedidoPanelResumenDto>>.Falla(
                TipoError.Validacion,
                PedidosErrores.EstadoInvalido,
                "El estado no existe: activos, pendiente, preparado, entregado o cancelado.");
        }

        string[]? estadosDePago = null;
        if (!string.IsNullOrWhiteSpace(consulta.Pago))
        {
            var pago = consulta.Pago.Trim();
            if (!EstadosDePago.Catalogo.ContainsKey(pago))
            {
                return Resultado<PagedResult<PedidoPanelResumenDto>>.Falla(
                    TipoError.Validacion,
                    PedidosErrores.PagoInvalido,
                    "El estado del pago no existe: sin_pagar, informado, pagado, rechazado, a_devolver o devuelto.");
            }

            estadosDePago = [pago];

            // Los entregados antes de que existiera el estado de pago quedaron sin_pagar aunque se cobraron al entregar, y un
            // cancelado sin pagar ya no se cobra: "sin pagar" es solo lo que falta cobrar.
            if (pago == EstadosDePago.SinPagar)
            {
                estados = (estados ?? EstadosDePedido.Catalogo.Keys).Where(EstadosDePedido.EsActivo).ToArray();
            }
        }

        var texto = string.IsNullOrWhiteSpace(consulta.Buscar) ? null : consulta.Buscar.Trim();
        var resultado = await pedidos.ListarAsync(new FiltroDePedidos(estados, texto, estadosDePago), consulta.Pagina, ct);
        return Resultado<PagedResult<PedidoPanelResumenDto>>.Ok(new PagedResult<PedidoPanelResumenDto>(
            resultado.Items.Select(PedidoPanelResumenDto.Desde).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount));
    }
}

/// <summary>Ficha del panel (<c>GET /pedidos/{id}</c>) con el email actual de la cuenta. 404 <c>pedido_inexistente</c>.</summary>
public sealed class ObtenerPedidoHandler(IPedidoRepositorio pedidos, ICuentaClienteRepositorio cuentas)
{
    public async Task<Resultado<PedidoPanelDto>> HandleAsync(Guid id, CancellationToken ct)
    {
        var pedido = await pedidos.ObtenerPorIdAsync(id, ct);
        if (pedido is null)
        {
            return Resultado<PedidoPanelDto>.Falla(PedidosErrores.Inexistente());
        }

        var cuenta = await cuentas.ObtenerPorIdAsync(pedido.CuentaClienteId, ct);
        return Resultado<PedidoPanelDto>.Ok(PedidoPanelDto.Desde(pedido, cuenta));
    }
}

/// <summary>Cambio de estado pedido desde el panel: <c>preparado</c>, <c>entregado</c> o <c>cancelado</c> (con motivo). Entregar exige monto y método de pago.</summary>
public sealed record CambiarEstadoPedidoCommand(Guid PedidoId, string? Estado, string? Motivo, decimal? MontoCobrado = null, string? MetodoPago = null);

/// <summary>
/// El local prepara, entrega o cancela un pedido (<c>POST /pedidos/{id}/estado</c>), con el pedido y sus variantes
/// bloqueados (las variantes ordenadas por id). 400 <c>estado_invalido</c>; cancelar exige motivo (400
/// <c>motivo_requerido</c>, o <c>motivo_invalido</c> si no tiene de 3 a 200 caracteres); 404 <c>pedido_inexistente</c>;
/// 409 <c>transicion_invalida</c>. Entregar libera la reserva y DESPUÉS registra una venta por ítem (motivo
/// "Pedido PED-000012", con el aviso de stock bajo si corresponde); si alguna variante ya no tiene stock real, 409
/// <c>stock_insuficiente</c> y no cambia nada. Cada ítem entregado guarda una copia del costo de su variante en ese
/// momento (costo de lo vendido del resumen financiero). Entregar exige el cobro (S31): <c>MontoCobrado</c> y <c>MetodoPago</c>; si
/// falta alguno, 409 <c>cobro_requerido</c>; monto no positivo o con más de 2 decimales, 400 <c>monto_invalido</c>; método
/// que no existe, 400 <c>metodo_pago_invalido</c>. El cobro queda como ingreso "Pedido web" en el libro de dinero, en la
/// cuenta que el mapa asigna al método, y si el pago no estaba registrado el pedido queda pagado con ese medio. Cancelar
/// libera la reserva y deja a devolver uno pagado. Con un comprobante sin revisar no se entrega ni se cancela: 409
/// <c>pago_por_revisar</c>. Todo queda auditado en <c>pedido</c> (y cada
/// venta, en el <c>producto</c>).
/// </summary>
public sealed class CambiarEstadoPedidoHandler(
    IPedidoRepositorio pedidos,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    NotificadorDeStockBajo notificadorDeStock,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    RegistradorDeMovimientosDeDinero movimientos)
{
    public async Task<Resultado<PedidoPanelDto>> HandleAsync(CambiarEstadoPedidoCommand comando, CancellationToken ct)
    {
        var estado = comando.Estado?.Trim();
        if (estado is not (EstadosDePedido.Preparado or EstadosDePedido.Entregado or EstadosDePedido.Cancelado))
        {
            return Resultado<PedidoPanelDto>.Falla(
                TipoError.Validacion, PedidosErrores.EstadoInvalido, "Elegí el estado: preparado, entregado o cancelado.");
        }

        if (estado == EstadosDePedido.Cancelado)
        {
            if (string.IsNullOrWhiteSpace(comando.Motivo))
            {
                return Resultado<PedidoPanelDto>.Falla(PedidosErrores.FaltaMotivo());
            }

            if (!PedidoDeTienda.MotivoEsValido(OrigenesDeCancelacion.Local, comando.Motivo))
            {
                return Resultado<PedidoPanelDto>.Falla(PedidosErrores.Motivo());
            }
        }

        // Entregar = cobrar (F11: los pedidos se cobran al retirar o entregar). Sin monto o sin método: 409
        // cobro_requerido (no se puede entregar sin anotar el cobro); con valores que no sirven: 400.
        if (estado == EstadosDePedido.Entregado)
        {
            if (comando.MontoCobrado is null || string.IsNullOrWhiteSpace(comando.MetodoPago))
            {
                return Resultado<PedidoPanelDto>.Falla(
                    TipoError.Conflicto,
                    PedidosErrores.CobroRequerido,
                    "Para entregar el pedido anotá el monto cobrado y el método de pago.");
            }

            if (comando.MontoCobrado is not > 0 || comando.MontoCobrado != decimal.Round(comando.MontoCobrado.Value, 2))
            {
                return Resultado<PedidoPanelDto>.Falla(
                    TipoError.Validacion, "monto_invalido", "El monto cobrado tiene que ser mayor a cero, con hasta 2 decimales.");
            }

            if (!MetodosDePago.Catalogo.ContainsKey(comando.MetodoPago.Trim()))
            {
                return Resultado<PedidoPanelDto>.Falla(TipoError.Validacion, "metodo_pago_invalido", "El método de pago no existe.");
            }
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var resultado = await pedidos.EjecutarEnTransaccionAsync(
            token => CambiarAsync(comando.PedidoId, estado, comando.Motivo, comando.MontoCobrado, comando.MetodoPago?.Trim(), usuarioId, token), ct);
        if (!resultado.EsExitoso)
        {
            return Resultado<PedidoPanelDto>.Falla(resultado.Error!);
        }

        var pedido = resultado.Valor!;
        var cuenta = await cuentas.ObtenerPorIdAsync(pedido.CuentaClienteId, ct);
        return Resultado<PedidoPanelDto>.Ok(PedidoPanelDto.Desde(pedido, cuenta));
    }

    private async Task<Resultado<PedidoDeTienda>> CambiarAsync(
        Guid pedidoId, string estado, string? motivo, decimal? montoCobrado, string? metodoPago, Guid? usuarioId, CancellationToken ct)
    {
        await pedidos.BloquearPedidoAsync(pedidoId, ct);
        var pedido = await pedidos.ObtenerPorIdAsync(pedidoId, ct);
        if (pedido is null)
        {
            return Resultado<PedidoDeTienda>.Falla(PedidosErrores.Inexistente());
        }

        if (!MaquinaDeEstadosDePedido.PuedeTransicionar(pedido.Estado, estado))
        {
            return Resultado<PedidoDeTienda>.Falla(PedidosErrores.Transicion(pedido.Estado, estado));
        }

        if (estado is EstadosDePedido.Entregado or EstadosDePedido.Cancelado && pedido.EstadoDePago == EstadosDePago.Informado)
        {
            return Resultado<PedidoDeTienda>.Falla(PedidosErrores.PagoSinRevisar());
        }

        var ahora = reloj.GetUtcNow();
        var (anterior, pagoAnterior) = (pedido.Estado, pedido.EstadoDePago);
        switch (estado)
        {
            case EstadosDePedido.Preparado:
                pedido.Preparar(usuarioId, ahora);
                auditoria.Agregar(ReservasDePedido.Auditar(pedido, AccionesAuditadas.Preparado, anterior, pagoAnterior, usuarioId, ahora));
                break;

            case EstadosDePedido.Entregado:
                if (await EntregarAsync(pedido, montoCobrado!.Value, metodoPago!, usuarioId, ahora, ct) is { } error)
                {
                    return Resultado<PedidoDeTienda>.Falla(error);
                }

                auditoria.Agregar(ReservasDePedido.Auditar(pedido, AccionesAuditadas.Entregado, anterior, pagoAnterior, usuarioId, ahora));
                break;

            default:
                await ReservasDePedido.CancelarAsync(
                    pedidos,
                    auditoria,
                    pedido,
                    OrigenesDeCancelacion.Local,
                    motivo,
                    usuarioId,
                    AccionesAuditadas.Cancelado,
                    ahora,
                    ct);
                break;
        }

        await pedidos.GuardarCambiosAsync(ct);
        return Resultado<PedidoDeTienda>.Ok(pedido);
    }

    /// <summary>
    /// Libera la reserva y registra las ventas. Primero revisa todas las variantes: si alguna no alcanza devuelve el error
    /// sin registrar nada (el caso de uso no guarda, así no cambia nada).
    /// </summary>
    private async Task<Error?> EntregarAsync(PedidoDeTienda pedido, decimal montoCobrado, string metodoPago, Guid? usuarioId, DateTimeOffset ahora, CancellationToken ct)
    {
        var variantes = await ReservasDePedido.BloquearVariantesAsync(pedidos, pedido, ct);
        ReservasDePedido.Liberar(pedido, variantes);

        foreach (var item in pedido.Items)
        {
            if (!variantes.TryGetValue(item.VarianteId, out var enVenta))
            {
                return PedidosErrores.StockReal(item.VarianteNombre, 0);
            }

            var variante = enVenta.Variante;
            if (!variante.AdmiteMovimiento(TiposDeMovimientoDeStock.Venta, item.Cantidad)
                || !variante.RespetaReservas(TiposDeMovimientoDeStock.Venta, item.Cantidad))
            {
                return PedidosErrores.StockReal(item.VarianteNombre, variante.StockActual);
            }
        }

        var motivo = $"Pedido {pedido.Numero}";
        foreach (var item in pedido.Items)
        {
            var enVenta = variantes[item.VarianteId];
            var variante = enVenta.Variante;
            var stockAnterior = variante.StockActual;
            var registrado = variante.RegistrarMovimiento(
                TiposDeMovimientoDeStock.Venta, item.Cantidad, motivo, null, usuarioId, ahora);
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
                    new CambioDeCampo("movimiento", null, TiposDeMovimientoDeStock.Venta),
                    new CambioDeCampo("cantidad", null, item.Cantidad.ToString(CultureInfo.InvariantCulture)),
                    new CambioDeCampo(
                        "stock",
                        stockAnterior.ToString(CultureInfo.InvariantCulture),
                        variante.StockActual.ToString(CultureInfo.InvariantCulture)),
                    new CambioDeCampo("pedido", null, pedido.Numero),
                ]));

            if (registrado.AvisarStockBajo)
            {
                await notificadorDeStock.StockBajoAsync(enVenta.Producto, variante, ahora, ct);
            }
        }

        // El cobro entra al libro de dinero en la misma transacción que la entrega (S31).
        var errorMovimiento = await movimientos.RegistrarIngresoPorMetodoPagoAsync(
            metodoPago,
            montoCobrado,
            CategoriasDeMovimientoDeDinero.PedidoWeb,
            OrigenesDeMovimientoDeDinero.PedidoWeb,
            pedido.Id,
            $"Pedido web {pedido.Numero}",
            usuarioId,
            ahora,
            ct);
        if (errorMovimiento is not null)
        {
            return errorMovimiento;
        }

        // Copia del costo de cada variante al descontar el stock (costo promedio del inventario): costo de lo vendido. El
        // método del cobro deja pagado el pedido si todavía no lo estaba.
        pedido.Entregar(
            usuarioId,
            ahora,
            pedido.Items.ToDictionary(i => i.VarianteId, i => variantes[i.VarianteId].Variante.Costo),
            metodoPago);
        return null;
    }
}
