using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.Application.Features.Celulares.ActualizarCelular;

/// <param name="ActualizarImei">
/// Falso: el IMEI queda como está (la interfaz no lo conoce completo). Verdadero: se reemplaza por <paramref name="Imei"/>,
/// que sigue siendo obligatorio.
/// </param>
public sealed record ActualizarCelularCommand(Guid CelularId, DatosCelularPedido Datos, bool ActualizarImei, string? Imei);

/// <summary>
/// Edita la ficha (reemplazo total de los datos) y registra qué cambió; el IMEI queda enmascarado en el historial. Solo en
/// borrador, disponible u oculto: vendido, reservado o archivado responden 409 <c>celular_no_editable</c> (y 409
/// <c>reservado_por_pedido</c> si lo reservó un pedido de la tienda). Incluye el precio de venta,
/// que no se puede borrar si está publicado (409 <c>precio_obligatorio</c>) y que solo cambia quien tiene precios.definir (403
/// <c>precio_no_permitido</c>). El costo de compra NO es parte de la ficha: se
/// cambia con su propio caso de uso (<see cref="Costos.CambiarCostoCompraHandler"/>), así quien edita sin el permiso de
/// costos nunca lo pisa. Corre con el celular bloqueado, así no se cruza con un cambio de estado simultáneo.
/// </summary>
public sealed class ActualizarCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<CelularDto>> HandleAsync(ActualizarCelularCommand comando, CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(comando.CelularId, token => ActualizarAsync(comando, token), ct);

    private async Task<Resultado<CelularDto>> ActualizarAsync(ActualizarCelularCommand comando, CancellationToken ct)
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

        if (!celular.EsEditable)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.NoEditable(celular.Estado));
        }

        if (CelularValidacion.Validar(comando.Datos, comando.ActualizarImei, comando.Imei) is { } error)
        {
            return Resultado<CelularDto>.Falla(error);
        }

        // Sin precios.definir, no mandar el precio es dejarlo como está: nunca lo borra.
        var datos = comando.Datos;
        if (!ReglaDePrecios.PuedeDefinir(usuarioActual))
        {
            if (ReglaDePrecios.Exigir(usuarioActual, datos.PrecioVenta, celular.PrecioVenta) is { } sinPermiso)
            {
                return Resultado<CelularDto>.Falla(sinPermiso);
            }

            datos = datos with { PrecioVenta = celular.PrecioVenta };
        }

        if (datos.PrecioVenta is null && EstadosDeCelular.ExigePrecio(celular.Estado))
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.PrecioObligatorio(celular.Estado));
        }

        if (comando.ActualizarImei
            && Dispositivo.NormalizarImei(comando.Imei) is { } imei
            && imei != celular.Imei
            && await celulares.ObtenerEnStockPorImeiAsync(imei, celular.Id, ct) is { } otro)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.ImeiDuplicado(otro));
        }

        var cambios = celular.Actualizar(datos.ADominio(), comando.ActualizarImei, comando.Imei);
        if (cambios.Count > 0)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Celular,
                celular.Id,
                AccionesAuditadas.Editado,
                usuarioActual.GetCurrentUser()?.UsuarioId,
                reloj.GetUtcNow(),
                cambios));
            await celulares.GuardarCambiosAsync(ct);
        }

        return Resultado<CelularDto>.Ok(
            await FichaDeCelular.ArmarAsync(celulares, celular, await celulares.ListarFotosAsync(celular.Id, ct), usuarioActual, ct));
    }
}
