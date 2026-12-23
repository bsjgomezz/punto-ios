using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Mostrador.Puertos;
using PuntoIOS.Domain.Mostrador;

namespace PuntoIOS.Application.Features.Mostrador;

/// <summary>
/// Arma las fichas de ventas ya guardadas, con los nombres del personal y de los clientes y la garantía de los celulares.
/// </summary>
internal static class FichaDeVenta
{
    public static async Task<VentaDeMostradorDto> ArmarAsync(
        VentaDeMostrador venta,
        IVentaDeMostradorRepositorio repositorio,
        IDirectorioDeUsuarios directorio,
        IClienteRepositorio clientes,
        CancellationToken ct) =>
        (await ArmarAsync([venta], repositorio, directorio, clientes, ct))[0];

    public static async Task<IReadOnlyList<VentaDeMostradorDto>> ArmarAsync(
        IReadOnlyList<VentaDeMostrador> ventas,
        IVentaDeMostradorRepositorio repositorio,
        IDirectorioDeUsuarios directorio,
        IClienteRepositorio clientes,
        CancellationToken ct)
    {
        var usuarioIds = ventas
            .SelectMany(v => new[] { v.UsuarioId, v.AnuladaPorUsuarioId })
            .Where(u => u is not null).Select(u => u!.Value).Distinct().ToList();
        var usuarios = usuarioIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await directorio.ObtenerNombresAsync(usuarioIds, ct);

        var clienteIds = ventas.Where(v => v.ClienteId is not null).Select(v => v.ClienteId!.Value).Distinct().ToList();
        var nombresClientes = clienteIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await clientes.ObtenerPorIdsAsync(clienteIds, ct)).ToDictionary(c => c.Id, c => $"{c.Nombre} {c.Apellido}".Trim());

        var conCelulares = ventas.Where(v => v.Celulares.Any()).Select(v => v.Id).ToList();
        var ventasDeCelulares = (conCelulares.Count == 0 ? [] : await repositorio.ListarVentasDeCelularesAsync(conCelulares, ct))
            .ToLookup(c => c.VentaMostradorId);

        return ventas
            .Select(v => VentaDeMostradorDto.Desde(v, ventasDeCelulares[v.Id].ToDictionary(c => c.CelularId), usuarios, nombresClientes))
            .ToList();
    }
}
