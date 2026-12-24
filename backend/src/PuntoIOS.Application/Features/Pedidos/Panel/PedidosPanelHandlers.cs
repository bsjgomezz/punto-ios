using System.Globalization;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Celulares.Ventas;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Pedidos.Panel;

/// <summary>Filtro <c>estado</c> del listado: <c>activos</c> (pendientes y preparados) o uno de los estados.</summary>
public static class FiltrosDeEstadoDePedido
{
    public const string Activos = "activos";
}

/// <summary>Filtro <c>pendiente</c> del listado: <c>entregar</c> (pagados que siguen pendientes o preparados).</summary>
public static class FiltrosDePendienteDePedido
{
    public const string Entregar = "entregar";
}

public sealed record ListarPedidosQuery(
    string? Estado, string? Buscar, PageRequest Pagina, string? Pago = null, string? Pendiente = null);

/// <summary>
/// Pedidos del panel (<c>GET /pedidos</c>): pendientes primero (el que vence antes primero), después preparados y después
/// el resto, del más nuevo al más viejo. <c>estado</c>: vacío = todos; <c>activos</c> = pendiente y preparado; o
/// <c>pendiente</c>, <c>preparado</c>, <c>entregado</c>, <c>cancelado</c>; otro valor → 400 <c>estado_invalido</c>.
/// <c>pago</c>: vacío = todos o un estado de pago (otro valor → 400 <c>pago_invalido</c>); <c>sin_pagar</c> lista solo lo que
/// falta cobrar, sin los entregados ni los cancelados. <c>pendiente</c>: vacío = todos o <c>entregar</c>, los pagados que
/// faltan entregar (otro valor → 400 <c>pendiente_invalido</c>). <c>q</c>: número, nombre o teléfono, sin distinguir tildes.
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

        var porEntregar = !string.IsNullOrWhiteSpace(consulta.Pendiente);
        if (porEntregar && consulta.Pendiente!.Trim() != FiltrosDePendienteDePedido.Entregar)
        {
            return Resultado<PagedResult<PedidoPanelResumenDto>>.Falla(
                TipoError.Validacion, PedidosErrores.PendienteInvalido, "El filtro de pendientes no existe: entregar.");
        }

        var texto = string.IsNullOrWhiteSpace(consulta.Buscar) ? null : consulta.Buscar.Trim();
        var resultado = await pedidos.ListarAsync(
            new FiltroDePedidos(estados, texto, estadosDePago, porEntregar), consulta.Pagina, ct);
        var enVenta = await CelularesLiberados.QueSiguenEnVentaAsync(pedidos, resultado.Items, ct);
        return Resultado<PagedResult<PedidoPanelResumenDto>>.Ok(new PagedResult<PedidoPanelResumenDto>(
            resultado.Items.Select(p => PedidoPanelResumenDto.Desde(p, enVenta)).ToList(),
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
        var enVenta = await CelularesLiberados.QueSiguenEnVentaAsync(pedidos, [pedido], ct);
        return Resultado<PedidoPanelDto>.Ok(PedidoPanelDto.Desde(pedido, cuenta, enVenta));
    }
}

/// <summary>La garantía elegida para un celular del pedido: un código de <see cref="OpcionesDeGarantia"/>.</summary>
public sealed record GarantiaDeCelular(Guid CelularId, string? Garantia);

/// <summary>
/// Cambio de estado pedido desde el panel: <c>preparado</c>, <c>entregado</c> o <c>cancelado</c> (con motivo). Entregar exige
/// monto y método de pago y, si el pedido lleva celulares, la garantía de cada uno.
/// </summary>
public sealed record CambiarEstadoPedidoCommand(
    Guid PedidoId,
    string? Estado,
    string? Motivo,
    decimal? MontoCobrado = null,
    string? MetodoPago = null,
    IReadOnlyList<GarantiaDeCelular>? Garantias = null);

/// <summary>
/// El local prepara, entrega o cancela un pedido (<c>POST /pedidos/{id}/estado</c>), con el pedido, sus
/// celulares y sus variantes bloqueados (en ese orden y cada grupo por id). 400 <c>estado_invalido</c>; cancelar exige motivo (400
/// <c>motivo_requerido</c>, o <c>motivo_invalido</c> si no tiene de 3 a 200 caracteres); 404 <c>pedido_inexistente</c>;
/// 409 <c>transicion_invalida</c>; 409 <c>celular_no_reservado</c> al preparar o entregar uno al que le falta un iPhone que volvió a la
/// venta. Entregar libera la reserva y DESPUÉS registra una venta por ítem (motivo
/// "Pedido PED-000012", con el aviso de stock bajo si corresponde); si alguna variante ya no tiene stock real, 409
/// <c>stock_insuficiente</c> y no cambia nada. Cada ítem entregado guarda una copia del costo de su variante en ese
/// momento (costo de lo vendido del resumen financiero). Entregar exige el cobro (S31): <c>MontoCobrado</c> y <c>MetodoPago</c>; si
/// falta alguno, 409 <c>cobro_requerido</c>; monto no positivo o con más de 2 decimales, 400 <c>monto_invalido</c>; método
/// que no existe, 400 <c>metodo_pago_invalido</c>; otro monto que el total sin precios.definir, 403 <c>precio_no_permitido</c>. El cobro queda como ingreso "Pedido web" en el libro de dinero, en la
/// cuenta que el mapa asigna al método, y si el pago no estaba registrado el pedido queda pagado con ese medio. Cancelar
/// libera la reserva y deja a devolver uno pagado. Con un comprobante sin revisar no se entrega ni se cancela: 409
/// <c>pago_por_revisar</c>. Todo queda auditado en <c>pedido</c> (y cada
/// venta, en el <c>producto</c> o el <c>celular</c>).
/// <para>
/// Cada celular del pedido se vende al entregar, con la garantía elegida, el precio congelado en el pedido y su costo
/// copiado (<see cref="CostoDeVenta"/>): si falta alguna garantía, 409 <c>garantia_requerida</c> (con <c>celulares</c>);
/// si no existe, 400 <c>garantia_invalida</c>; si el celular ya no lo reserva este pedido, 409
/// <c>celular_no_reservado</c>. La venta no escribe en el libro: el único ingreso es el del pedido, por lo cobrado.
/// </para>
/// </summary>
public sealed class CambiarEstadoPedidoHandler(
    IPedidoRepositorio pedidos,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    NotificadorDeStockBajo notificadorDeStock,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    RegistradorDeMovimientosDeDinero movimientos,
    ICelularRepositorio celulares)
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
            token => CambiarAsync(comando, estado, usuarioId, token), ct);
        if (!resultado.EsExitoso)
        {
            return Resultado<PedidoPanelDto>.Falla(resultado.Error!);
        }

        var pedido = resultado.Valor!;
        var cuenta = await cuentas.ObtenerPorIdAsync(pedido.CuentaClienteId, ct);
        return Resultado<PedidoPanelDto>.Ok(PedidoPanelDto.Desde(pedido, cuenta));
    }

    private async Task<Resultado<PedidoDeTienda>> CambiarAsync(
        CambiarEstadoPedidoCommand comando, string estado, Guid? usuarioId, CancellationToken ct)
    {
        await pedidos.BloquearPedidoAsync(comando.PedidoId, ct);
        var pedido = await pedidos.ObtenerPorIdAsync(comando.PedidoId, ct);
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

        // Un iPhone que volvió a la venta no se separa ni se entrega: puede ser de otro. Se puede cancelar.
        if (estado != EstadosDePedido.Cancelado && pedido.LeFaltaApartar)
        {
            return Resultado<PedidoDeTienda>.Falla(pedido.EstadoDePago == EstadosDePago.Informado
                ? PedidosErrores.PagoSinRevisar()
                : PedidosErrores.FaltaElIphone());
        }

        if (estado == EstadosDePedido.Entregado
            && ReglaDePrecios.Exigir(usuarioActual, comando.MontoCobrado, pedido.Total) is { } sinPermiso)
        {
            return Resultado<PedidoDeTienda>.Falla(sinPermiso);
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
                if (await EntregarAsync(
                        pedido,
                        comando.MontoCobrado!.Value,
                        comando.MetodoPago!.Trim(),
                        comando.Garantias ?? [],
                        usuarioId,
                        ahora,
                        ct) is { } error)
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
                    comando.Motivo,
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
    /// Libera la reserva y registra las ventas. Primero revisa las garantías, todos los celulares y todas las variantes: si
    /// algo no se puede devuelve el error sin registrar nada (el caso de uso no guarda, así no cambia nada).
    /// </summary>
    private async Task<Error?> EntregarAsync(
        PedidoDeTienda pedido,
        decimal montoCobrado,
        string metodoPago,
        IReadOnlyList<GarantiaDeCelular> elegidas,
        Guid? usuarioId,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        // Las de celulares que no son del pedido no se miran; si una viene repetida vale la última.
        var garantias = elegidas
            .Where(g => !string.IsNullOrWhiteSpace(g.Garantia))
            .GroupBy(g => g.CelularId)
            .ToDictionary(g => g.Key, g => g.Last().Garantia!);
        var sinGarantia = pedido.Celulares.Select(c => c.CelularId).Where(id => !garantias.ContainsKey(id)).ToList();
        if (sinGarantia.Count > 0)
        {
            return PedidosErrores.FaltaGarantia(sinGarantia);
        }

        if (pedido.Celulares.Any(c => !VentaDeCelular.GarantiaEsValida(garantias[c.CelularId])))
        {
            return ReservasYVentasErrores.Garantia();
        }

        var enTienda = await ReservasDePedido.BloquearCelularesAsync(
            pedidos, pedido.Celulares.Select(c => c.CelularId).ToList(), ct);
        var variantes = await ReservasDePedido.BloquearVariantesAsync(pedidos, pedido, ct);
        foreach (var copia in pedido.Celulares)
        {
            var celular = enTienda.GetValueOrDefault(copia.CelularId)?.Celular;
            if (celular?.Estado != EstadosDeCelular.Reservado || celular.ReservadoPorPedidoId != pedido.Id)
            {
                return PedidosErrores.SinReserva(celular?.NombreComercial ?? $"{copia.Modelo} {copia.Almacenamiento}");
            }
        }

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

        await VenderCelularesAsync(pedido, enTienda, garantias, metodoPago, usuarioId, ahora, ct);

        // El cobro entra al libro de dinero en la misma transacción que la entrega (S31). Es el único ingreso: incluye los
        // celulares, cuyas ventas no escriben en el libro.
        var errorMovimiento = await movimientos.RegistrarIngresoPorMetodoPagoAsync(
            metodoPago,
            montoCobrado,
            CategoriasDeMovimientoDeDinero.PedidoWeb,
            OrigenesDeMovimientoDeDinero.PedidoWeb,
            pedido.OrigenDelCobro,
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

    /// <summary>
    /// Una venta por celular del pedido (ya bloqueado y revisado), al precio congelado: si se cobró otro monto, la diferencia
    /// queda en el pedido. El cliente es la ficha vinculada hoy a la cuenta o, si no hay, la que tenía al pedir. La auditoría
    /// no lleva costos.
    /// </summary>
    private async Task VenderCelularesAsync(
        PedidoDeTienda pedido,
        IReadOnlyDictionary<Guid, CelularEnTienda> enTienda,
        IReadOnlyDictionary<Guid, string> garantias,
        string metodoPago,
        Guid? usuarioId,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        if (pedido.Celulares.Count == 0)
        {
            return;
        }

        var clienteId = (await cuentas.ObtenerPorIdAsync(pedido.CuentaClienteId, ct))?.ClienteId ?? pedido.ClienteId;
        foreach (var copia in pedido.Celulares)
        {
            var celular = enTienda[copia.CelularId].Celular;
            var estadoAnterior = celular.Estado;
            var venta = VentaDeCelular.VenderPorPedido(
                celular,
                pedido.Id,
                clienteId,
                copia.Precio,
                metodoPago,
                garantias[copia.CelularId],
                await CostoDeVenta.CalcularAsync(celulares, celular, ct),
                usuarioId,
                ahora);
            celulares.AgregarVenta(venta);
            auditoria.Agregar(AuditoriaDeReservas.Registrar(celular, AccionesAuditadas.Vendido, usuarioId, ahora,
            [
                new CambioDeCampo("venta", null, venta.Id.ToString()),
                new CambioDeCampo("pedido", null, pedido.Numero),
                new CambioDeCampo("precio_final", null, CelularEnVenta.FormatearMonto(venta.PrecioFinal)),
                new CambioDeCampo("garantia", null, venta.Garantia),
                new CambioDeCampo("estado", estadoAnterior, celular.Estado),
            ]));
        }
    }
}
