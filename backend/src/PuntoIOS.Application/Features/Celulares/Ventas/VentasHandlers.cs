using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Celulares.Ventas;

/// <param name="ClienteId">Opcional (null = consumidor final). Con reserva activa se usa siempre el cliente de la reserva.</param>
/// <param name="PrecioFinal">Null = el precio acordado de la reserva o, sin reserva, el precio de venta.</param>
/// <param name="MetodoPagoSaldo">Obligatorio si queda saldo (precio final − seña &gt; 0).</param>
/// <param name="Garantia">Código de <see cref="OpcionesDeGarantia"/> (obligatorio).</param>
public sealed record VenderCelularCommand(
    Guid CelularId, Guid? ClienteId, decimal? PrecioFinal, string? MetodoPagoSaldo, string? Garantia);

/// <summary>
/// Vende un celular (<c>POST /celulares/{id}/venta</c>), con el celular bloqueado (<c>FOR UPDATE</c>). Disponible: venta
/// directa. Reservado: se convierte su reserva activa (la seña se aplica y NO se vuelve a contar: el ingreso nuevo es el
/// saldo; el cliente es el de la reserva). El celular pasa a vendido (sale del catálogo público). Copia la garantía con su
/// vencimiento y el costo (compra + gastos) con la ganancia. 400 <c>garantia_invalida</c>, <c>precio_invalido</c>,
/// <c>precio_menor_que_sena</c>, <c>metodo_pago_requerido</c>; 403 <c>precio_no_permitido</c> (otro precio que el publicado o el
/// de la reserva, sin precios.definir); 404 <c>celular_inexistente</c> o
/// <c>cliente_inexistente</c>; 409 <c>reservado_por_pedido</c> (se vende al entregar ese pedido),
/// <c>celular_no_disponible</c>, <c>sin_precio</c> o <c>ficha_anulada</c>. Auditado (<c>vendido</c>, sin costos).
/// </summary>
public sealed class VenderCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    RegistradorDeMovimientosDeDinero movimientos)
{
    public async Task<Resultado<CelularDto>> HandleAsync(VenderCelularCommand comando, CancellationToken ct)
    {
        if (!VentaDeCelular.GarantiaEsValida(comando.Garantia))
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Garantia());
        }

        if (comando.PrecioFinal is { } pedido && !VentaDeCelular.PrecioFinalEsValido(pedido))
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.PrecioFinal());
        }

        var ahora = reloj.GetUtcNow();
        return await celulares.EjecutarConCelularBloqueadoAsync(
            comando.CelularId, token => VenderAsync(comando, ahora, token), ct);
    }

    private async Task<Resultado<CelularDto>> VenderAsync(VenderCelularCommand comando, DateTimeOffset ahora, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(comando.CelularId, ct);
        if (celular is null)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.Inexistente());
        }

        if (await ReservadoPorPedido.ErrorAsync(celulares, celular, ct) is { } reservadoPorPedido)
        {
            return Resultado<CelularDto>.Falla(reservadoPorPedido);
        }

        ReservaDeCelular? reserva = null;
        if (celular.Estado == EstadosDeCelular.Reservado)
        {
            reserva = await ExtenderReservaHandler.ReservaActivaBloqueadaAsync(celulares, celular.Id, ct);
            if (reserva is null)
            {
                return Resultado<CelularDto>.Falla(ReservasYVentasErrores.NoDisponible(celular.Estado));
            }
        }
        else if (celular.Estado != EstadosDeCelular.Disponible)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.NoDisponible(celular.Estado));
        }

        var precioPuesto = reserva?.PrecioAcordado ?? celular.PrecioVenta;
        if (ReglaDePrecios.Exigir(usuarioActual, comando.PrecioFinal, precioPuesto) is { } sinPermiso)
        {
            return Resultado<CelularDto>.Falla(sinPermiso);
        }

        if ((comando.PrecioFinal ?? precioPuesto) is not { } precioFinal)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Precio());
        }

        var clienteId = reserva?.ClienteId ?? comando.ClienteId;
        if (reserva is null && clienteId is { } elegido
            && await ReservarCelularHandler.ValidarClienteAsync(celulares, elegido, ct) is { } errorCliente)
        {
            return Resultado<CelularDto>.Falla(errorCliente);
        }

        var sena = reserva?.MontoSena ?? 0m;
        if (precioFinal < sena)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.MenorQueSena(sena));
        }

        if (precioFinal > sena && !ReservaDeCelular.MetodoDePagoEsValido(comando.MetodoPagoSaldo))
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.MetodoDePago());
        }

        var costoTotal = await CostoDeVenta.CalcularAsync(celulares, celular, ct);
        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var estadoAnterior = celular.Estado;
        var venta = VentaDeCelular.Vender(
            celular, reserva, clienteId, precioFinal, comando.MetodoPagoSaldo, comando.Garantia!, costoTotal, usuarioId, ahora);
        celulares.AgregarVenta(venta);
        var cambios = new List<CambioDeCampo>
        {
            new("venta", null, venta.Id.ToString()),
            new("cliente", null, venta.ClienteId?.ToString()),
        };
        if (venta.ReservaId is { } reservaId)
        {
            cambios.Add(new CambioDeCampo("reserva", null, reservaId.ToString()));
        }

        cambios.AddRange(
        [
            new CambioDeCampo("precio_final", null, CelularEnVenta.FormatearMonto(venta.PrecioFinal)),
            new CambioDeCampo("sena_aplicada", null, CelularEnVenta.FormatearMonto(venta.SenaAplicada)),
            new CambioDeCampo("saldo", null, CelularEnVenta.FormatearMonto(venta.Saldo)),
            new CambioDeCampo("metodo_pago_saldo", null, venta.MetodoPagoSaldo),
            new CambioDeCampo("garantia", null, venta.Garantia),
            new CambioDeCampo("estado", estadoAnterior, celular.Estado),
        ]);
        auditoria.Agregar(AuditoriaDeReservas.Registrar(celular, AccionesAuditadas.Vendido, usuarioId, ahora, cambios));

        // Entra al libro solo el saldo: la seña aplicada ya entró cuando se reservó (S31, sin doble conteo).
        if (venta.Saldo > 0 && venta.MetodoPagoSaldo is { } metodo)
        {
            var errorMovimiento = await movimientos.RegistrarIngresoPorMetodoPagoAsync(
                metodo,
                venta.Saldo,
                CategoriasDeMovimientoDeDinero.VentaCelular,
                OrigenesDeMovimientoDeDinero.VentaCelular,
                venta.Id,
                $"Venta celular {celular.Marca} {celular.Modelo}".Trim(),
                usuarioId,
                ahora,
                ct);
            if (errorMovimiento is not null)
            {
                return Resultado<CelularDto>.Falla(errorMovimiento);
            }
        }

        await celulares.GuardarCambiosAsync(ct);

        return Resultado<CelularDto>.Ok(
            await FichaDeCelular.ArmarAsync(celulares, celular, await celulares.ListarFotosAsync(celular.Id, ct), usuarioActual, ct));
    }
}

/// <param name="Desde">Primer día incluido (día de Argentina, UTC−03:00); null = sin límite.</param>
/// <param name="Hasta">Último día incluido (día de Argentina, UTC−03:00); null = sin límite.</param>
public sealed record ListarVentasQuery(DateOnly? Desde, DateOnly? Hasta, PageRequest Pagina);

/// <summary>
/// Ventas de celulares del local (<c>GET /celulares/ventas</c>), la más nueva primero. <c>desde</c> y <c>hasta</c> son
/// días (inclusive) de Argentina; <c>desde</c> posterior a <c>hasta</c> → 400 <c>rango_invalido</c>. Costo y ganancia
/// solo para quien tiene celulares.ver_costos.
/// </summary>
public sealed class ListarVentasHandler(ICelularRepositorio celulares, ICurrentUserAccessor usuarioActual)
{
    /// <summary>Argentina no tiene horario de verano: los días de las ventas se cuentan en UTC−03:00.</summary>
    public static readonly TimeSpan HusoHorario = TimeSpan.FromHours(-3);

    public async Task<Resultado<PagedResult<VentaResumenDto>>> HandleAsync(ListarVentasQuery consulta, CancellationToken ct)
    {
        if (consulta.Desde is { } d && consulta.Hasta is { } h && d > h)
        {
            return Resultado<PagedResult<VentaResumenDto>>.Falla(ReservasYVentasErrores.Rango());
        }

        var desde = consulta.Desde is { } inicio ? InicioDelDia(inicio) : (DateTimeOffset?)null;
        var hasta = consulta.Hasta is { } fin && fin < DateOnly.MaxValue ? InicioDelDia(fin.AddDays(1)) : (DateTimeOffset?)null;
        var resultado = await celulares.ListarVentasAsync(desde, hasta, consulta.Pagina, ct);
        var clienteIds = resultado.Items.Where(f => f.Venta.ClienteId is not null)
            .Select(f => f.Venta.ClienteId!.Value).Distinct().ToList();
        var clientes = clienteIds.Count == 0
            ? new Dictionary<Guid, ClienteDeCelular>()
            : await celulares.ObtenerClientesAsync(clienteIds, ct);
        var pedidoIds = resultado.Items.Where(f => f.Venta.PedidoId is not null).Select(f => f.Venta.PedidoId!.Value).ToList();
        var numerosDePedido = pedidoIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await celulares.ObtenerNumerosDePedidoAsync(pedidoIds, ct);
        var verCostos = FichaDeCelular.PuedeVerCostos(usuarioActual);
        return Resultado<PagedResult<VentaResumenDto>>.Ok(new PagedResult<VentaResumenDto>(
            resultado.Items.Select(f => VentaResumenDto.Desde(f, clientes, numerosDePedido, verCostos)).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount));
    }

    /// <summary>Comienzo del día de Argentina, en UTC (PostgreSQL solo guarda y compara instantes en UTC).</summary>
    private static DateTimeOffset InicioDelDia(DateOnly dia) =>
        new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), HusoHorario).ToUniversalTime();
}
