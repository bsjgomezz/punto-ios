using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos.MisPedidos;

/// <summary>"Mis compras" (<c>GET /mi-cuenta/pedidos</c>): los pedidos de la cuenta, el más nuevo primero.</summary>
public sealed class ListarMisPedidosHandler(ICuentaClienteRepositorio cuentas, IPedidoRepositorio pedidos)
{
    public async Task<Resultado<PagedResult<PedidoResumenDto>>> HandleAsync(string uid, PageRequest pagina, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PagedResult<PedidoResumenDto>>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var resultado = await pedidos.ListarDeLaCuentaAsync(cuenta.Id, pagina, ct);
        var enVenta = await CelularesLiberados.QueSiguenEnVentaAsync(pedidos, resultado.Items, ct);
        return Resultado<PagedResult<PedidoResumenDto>>.Ok(new PagedResult<PedidoResumenDto>(
            resultado.Items.Select(p => PedidoResumenDto.Desde(p, enVenta)).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount));
    }
}

/// <summary>Un pedido de la cuenta (<c>GET /mi-cuenta/pedidos/{id}</c>). 404 <c>pedido_inexistente</c> si no es suyo.</summary>
public sealed class ObtenerMiPedidoHandler(
    ICuentaClienteRepositorio cuentas, IPedidoRepositorio pedidos, ILocalActual local, TimeProvider reloj)
{
    public async Task<Resultado<PedidoDto>> HandleAsync(string uid, Guid pedidoId, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PedidoDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var pedido = await pedidos.ObtenerDeLaCuentaAsync(pedidoId, cuenta.Id, ct);
        if (pedido is null)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.Inexistente());
        }

        var delLocal = await pedidos.ObtenerLocalAsync(local.LocalId, ct);
        var enVenta = await CelularesLiberados.QueSiguenEnVentaAsync(pedidos, [pedido], ct);
        return Resultado<PedidoDto>.Ok(PedidoDto.Desde(pedido, delLocal?.DatosParaTransferir, reloj.GetUtcNow(), enVenta));
    }
}

/// <summary>
/// El cliente cancela su pedido (<c>POST /mi-cuenta/pedidos/{id}/cancelar</c>), solo si está pendiente (si no, 409
/// <c>transicion_invalida</c>) y sin el pago informado ni pagado (409 <c>pago_en_curso</c>). El motivo es opcional (hasta 200; si no, 400 <c>motivo_invalido</c>). Con el pedido y sus
/// variantes bloqueados libera la reserva; queda auditado como <c>cancelado</c> por <c>cliente</c>.
/// </summary>
public sealed class CancelarMiPedidoHandler(
    ICuentaClienteRepositorio cuentas,
    IPedidoRepositorio pedidos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    TimeProvider reloj)
{
    public async Task<Resultado<PedidoDto>> HandleAsync(string uid, Guid pedidoId, string? motivo, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PedidoDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        if (!PedidoDeTienda.MotivoEsValido(OrigenesDeCancelacion.Cliente, motivo))
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.Motivo());
        }

        var cuentaId = cuenta.Id;
        return await pedidos.EjecutarEnTransaccionAsync(async token =>
        {
            await pedidos.BloquearPedidoAsync(pedidoId, token);
            var pedido = await pedidos.ObtenerDeLaCuentaAsync(pedidoId, cuentaId, token);
            if (pedido is null)
            {
                return Resultado<PedidoDto>.Falla(PedidosErrores.Inexistente());
            }

            if (pedido.EstaActivo && pedido.PagoEnCurso)
            {
                return Resultado<PedidoDto>.Falla(PedidosErrores.PagoYaInformado());
            }

            if (pedido.Estado != EstadosDePedido.Pendiente)
            {
                return Resultado<PedidoDto>.Falla(PedidosErrores.Transicion(pedido.Estado, EstadosDePedido.Cancelado));
            }

            var ahora = reloj.GetUtcNow();
            await ReservasDePedido.CancelarAsync(
                pedidos,
                auditoria,
                pedido,
                OrigenesDeCancelacion.Cliente,
                motivo,
                null,
                AccionesAuditadas.Cancelado,
                ahora,
                token);
            await pedidos.GuardarCambiosAsync(token);
            var delLocal = await pedidos.ObtenerLocalAsync(local.LocalId, token);
            return Resultado<PedidoDto>.Ok(PedidoDto.Desde(pedido, delLocal?.DatosParaTransferir, ahora));
        }, ct);
    }
}
