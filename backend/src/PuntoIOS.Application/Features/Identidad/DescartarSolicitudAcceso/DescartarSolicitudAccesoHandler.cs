using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Identidad.Puertos;

namespace PuntoIOS.Application.Features.Identidad.DescartarSolicitudAcceso;

public sealed record DescartarSolicitudAccesoCommand(Guid SolicitudId);

/// <summary>
/// Borra una solicitud de acceso que el administrador no quiere habilitar. No bloquea a esa cuenta: si vuelve a
/// intentar ingresar, la solicitud se registra de nuevo.
/// </summary>
public sealed class DescartarSolicitudAccesoHandler(ISolicitudAccesoRepositorio solicitudes)
{
    /// <returns>El id de la solicitud descartada.</returns>
    public async Task<Resultado<Guid>> HandleAsync(DescartarSolicitudAccesoCommand comando, CancellationToken ct)
    {
        var solicitud = await solicitudes.ObtenerPorIdAsync(comando.SolicitudId, ct);
        if (solicitud is null)
        {
            return Resultado<Guid>.Falla(TipoError.NoEncontrado, "solicitud_inexistente", "La solicitud no existe.");
        }

        solicitudes.Eliminar(solicitud);
        await solicitudes.GuardarCambiosAsync(ct);
        return Resultado<Guid>.Ok(solicitud.Id);
    }
}
