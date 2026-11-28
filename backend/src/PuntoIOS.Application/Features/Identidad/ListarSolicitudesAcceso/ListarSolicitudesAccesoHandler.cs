using PuntoIOS.Application.Features.Identidad.Puertos;

namespace PuntoIOS.Application.Features.Identidad.ListarSolicitudesAcceso;

/// <summary>
/// Cuentas de Firebase que intentaron ingresar y todavía no están registradas: las más recientes primero, como
/// mucho <see cref="Maximo"/>. Las que ya tienen un usuario con ese email no se muestran.
/// </summary>
public sealed class ListarSolicitudesAccesoHandler(ISolicitudAccesoRepositorio solicitudes)
{
    public const int Maximo = 100;

    public async Task<IReadOnlyList<SolicitudAccesoDto>> HandleAsync(CancellationToken ct) =>
        (await solicitudes.ListarPendientesAsync(Maximo, ct)).Select(SolicitudAccesoDto.Desde).ToList();
}
