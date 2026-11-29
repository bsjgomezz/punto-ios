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
/// borrador, disponible u oculto: vendido, reservado o archivado responden 409 <c>celular_no_editable</c>. Corre con el
/// celular bloqueado, así no se cruza con un cambio de estado simultáneo.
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

        if (!celular.EsEditable)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.NoEditable(celular.Estado));
        }

        if (CelularValidacion.Validar(comando.Datos, comando.ActualizarImei, comando.Imei) is { } error)
        {
            return Resultado<CelularDto>.Falla(error);
        }

        if (comando.ActualizarImei
            && Dispositivo.NormalizarImei(comando.Imei) is { } imei
            && imei != celular.Imei
            && await celulares.ObtenerNoArchivadoPorImeiAsync(imei, celular.Id, ct) is { } otro)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.ImeiDuplicado(otro));
        }

        var cambios = celular.Actualizar(comando.Datos.ADominio(), comando.ActualizarImei, comando.Imei);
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

        return Resultado<CelularDto>.Ok(CelularDto.Desde(celular, await celulares.ListarFotosAsync(celular.Id, ct)));
    }
}
