using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos.MisPedidos;

/// <summary>
/// El cliente sube el comprobante de la transferencia (<c>POST /mi-cuenta/pedidos/{id}/comprobante</c>): JPG, PNG, WebP o
/// PDF, reconocido por su contenido, hasta 10 MB (400 <c>comprobante_invalido</c> / <c>comprobante_muy_grande</c>). Con el
/// pedido bloqueado <c>FOR UPDATE</c>, en orden: 404 <c>pedido_inexistente</c>; 409 <c>transferencia_no_disponible</c>,
/// <c>pedido_vencido</c>, <c>demasiados_comprobantes</c> y <c>pago_no_admite_comprobante</c>. Si todo está bien el pago
/// queda informado (el pedido ya no vence), lo audita (<c>pago_informado</c>) y avisa a quienes tienen pedidos.gestionar.
/// </summary>
public sealed class InformarPagoHandler(
    ICuentaClienteRepositorio cuentas,
    IPedidoRepositorio pedidos,
    IAlmacenDeArchivos almacen,
    IAuditoriaRepositorio auditoria,
    NotificadorDePedidos notificador,
    ILocalActual local,
    TimeProvider reloj)
{
    public async Task<Resultado<PedidoDto>> HandleAsync(
        string uid, Guid pedidoId, Stream contenido, long tamano, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PedidoDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        if (tamano > PedidoDeTienda.TamanoMaximoComprobanteBytes)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.ComprobanteGrande());
        }

        // Se lee entero antes de bloquear el pedido, para validar el tamaño y el formato reales.
        using var archivo = new MemoryStream();
        await contenido.CopyToAsync(archivo, ct);
        if (archivo.Length > PedidoDeTienda.TamanoMaximoComprobanteBytes)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.ComprobanteGrande());
        }

        var cabecera = archivo.GetBuffer().AsSpan(0, (int)Math.Min(archivo.Length, FormatoDeComprobante.BytesNecesarios));
        if (FormatoDeComprobante.Detectar(cabecera) is not { } formato)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.ComprobanteNoValido());
        }

        var cuentaId = cuenta.Id;
        return await pedidos.EjecutarEnTransaccionAsync(
            token => InformarAsync(cuentaId, pedidoId, archivo, formato.TipoContenido, formato.Extension, token), ct);
    }

    private async Task<Resultado<PedidoDto>> InformarAsync(
        Guid cuentaId, Guid pedidoId, MemoryStream archivo, string tipoContenido, string extension, CancellationToken ct)
    {
        await pedidos.BloquearPedidoAsync(pedidoId, ct);
        var pedido = await pedidos.ObtenerDeLaCuentaAsync(pedidoId, cuentaId, ct);
        if (pedido is null)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.Inexistente());
        }

        var datosDelLocal = (await pedidos.ObtenerLocalAsync(local.LocalId, ct))?.DatosParaTransferir;
        if (datosDelLocal is null)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.SinTransferencia());
        }

        // La hora se toma con el pedido ya bloqueado: esperar el turno también cuenta para el plazo.
        var ahora = reloj.GetUtcNow();
        if (pedido.Vencido(ahora))
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.Vencido());
        }

        if (pedido.Comprobantes.Count >= PedidoDeTienda.MaximoComprobantes)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.MuchosComprobantes());
        }

        if (!pedido.AdmiteComprobante(ahora))
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.NoAdmiteComprobante());
        }

        var comprobante = ComprobanteDePago.Registrar(pedido.Id, extension, tipoContenido, archivo.Length, ahora);
        return await almacen.BorrarSiFallaAsync([comprobante.Ruta], async () =>
        {
            archivo.Position = 0;
            await almacen.GuardarAsync(comprobante.Ruta, archivo, ct);

            var (estadoAnterior, formaAnterior) = (pedido.EstadoDePago, pedido.FormaDePago);
            pedido.InformarPago(comprobante, ahora);
            var cambios = new List<CambioDeCampo> { new("estado_de_pago", estadoAnterior, pedido.EstadoDePago) };
            if (pedido.FormaDePago != formaAnterior)
            {
                cambios.Add(new CambioDeCampo("forma_de_pago", formaAnterior, pedido.FormaDePago));
            }

            auditoria.Agregar(RegistroAuditoria.Registrar(
                pedido.LocalId, EntidadesAuditadas.Pedido, pedido.Id, AccionesAuditadas.PagoInformado, null, ahora, cambios));
            await notificador.PagoInformadoAsync(pedido, ahora, ct);
            await pedidos.GuardarCambiosAsync(ct);
            return Resultado<PedidoDto>.Ok(PedidoDto.Desde(pedido, datosDelLocal, ahora));
        });
    }
}

/// <summary>
/// Un comprobante de un pedido de la cuenta (<c>GET /mi-cuenta/pedidos/{id}/comprobantes/{comprobanteId}</c>). 404
/// <c>comprobante_inexistente</c> uniforme: también si el pedido no existe o es ajeno, o si falta el archivo.
/// </summary>
public sealed class ObtenerMiComprobanteHandler(
    ICuentaClienteRepositorio cuentas, IPedidoRepositorio pedidos, IAlmacenDeArchivos almacen)
{
    public async Task<Resultado<ArchivoDeComprobante>> HandleAsync(
        string uid, Guid pedidoId, Guid comprobanteId, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<ArchivoDeComprobante>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var pedido = await pedidos.ObtenerDeLaCuentaAsync(pedidoId, cuenta.Id, ct);
        var comprobante = pedido?.Comprobantes.FirstOrDefault(c => c.Id == comprobanteId);
        if (comprobante is null || await almacen.AbrirAsync(comprobante.Ruta, ct) is not { } contenido)
        {
            return Resultado<ArchivoDeComprobante>.Falla(PedidosErrores.ComprobanteNoEncontrado());
        }

        return Resultado<ArchivoDeComprobante>.Ok(new ArchivoDeComprobante(contenido, comprobante.TipoContenido));
    }
}
