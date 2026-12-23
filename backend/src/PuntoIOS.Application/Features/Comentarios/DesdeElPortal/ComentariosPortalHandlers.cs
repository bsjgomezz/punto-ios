using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Comentarios.Puertos;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Portal.Puertos;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Comentarios;

namespace PuntoIOS.Application.Features.Comentarios.DesdeElPortal;

/// <summary>
/// La persona detrás de un código de seguimiento, con los mismos controles que <see cref="ConsultarPortalHandler"/> y en el
/// mismo orden: cupo e IP bloqueada (429) → formato y existencia (404 uniforme, suma al bloqueo) → cupo del código (429).
/// Comparte los cupos con el portal. Solo sus reparaciones.
/// </summary>
public sealed class ComentaristaDelPortal(
    IControlDeIntentosDelPortal control,
    IBitacoraDelPortal bitacora,
    IClienteRepositorio clientes,
    IComentarioRepositorio comentarios)
{
    /// <summary>Control de la IP, antes que nada. Null si puede seguir.</summary>
    internal Error? Admitir(string ip)
    {
        var admision = control.AdmitirConsulta(Ip(ip));
        return admision.Permitida ? null : Rechazo(ip, admision);
    }

    internal async Task<Resultado<Comentarista>> ArmarAsync(string? codigo, string ip, CancellationToken ct)
    {
        var normalizado = codigo is { Length: <= ConsultarPortalHandler.LargoMaximoDelTexto } texto
            ? CodigoSeguimiento.Normalizar(texto)
            : null;
        if (normalizado is null || !CodigoSeguimiento.EsValido(normalizado))
        {
            return Invalido(ip, MotivoDeRechazo.Formato);
        }

        var huella = CodigoSeguimiento.Huella(normalizado);
        var ficha = await clientes.ObtenerPorHuellaDeCodigoAsync(huella, ct);
        if (ficha is null)
        {
            return Invalido(ip, MotivoDeRechazo.Inexistente);
        }

        var cupoDelCodigo = control.AdmitirConsultaDeCodigo(huella);
        if (!cupoDelCodigo.Permitida)
        {
            return Resultado<Comentarista>.Falla(Rechazo(ip, cupoDelCodigo));
        }

        bitacora.ConsultaValida(Ip(ip), huella[..ConsultarPortalHandler.CaracteresDeHuellaEnBitacora]);
        return Resultado<Comentarista>.Ok(new Comentarista(
            new DuenoDeCompras(null, await comentarios.FichasDeLaPersonaAsync(ficha.Id, ct), SoloReparaciones: true),
            ficha.Id,
            NombrePublico.Desde(ficha.Nombre, ficha.Apellido),
            ComentariosDeLaPersona.CanalPortal));
    }

    private Resultado<Comentarista> Invalido(string ip, MotivoDeRechazo motivo)
    {
        control.RegistrarCodigoInvalido(Ip(ip));
        bitacora.ConsultaRechazada(Ip(ip), motivo);
        return Resultado<Comentarista>.Falla(ConsultarPortalHandler.ErrorCodigoInvalido);
    }

    private Error Rechazo(string ip, DecisionDelControl decision)
    {
        bitacora.ConsultaRechazada(Ip(ip), decision.Motivo ?? MotivoDeRechazo.Cupo);
        return ConsultarPortalHandler.ErrorDemasiadosIntentos(decision);
    }

    private static string Ip(string ip) => string.IsNullOrWhiteSpace(ip) ? ConsultarPortalHandler.IpDesconocida : ip;
}

/// <summary><c>POST /portal/comentarios/consulta</c>: la misma forma que desde la cuenta, solo con reparaciones.</summary>
public sealed class ConsultarComentariosPortalHandler(ComentaristaDelPortal comentarista, ComentariosDeLaPersona comentarios)
{
    public async Task<Resultado<MisComentariosDto>> HandleAsync(ConsultarPortalCommand comando, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comentarista.Admitir(comando.Ip) is { } rechazo)
        {
            return Resultado<MisComentariosDto>.Falla(rechazo);
        }

        var persona = await comentarista.ArmarAsync(comando.Codigo, comando.Ip, ct);
        return persona.EsExitoso
            ? Resultado<MisComentariosDto>.Ok(await comentarios.ConsultarAsync(persona.Valor!, ct))
            : Resultado<MisComentariosDto>.Falla(persona.Error!);
    }
}

/// <summary><c>Id</c>: el de la reparación. <c>Ip</c>: como en <see cref="ConsultarPortalCommand"/>.</summary>
public sealed record ComentarDesdePortalCommand(string? Codigo, string? Id, decimal? Estrellas, string? Texto, string Ip);

/// <summary>
/// <c>POST /portal/comentarios</c>. Como la respuesta al presupuesto, los datos se revisan después del cupo de la IP y antes
/// de mirar el código. Errores: los del portal más <see cref="ErroresDeComentario"/>.
/// </summary>
public sealed class ComentarDesdePortalHandler(ComentaristaDelPortal comentarista, ComentariosDeLaPersona comentarios)
{
    public async Task<Resultado<MiComentarioDto>> HandleAsync(ComentarDesdePortalCommand comando, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comentarista.Admitir(comando.Ip) is { } rechazo)
        {
            return Resultado<MiComentarioDto>.Falla(rechazo);
        }

        var revisado = ComentariosDeLaPersona.Revisar(comando.Estrellas, comando.Texto);
        if (!revisado.EsExitoso)
        {
            return Resultado<MiComentarioDto>.Falla(revisado.Error!);
        }

        var persona = await comentarista.ArmarAsync(comando.Codigo, comando.Ip, ct);
        return persona.EsExitoso
            ? await comentarios.ComentarAsync(persona.Valor!, TiposDeCompra.Reparacion, comando.Id, revisado.Valor!, ct)
            : Resultado<MiComentarioDto>.Falla(persona.Error!);
    }
}
