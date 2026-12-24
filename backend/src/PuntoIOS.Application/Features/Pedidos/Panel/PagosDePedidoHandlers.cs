using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos.Panel;

/// <summary>
/// El local acepta el comprobante (<c>POST /pedidos/{id}/pago/confirmar</c>): el pedido queda pagado por transferencia.
/// <c>comprobanteId</c> es el que revisó el empleado. En orden: 404 <c>pedido_inexistente</c>; 400
/// <c>comprobante_requerido</c>; 409 <c>pago_no_informado</c>; 409 <c>comprobante_desactualizado</c> si no es el último (el
/// cliente subió otro). Si los iPhones habían vuelto a la venta los aparta de nuevo; con uno que ya no está, el pago se confirma
/// igual (la plata entró) y al pedido le falta ese iPhone. No escribe en el libro de dinero: el ingreso se anota al entregar. Se audita como
/// <c>pago_confirmado</c>.
/// </summary>
public sealed class ConfirmarPagoHandler(
    IPedidoRepositorio pedidos,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<PedidoPanelDto>> HandleAsync(Guid pedidoId, Guid? comprobanteId, CancellationToken ct) =>
        new CambioDePago(pedidos, cuentas, auditoria, usuarioActual, reloj).EjecutarAsync(
            pedidoId,
            AccionesAuditadas.PagoConfirmado,
            pedido => CambioDePago.ErrorAlRevisar(pedido, comprobanteId),
            (pedido, usuarioId, ahora) => pedido.ConfirmarPago(usuarioId, ahora),
            null,
            ct);
}

/// <summary>
/// El local rechaza el comprobante (<c>POST /pedidos/{id}/pago/rechazar</c>) y el cliente puede subir otro, con 2 horas
/// como mínimo. <c>comprobanteId</c> es el que revisó el empleado. En orden: 404 <c>pedido_inexistente</c>; 400
/// <c>comprobante_requerido</c>, <c>motivo_requerido</c> o <c>motivo_invalido</c> (3 a 200 caracteres); 409
/// <c>pago_no_informado</c>; 409 <c>comprobante_desactualizado</c> si no es el último. Si los iPhones habían vuelto a la venta los
/// aparta de nuevo; con uno que ya no está, el cliente no puede subir otro y el pedido vence solo. Se audita como <c>comprobante_rechazado</c> con el motivo.
/// </summary>
public sealed class RechazarComprobanteHandler(
    IPedidoRepositorio pedidos,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<PedidoPanelDto>> HandleAsync(
        Guid pedidoId, Guid? comprobanteId, string? motivo, CancellationToken ct) =>
        new CambioDePago(pedidos, cuentas, auditoria, usuarioActual, reloj).EjecutarAsync(
            pedidoId,
            AccionesAuditadas.ComprobanteRechazado,
            pedido => CambioDePago.ErrorAlRevisar(pedido, comprobanteId, () => ErrorDelMotivo(motivo)),
            (pedido, usuarioId, ahora) => pedido.RechazarComprobante(motivo, usuarioId, ahora),
            new CambioDeCampo("motivo", null, PedidoDeTienda.NormalizarTexto(motivo)),
            ct);

    private static Error? ErrorDelMotivo(string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return PedidosErrores.FaltaMotivoDelRechazo();
        }

        return PedidoDeTienda.MotivoEsValido(OrigenesDeCancelacion.Local, motivo) ? null : PedidosErrores.Motivo();
    }
}

/// <summary>
/// El local registra un pago a mano, sin comprobante (<c>POST /pedidos/{id}/pago/registrar</c>): <c>transferencia</c>,
/// <c>efectivo</c> u <c>otro</c> (400 <c>medio_invalido</c>). 404 <c>pedido_inexistente</c>; 409 <c>pago_por_revisar</c> con
/// un comprobante sin revisar, <c>pago_ya_registrado</c> si está pagado, a devolver o devuelto, y
/// <c>transicion_invalida</c> si está cancelado. No escribe en el libro de dinero. Se audita como <c>pago_registrado</c>.
/// </summary>
public sealed class RegistrarPagoHandler(
    IPedidoRepositorio pedidos,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<PedidoPanelDto>> HandleAsync(Guid pedidoId, string? medio, CancellationToken ct)
    {
        var elegido = medio?.Trim();
        if (elegido is null || !MediosDePago.Catalogo.ContainsKey(elegido))
        {
            return Resultado<PedidoPanelDto>.Falla(PedidosErrores.MedioNoValido());
        }

        return await new CambioDePago(pedidos, cuentas, auditoria, usuarioActual, reloj).EjecutarAsync(
            pedidoId,
            AccionesAuditadas.PagoRegistrado,
            ErrorAlRegistrar,
            (pedido, usuarioId, ahora) => pedido.RegistrarPago(elegido, usuarioId, ahora),
            new CambioDeCampo("medio", null, elegido),
            ct);
    }

    // El pago primero: uno a devolver o devuelto también está cancelado, y lo que importa es que ya se había pagado.
    private static Error? ErrorAlRegistrar(PedidoDeTienda pedido) => pedido switch
    {
        { EstadoDePago: EstadosDePago.Informado } => PedidosErrores.PagoSinRevisar(),
        { EstadoDePago: EstadosDePago.Pagado or EstadosDePago.ADevolver or EstadosDePago.Devuelto } =>
            PedidosErrores.PagoRegistrado(),
        { Estado: EstadosDePedido.Cancelado } => PedidosErrores.PagoDeUnCancelado(),
        _ => null,
    };
}

/// <summary>
/// El local ya devolvió el dinero de un pedido pagado que canceló (<c>POST /pedidos/{id}/pago/devolucion</c>). 404
/// <c>pedido_inexistente</c>; 409 <c>sin_devolucion_pendiente</c>. No escribe en el libro de dinero (nunca hubo ingreso). Se
/// audita como <c>devolucion_registrada</c>.
/// </summary>
public sealed class RegistrarDevolucionHandler(
    IPedidoRepositorio pedidos,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<PedidoPanelDto>> HandleAsync(Guid pedidoId, CancellationToken ct) =>
        new CambioDePago(pedidos, cuentas, auditoria, usuarioActual, reloj).EjecutarAsync(
            pedidoId,
            AccionesAuditadas.DevolucionRegistrada,
            pedido => pedido.EstadoDePago == EstadosDePago.ADevolver ? null : PedidosErrores.SinDevolucion(),
            (pedido, usuarioId, ahora) => pedido.RegistrarDevolucion(usuarioId, ahora),
            null,
            ct);
}

/// <summary>
/// Un comprobante de un pedido para el panel (<c>GET /pedidos/{id}/comprobantes/{comprobanteId}</c>). 404
/// <c>comprobante_inexistente</c> uniforme: también si el pedido no existe o si falta el archivo.
/// </summary>
public sealed class ObtenerComprobanteDePedidoHandler(IPedidoRepositorio pedidos, IAlmacenDeArchivos almacen)
{
    public async Task<Resultado<ArchivoDeComprobante>> HandleAsync(Guid pedidoId, Guid comprobanteId, CancellationToken ct)
    {
        var pedido = await pedidos.ObtenerPorIdAsync(pedidoId, ct);
        var comprobante = pedido?.Comprobantes.FirstOrDefault(c => c.Id == comprobanteId);
        if (comprobante is null || await almacen.AbrirAsync(comprobante.Ruta, ct) is not { } contenido)
        {
            return Resultado<ArchivoDeComprobante>.Falla(PedidosErrores.ComprobanteNoEncontrado());
        }

        return Resultado<ArchivoDeComprobante>.Ok(new ArchivoDeComprobante(contenido, comprobante.TipoContenido));
    }
}

/// <summary>
/// Paso común de las acciones del local sobre el pago: bloquea el pedido, lo valida ya bloqueado (así, si otro empleado o
/// el cliente llegaron antes, la segunda acción recibe su 409), lo cambia, vuelve a apartar los iPhones que se habían liberado,
/// lo audita y guarda.
/// </summary>
internal sealed class CambioDePago(
    IPedidoRepositorio pedidos,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    /// <summary>
    /// Por qué no se puede confirmar ni rechazar el comprobante que revisó el empleado, o null. Primero lo que falta en el
    /// pedido (400) y después el estado: solo vale el último comprobante, para no decidir sobre uno que nadie vio.
    /// </summary>
    public static Error? ErrorAlRevisar(PedidoDeTienda pedido, Guid? comprobanteId, Func<Error?>? otrosDatos = null)
    {
        if (comprobanteId is null)
        {
            return PedidosErrores.FaltaComprobante();
        }

        if (otrosDatos?.Invoke() is { } error)
        {
            return error;
        }

        if (pedido.EstadoDePago != EstadosDePago.Informado)
        {
            return PedidosErrores.SinPagoInformado();
        }

        return pedido.Comprobantes[^1].Id == comprobanteId ? null : PedidosErrores.ComprobanteViejo();
    }

    public async Task<Resultado<PedidoPanelDto>> EjecutarAsync(
        Guid pedidoId,
        string accion,
        Func<PedidoDeTienda, Error?> validar,
        Action<PedidoDeTienda, Guid?, DateTimeOffset> cambiar,
        CambioDeCampo? detalle,
        CancellationToken ct)
    {
        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var resultado = await pedidos.EjecutarEnTransaccionAsync(
            async token =>
            {
                await pedidos.BloquearPedidoAsync(pedidoId, token);
                var pedido = await pedidos.ObtenerPorIdAsync(pedidoId, token);
                if (pedido is null)
                {
                    return Resultado<PedidoDeTienda>.Falla(PedidosErrores.Inexistente());
                }

                if (validar(pedido) is { } error)
                {
                    return Resultado<PedidoDeTienda>.Falla(error);
                }

                var ahora = reloj.GetUtcNow();
                var anterior = pedido.EstadoDePago;
                cambiar(pedido, usuarioId, ahora);
                var cambios = new List<CambioDeCampo> { new("estado_de_pago", anterior, pedido.EstadoDePago) };

                // Los iPhones habían vuelto a la venta: si siguen ahí se apartan de nuevo. Si no, el pago vale igual (la plata
                // entró) y el pedido queda con un iPhone que falta.
                if (pedido.EstaActivo && pedido.LeFaltaApartar)
                {
                    cambios.AddRange(await ReservasDePedido.VolverAApartarAsync(pedidos, auditoria, pedido, usuarioId, ahora, token));
                }

                if (detalle is not null)
                {
                    cambios.Add(detalle);
                }

                auditoria.Agregar(RegistroAuditoria.Registrar(
                    pedido.LocalId, EntidadesAuditadas.Pedido, pedido.Id, accion, usuarioId, ahora, cambios));
                await pedidos.GuardarCambiosAsync(token);
                return Resultado<PedidoDeTienda>.Ok(pedido);
            },
            ct);
        if (!resultado.EsExitoso)
        {
            return Resultado<PedidoPanelDto>.Falla(resultado.Error!);
        }

        var cuenta = await cuentas.ObtenerPorIdAsync(resultado.Valor!.CuentaClienteId, ct);
        return Resultado<PedidoPanelDto>.Ok(PedidoPanelDto.Desde(resultado.Valor, cuenta));
    }
}
