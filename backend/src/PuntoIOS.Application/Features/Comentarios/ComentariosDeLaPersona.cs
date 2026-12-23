using System.Globalization;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Comentarios.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Comentarios;

namespace PuntoIOS.Application.Features.Comentarios;

/// <summary>Quién comenta: de quién son las compras, su ficha (si tiene), cómo aparece su nombre y por dónde vino.</summary>
internal sealed record Comentarista(DuenoDeCompras Dueno, Guid? ClienteId, string NombrePublico, string Canal);

/// <summary>Lo que se escribe, ya revisado.</summary>
internal sealed record ComentarioRevisado(int Estrellas, string Texto);

/// <summary>
/// Lo común a comentar desde la cuenta y desde el seguimiento: qué se puede comentar, qué se comentó y publicar uno. Así las
/// reglas, los errores y los datos expuestos son los mismos por los dos lados.
/// </summary>
public sealed class ComentariosDeLaPersona(
    IComentarioRepositorio comentarios,
    IAuditoriaRepositorio auditoria,
    NotificadorDeComentarios notificador,
    ILocalActual local,
    TimeProvider reloj)
{
    /// <summary>Compras de cada tipo que se ofrecen para comentar: las más nuevas.</summary>
    public const int MaximoPorTipo = 200;

    public const string CanalCuenta = "cuenta";
    public const string CanalPortal = "portal";

    internal async Task<MisComentariosDto> ConsultarAsync(Comentarista persona, CancellationToken ct)
    {
        var paraComentar = await comentarios.ListarParaComentarAsync(persona.Dueno, MaximoPorTipo, ct);
        var hechos = await comentarios.ListarHechosAsync(persona.Dueno, ct);
        return new MisComentariosDto(
            persona.NombrePublico,
            paraComentar.Select(CompraParaComentarDto.Desde).ToList(),
            hechos.Select(MiComentarioDto.Desde).ToList());
    }

    /// <summary>Estrellas y texto, sin mirar nada de la base: no dice nada sobre la compra.</summary>
    internal static Resultado<ComentarioRevisado> Revisar(decimal? estrellas, string? texto)
    {
        if (!ComentarioDeCliente.EstrellasSonValidas(estrellas))
        {
            return Resultado<ComentarioRevisado>.Falla(ErroresDeComentario.Estrellas);
        }

        var limpio = TextoDeComentario.Limpiar(texto);
        if (!TextoDeComentario.EsValido(limpio))
        {
            return Resultado<ComentarioRevisado>.Falla(ErroresDeComentario.Texto);
        }

        return TextoDeComentario.TieneEnlace(limpio)
            ? Resultado<ComentarioRevisado>.Falla(ErroresDeComentario.Enlaces)
            : Resultado<ComentarioRevisado>.Ok(new ComentarioRevisado((int)estrellas!.Value, limpio));
    }

    /// <summary>
    /// Publica el comentario, lo audita y avisa. La compra se busca solo entre las de la persona: 404 igual para todo lo
    /// demás. "Ya comentado" se responde recién cuando se sabe que es suya. Si llegan dos a la vez, pasa uno solo: lo frena el
    /// índice único.
    /// </summary>
    internal async Task<Resultado<MiComentarioDto>> ComentarAsync(
        Comentarista persona, string? tipo, string? id, ComentarioRevisado revisado, CancellationToken ct)
    {
        var compra = tipo is not null && TiposDeCompra.Todos.Contains(tipo) && Guid.TryParse(id, out var compraId)
            ? await comentarios.BuscarCompraAsync(persona.Dueno, tipo, compraId, ct)
            : null;
        if (compra is null)
        {
            return Resultado<MiComentarioDto>.Falla(ErroresDeComentario.Compra);
        }

        if (await comentarios.TieneComentarioAsync(compra.Tipo, compra.Id, ct))
        {
            return Resultado<MiComentarioDto>.Falla(ErroresDeComentario.Repetido);
        }

        var ahora = reloj.GetUtcNow();
        var fechas = await comentarios.FechasDeLaPersonaAsync(persona.Dueno, ahora - ComentarioDeCliente.VentanaDelMaximo, ct);
        if (fechas.Count >= ComentarioDeCliente.MaximoPorPersona)
        {
            var seLibera = fechas[ComentarioDeCliente.MaximoPorPersona - 1] + ComentarioDeCliente.VentanaDelMaximo;
            return Resultado<MiComentarioDto>.Falla(ErroresDeComentario.Demasiados(seLibera - ahora));
        }

        var comentario = ComentarioDeCliente.Crear(
            local.LocalId,
            compra,
            persona.Dueno.CuentaId,
            persona.ClienteId,
            persona.NombrePublico,
            revisado.Estrellas,
            revisado.Texto,
            ahora);
        comentarios.Agregar(comentario);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Comentario,
            comentario.Id,
            AccionesAuditadas.Creado,
            null,
            ahora,
            [
                new CambioDeCampo("canal", null, persona.Canal),
                new CambioDeCampo("compra", null, $"{compra.Tipo} {compra.Id}"),
                new CambioDeCampo("estrellas", null, comentario.Estrellas.ToString(CultureInfo.InvariantCulture)),
            ]));
        await notificador.ComentarioNuevoAsync(comentario, ct);

        try
        {
            await comentarios.GuardarCambiosAsync(ct);
        }
        catch (ConflictoDeComentarioException)
        {
            return Resultado<MiComentarioDto>.Falla(ErroresDeComentario.Repetido);
        }

        return Resultado<MiComentarioDto>.Ok(MiComentarioDto.Desde(comentario));
    }
}
