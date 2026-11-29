using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.Celulares.RevelarImei;

/// <summary>Devuelve el IMEI completo del celular y deja registrado quién lo vio y cuándo.</summary>
public sealed class RevelarImeiCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ImeiCelularDto>> HandleAsync(Guid celularId, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(celularId, ct);
        if (celular is null)
        {
            return Resultado<ImeiCelularDto>.Falla(CelularValidacion.Inexistente());
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Celular,
            celular.Id,
            AccionesAuditadas.ImeiConsultado,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow()));
        await celulares.GuardarCambiosAsync(ct);

        return Resultado<ImeiCelularDto>.Ok(new ImeiCelularDto(celular.Imei));
    }
}
