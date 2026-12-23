using System.Globalization;
using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Canjes.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.Application.Features.Canjes.Panel;

/// <summary>
/// Filtros especiales de <c>estado</c> en el listado del panel: <c>activas</c> (nueva, cotizada, aceptada y rechazada) y
/// <c>plazo_finalizado</c> (cotizadas cuyo plazo ya pasó).
/// </summary>
public static class FiltrosDeEstadoDeCanje
{
    public const string Activas = "activas";
    public const string PlazoFinalizado = "plazo_finalizado";
}

public sealed record ListarCanjesQuery(string? Estado, string? Buscar, PageRequest Pagina);

/// <summary>
/// Solicitudes de canje del panel (<c>GET /canjes</c>): primero las nuevas (la más vieja primero), después el resto por
/// última actualización. <c>estado</c>: vacío = todas; <c>activas</c>; <c>plazo_finalizado</c>; o un estado; otro valor →
/// 400 <c>estado_invalido</c>. <c>q</c>: número, nombre, teléfono o IMEI, sin distinguir tildes.
/// </summary>
public sealed class ListarCanjesHandler(ICanjeRepositorio canjes, TimeProvider reloj)
{
    public async Task<Resultado<PagedResult<SolicitudDeCanjePanelResumenDto>>> HandleAsync(
        ListarCanjesQuery consulta, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        string[]? estados = null;
        var soloPlazoFinalizado = false;
        if (!string.IsNullOrWhiteSpace(consulta.Estado))
        {
            var estado = consulta.Estado.Trim();
            if (estado == FiltrosDeEstadoDeCanje.Activas)
            {
                estados = [EstadosDeCanje.Nueva, EstadosDeCanje.Cotizada, EstadosDeCanje.Aceptada, EstadosDeCanje.Rechazada];
            }
            else if (estado == FiltrosDeEstadoDeCanje.PlazoFinalizado)
            {
                estados = [EstadosDeCanje.Cotizada];
                soloPlazoFinalizado = true;
            }
            else if (EstadosDeCanje.Catalogo.ContainsKey(estado))
            {
                estados = [estado];
            }
            else
            {
                return Resultado<PagedResult<SolicitudDeCanjePanelResumenDto>>.Falla(CanjesErrores.Estado());
            }
        }

        var ahora = reloj.GetUtcNow();
        var texto = string.IsNullOrWhiteSpace(consulta.Buscar) ? null : consulta.Buscar.Trim();
        var filtro = new FiltroDeCanjes(estados, soloPlazoFinalizado, SolicitudDeCanje.Hoy(ahora), texto);
        var resultado = await canjes.ListarAsync(filtro, consulta.Pagina, ct);
        return Resultado<PagedResult<SolicitudDeCanjePanelResumenDto>>.Ok(new PagedResult<SolicitudDeCanjePanelResumenDto>(
            resultado.Items.Select(s => SolicitudDeCanjePanelResumenDto.Desde(s, ahora)).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount));
    }
}

/// <summary>Ficha del panel (<c>GET /canjes/{id}</c>), con el IMEI completo. 404 <c>canje_inexistente</c>.</summary>
public sealed class ObtenerCanjeHandler(ICanjeRepositorio canjes, TimeProvider reloj)
{
    public async Task<Resultado<SolicitudDeCanjePanelDto>> HandleAsync(Guid id, CancellationToken ct)
    {
        var solicitud = await canjes.ObtenerPorIdAsync(id, ct);
        return solicitud is null
            ? Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.Inexistente())
            : Resultado<SolicitudDeCanjePanelDto>.Ok(SolicitudDeCanjePanelDto.Desde(solicitud, reloj.GetUtcNow()));
    }
}

/// <summary>
/// Una imagen de la solicitud para el panel (<c>GET /canjes/{id}/imagenes/{imagenId}</c>). 404 <c>imagen_inexistente</c>
/// uniforme: también si la solicitud no existe, si la imagen es de otra o si falta el archivo.
/// </summary>
public sealed class ObtenerImagenDeCanjeHandler(ICanjeRepositorio canjes, IAlmacenDeArchivos almacen)
{
    public async Task<Resultado<ArchivoDeImagenDeCanje>> HandleAsync(Guid solicitudId, Guid imagenId, CancellationToken ct)
    {
        var solicitud = await canjes.ObtenerPorIdAsync(solicitudId, ct);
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

/// <summary>Oferta del local: monto en pesos, nota opcional y plazo <c>yyyy-MM-dd</c> (día de Argentina, inclusive).</summary>
public sealed record OfertarCanjeCommand(Guid SolicitudId, decimal? Monto, string? Nota, string? PlazoHasta);

/// <summary>
/// El local manda una oferta (<c>POST /canjes/{id}/ofertas</c>), desde nueva, cotizada o rechazada; la solicitud queda
/// cotizada y las ofertas anteriores, como historial. 403 <c>precio_no_permitido</c> sin precios.definir; 400 <c>monto_invalido</c> / <c>nota_invalida</c> /
/// <c>plazo_invalido</c> (se validan antes de tocar la base); con la solicitud bloqueada <c>FOR UPDATE</c>: 404
/// <c>canje_inexistente</c> y 409 <c>transicion_invalida</c> (aceptada, cerrada o cancelada). Audita
/// <c>oferta_enviada</c>.
/// </summary>
public sealed class OfertarCanjeHandler(
    ICanjeRepositorio canjes,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<SolicitudDeCanjePanelDto>> HandleAsync(OfertarCanjeCommand comando, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (!ReglaDePrecios.PuedeDefinir(usuarioActual))
        {
            return Resultado<SolicitudDeCanjePanelDto>.Falla(ReglaDePrecios.NoPermitido());
        }

        if (comando.Monto is not { } monto || !SolicitudDeCanje.MontoEsValido(monto))
        {
            return Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.Monto());
        }

        var nota = string.IsNullOrWhiteSpace(comando.Nota) ? null : comando.Nota.Trim();
        if (nota is { Length: > SolicitudDeCanje.LargoMaximoNota })
        {
            return Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.Nota());
        }

        var ahora = reloj.GetUtcNow();
        if (!DateOnly.TryParseExact(
                comando.PlazoHasta?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var plazo)
            || !SolicitudDeCanje.PlazoEsValido(plazo, ahora))
        {
            return Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.PlazoDeLaOferta());
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        return await canjes.EjecutarEnTransaccionAsync(async token =>
        {
            await canjes.BloquearSolicitudAsync(comando.SolicitudId, token);
            var solicitud = await canjes.ObtenerPorIdAsync(comando.SolicitudId, token);
            if (solicitud is null)
            {
                return Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.Inexistente());
            }

            if (solicitud.Estado is not (EstadosDeCanje.Nueva or EstadosDeCanje.Cotizada or EstadosDeCanje.Rechazada))
            {
                return Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.Transicion(
                    $"No se puede mandar una oferta a una solicitud {EstadosDeCanje.Nombre(solicitud.Estado).ToLowerInvariant()}."));
            }

            var anterior = solicitud.Estado;
            solicitud.Ofertar(monto, nota, plazo, usuarioId, ahora);
            var oferta = solicitud.OfertaVigente!;
            auditoria.Agregar(RegistroAuditoria.Registrar(
                solicitud.LocalId,
                EntidadesAuditadas.Canje,
                solicitud.Id,
                AccionesAuditadas.OfertaEnviada,
                usuarioId,
                ahora,
                [
                    new CambioDeCampo("oferta", null, oferta.Numero.ToString(CultureInfo.InvariantCulture)),
                    new CambioDeCampo("monto", null, oferta.Monto.ToString("F2", CultureInfo.InvariantCulture)),
                    new CambioDeCampo("plazo", null, oferta.PlazoHasta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                    new CambioDeCampo("estado", anterior, solicitud.Estado),
                ]));
            await canjes.GuardarCambiosAsync(token);
            return Resultado<SolicitudDeCanjePanelDto>.Ok(SolicitudDeCanjePanelDto.Desde(solicitud, ahora));
        }, ct);
    }
}

/// <summary>Cierre a mano: <c>Motivo</c> <c>concretada</c> o <c>sin_acuerdo</c> y nota opcional.</summary>
public sealed record CerrarCanjeCommand(Guid SolicitudId, string? Motivo, string? Nota);

/// <summary>
/// El local cierra la solicitud (<c>POST /canjes/{id}/cerrar</c>) desde cualquier estado no final (nueva, cotizada,
/// aceptada o rechazada). 400 <c>motivo_invalido</c> / <c>nota_invalida</c>; con la solicitud bloqueada
/// <c>FOR UPDATE</c>: 404 <c>canje_inexistente</c> y 409 <c>transicion_invalida</c> (ya cerrada o cancelada). Audita
/// <c>cerrado</c> con el motivo.
/// </summary>
public sealed class CerrarCanjeHandler(
    ICanjeRepositorio canjes,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<SolicitudDeCanjePanelDto>> HandleAsync(CerrarCanjeCommand comando, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var motivo = comando.Motivo?.Trim();
        if (motivo is null || !MotivosDeCierre.Catalogo.ContainsKey(motivo))
        {
            return Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.Motivo());
        }

        var nota = string.IsNullOrWhiteSpace(comando.Nota) ? null : comando.Nota.Trim();
        if (nota is { Length: > SolicitudDeCanje.LargoMaximoNota })
        {
            return Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.Nota());
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        return await canjes.EjecutarEnTransaccionAsync(async token =>
        {
            await canjes.BloquearSolicitudAsync(comando.SolicitudId, token);
            var solicitud = await canjes.ObtenerPorIdAsync(comando.SolicitudId, token);
            if (solicitud is null)
            {
                return Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.Inexistente());
            }

            if (EstadosDeCanje.EsFinal(solicitud.Estado))
            {
                return Resultado<SolicitudDeCanjePanelDto>.Falla(CanjesErrores.Transicion(
                    $"Una solicitud {EstadosDeCanje.Nombre(solicitud.Estado).ToLowerInvariant()} no se puede cerrar."));
            }

            var ahora = reloj.GetUtcNow();
            var anterior = solicitud.Estado;
            solicitud.Cerrar(motivo, nota, usuarioId, ahora);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                solicitud.LocalId,
                EntidadesAuditadas.Canje,
                solicitud.Id,
                AccionesAuditadas.Cerrado,
                usuarioId,
                ahora,
                [
                    new CambioDeCampo("estado", anterior, solicitud.Estado),
                    new CambioDeCampo("motivo", null, motivo),
                ]));
            await canjes.GuardarCambiosAsync(token);
            return Resultado<SolicitudDeCanjePanelDto>.Ok(SolicitudDeCanjePanelDto.Desde(solicitud, ahora));
        }, ct);
    }
}
