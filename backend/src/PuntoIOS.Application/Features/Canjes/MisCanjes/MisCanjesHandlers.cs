using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Canjes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.Application.Features.Canjes.MisCanjes;

/// <summary>"Mis canjes" (<c>GET /mi-cuenta/canjes</c>): las solicitudes de la cuenta, de la más nueva a la más vieja.</summary>
public sealed class ListarMisCanjesHandler(ICuentaClienteRepositorio cuentas, ICanjeRepositorio canjes, TimeProvider reloj)
{
    public async Task<Resultado<PagedResult<SolicitudDeCanjeResumenDto>>> HandleAsync(
        string uid, PageRequest pagina, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PagedResult<SolicitudDeCanjeResumenDto>>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var ahora = reloj.GetUtcNow();
        var resultado = await canjes.ListarDeLaCuentaAsync(cuenta.Id, pagina, ct);
        return Resultado<PagedResult<SolicitudDeCanjeResumenDto>>.Ok(new PagedResult<SolicitudDeCanjeResumenDto>(
            resultado.Items.Select(s => SolicitudDeCanjeResumenDto.Desde(s, ahora)).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount));
    }
}

/// <summary>
/// Una solicitud de la cuenta (<c>GET /mi-cuenta/canjes/{id}</c>), con el IMEI completo (es del cliente). 404
/// <c>canje_inexistente</c> si no existe o es ajena.
/// </summary>
public sealed class ObtenerMiCanjeHandler(ICuentaClienteRepositorio cuentas, ICanjeRepositorio canjes, TimeProvider reloj)
{
    public async Task<Resultado<SolicitudDeCanjeDto>> HandleAsync(string uid, Guid solicitudId, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<SolicitudDeCanjeDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var solicitud = await canjes.ObtenerDeLaCuentaAsync(solicitudId, cuenta.Id, ct);
        return solicitud is null
            ? Resultado<SolicitudDeCanjeDto>.Falla(CanjesErrores.Inexistente())
            : Resultado<SolicitudDeCanjeDto>.Ok(SolicitudDeCanjeDto.Desde(solicitud, reloj.GetUtcNow()));
    }
}

/// <summary>
/// Una imagen de una solicitud de la cuenta (<c>GET /mi-cuenta/canjes/{id}/imagenes/{imagenId}</c>). 404
/// <c>imagen_inexistente</c> uniforme: también si la solicitud no existe o es ajena, o si falta el archivo.
/// </summary>
public sealed class ObtenerImagenDeMiCanjeHandler(
    ICuentaClienteRepositorio cuentas, ICanjeRepositorio canjes, IAlmacenDeArchivos almacen)
{
    public async Task<Resultado<ArchivoDeImagenDeCanje>> HandleAsync(
        string uid, Guid solicitudId, Guid imagenId, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<ArchivoDeImagenDeCanje>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var solicitud = await canjes.ObtenerDeLaCuentaAsync(solicitudId, cuenta.Id, ct);
        var imagen = solicitud?.Imagenes.FirstOrDefault(i => i.Id == imagenId);
        if (imagen is null)
        {
            return Resultado<ArchivoDeImagenDeCanje>.Falla(CanjesErrores.ImagenNoEncontrada());
        }

        var contenido = await almacen.AbrirAsync(imagen.Ruta, ct);
        return contenido is null
            ? Resultado<ArchivoDeImagenDeCanje>.Falla(CanjesErrores.ImagenNoEncontrada())
            : Resultado<ArchivoDeImagenDeCanje>.Ok(new ArchivoDeImagenDeCanje(contenido, imagen.TipoContenido));
    }
}

/// <summary>
/// Respuesta del cliente a la oferta que vio: <c>Acepta</c> true acepta, false rechaza. <c>OfertaNumero</c>: el número de
/// la oferta que tenía en pantalla.
/// </summary>
public sealed record ResponderOfertaCommand(string Uid, Guid SolicitudId, int? OfertaNumero, bool Acepta);

/// <summary>
/// El cliente acepta o rechaza la oferta vigente (<c>POST /mi-cuenta/canjes/{id}/aceptar|rechazar</c>). Con la solicitud
/// bloqueada <c>FOR UPDATE</c>, en orden: 404 <c>canje_inexistente</c>; 409 <c>transicion_invalida</c> (no está cotizada),
/// <c>oferta_desactualizada</c> (sin número o no es la vigente) y, solo al aceptar, <c>plazo_finalizado</c> (rechazar se
/// permite con el plazo finalizado). Audita <c>oferta_aceptada</c> / <c>oferta_rechazada</c> y avisa a quienes gestionan
/// canjes (<c>canje_respondido</c>).
/// </summary>
public sealed class ResponderOfertaDeCanjeHandler(
    ICuentaClienteRepositorio cuentas,
    ICanjeRepositorio canjes,
    IAuditoriaRepositorio auditoria,
    NotificadorDeCanjes notificador,
    TimeProvider reloj)
{
    public async Task<Resultado<SolicitudDeCanjeDto>> HandleAsync(ResponderOfertaCommand comando, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(comando.Uid, ct);
        if (cuenta is null)
        {
            return Resultado<SolicitudDeCanjeDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var cuentaId = cuenta.Id;
        return await canjes.EjecutarEnTransaccionAsync(async token =>
        {
            await canjes.BloquearSolicitudAsync(comando.SolicitudId, token);
            var solicitud = await canjes.ObtenerDeLaCuentaAsync(comando.SolicitudId, cuentaId, token);
            if (solicitud is null)
            {
                return Resultado<SolicitudDeCanjeDto>.Falla(CanjesErrores.Inexistente());
            }

            if (solicitud.Estado != EstadosDeCanje.Cotizada)
            {
                return Resultado<SolicitudDeCanjeDto>.Falla(MisCanjesErrores.Cambio());
            }

            if (comando.OfertaNumero is not { } numero || solicitud.OfertaVigente?.Numero != numero)
            {
                return Resultado<SolicitudDeCanjeDto>.Falla(CanjesErrores.Desactualizada());
            }

            var ahora = reloj.GetUtcNow();
            if (comando.Acepta && solicitud.PlazoFinalizado(ahora))
            {
                return Resultado<SolicitudDeCanjeDto>.Falla(CanjesErrores.Plazo());
            }

            var anterior = solicitud.Estado;
            if (comando.Acepta)
            {
                solicitud.Aceptar(numero, ahora);
            }
            else
            {
                solicitud.Rechazar(numero, ahora);
            }

            auditoria.Agregar(RegistroAuditoria.Registrar(
                solicitud.LocalId,
                EntidadesAuditadas.Canje,
                solicitud.Id,
                comando.Acepta ? AccionesAuditadas.OfertaAceptada : AccionesAuditadas.OfertaRechazada,
                null,
                ahora,
                [
                    new CambioDeCampo("oferta", null, numero.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    new CambioDeCampo("estado", anterior, solicitud.Estado),
                ]));
            await notificador.RespondidaAsync(solicitud, ahora, token);
            await canjes.GuardarCambiosAsync(token);
            return Resultado<SolicitudDeCanjeDto>.Ok(SolicitudDeCanjeDto.Desde(solicitud, ahora));
        }, ct);
    }
}

/// <summary>
/// El cliente cancela su solicitud (<c>POST /mi-cuenta/canjes/{id}/cancelar</c>), solo si está nueva o cotizada (si no, 409
/// <c>transicion_invalida</c>). Con la solicitud bloqueada <c>FOR UPDATE</c>; audita <c>cancelado</c> y avisa a quienes
/// gestionan canjes (<c>canje_respondido</c>). Las imágenes se borran: ya no hacen falta y muestran datos del equipo.
/// </summary>
public sealed class CancelarMiCanjeHandler(
    ICuentaClienteRepositorio cuentas,
    ICanjeRepositorio canjes,
    IAlmacenDeArchivos almacen,
    IAuditoriaRepositorio auditoria,
    NotificadorDeCanjes notificador,
    TimeProvider reloj)
{
    public async Task<Resultado<SolicitudDeCanjeDto>> HandleAsync(string uid, Guid solicitudId, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<SolicitudDeCanjeDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var cuentaId = cuenta.Id;
        IReadOnlyList<string> imagenes = [];
        var resultado = await canjes.EjecutarEnTransaccionAsync(async token =>
        {
            await canjes.BloquearSolicitudAsync(solicitudId, token);
            var solicitud = await canjes.ObtenerDeLaCuentaAsync(solicitudId, cuentaId, token);
            if (solicitud is null)
            {
                return Resultado<SolicitudDeCanjeDto>.Falla(CanjesErrores.Inexistente());
            }

            if (solicitud.Estado is not (EstadosDeCanje.Nueva or EstadosDeCanje.Cotizada))
            {
                return Resultado<SolicitudDeCanjeDto>.Falla(MisCanjesErrores.Cambio());
            }

            var ahora = reloj.GetUtcNow();
            var anterior = solicitud.Estado;
            imagenes = solicitud.Cancelar(ahora);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                solicitud.LocalId,
                EntidadesAuditadas.Canje,
                solicitud.Id,
                AccionesAuditadas.Cancelado,
                null,
                ahora,
                [new CambioDeCampo("estado", anterior, solicitud.Estado)]));
            await notificador.RespondidaAsync(solicitud, ahora, token);
            await canjes.GuardarCambiosAsync(token);
            return Resultado<SolicitudDeCanjeDto>.Ok(SolicitudDeCanjeDto.Desde(solicitud, ahora));
        }, ct);

        // Recién con la cancelación confirmada. Ya no depende del pedido: si el cliente cierra la página, se borran igual.
        foreach (var ruta in imagenes)
        {
            try
            {
                await almacen.EliminarAsync(ruta, CancellationToken.None);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // El canje ya quedó cancelado y sin imágenes: un archivo trabado no es un error para el cliente.
            }
        }

        return resultado;
    }
}

internal static class MisCanjesErrores
{
    /// <summary>409 <c>transicion_invalida</c> cuando la solicitud cambió de estado mientras el cliente la miraba.</summary>
    public static Error Cambio() =>
        CanjesErrores.Transicion("Esta solicitud cambió mientras tanto. Actualizala y probá de nuevo.");
}
