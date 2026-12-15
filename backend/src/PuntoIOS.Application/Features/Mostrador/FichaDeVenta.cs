using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Mostrador;

namespace PuntoIOS.Application.Features.Mostrador;

/// <summary>Arma las fichas de ventas con los nombres del personal y de los clientes.</summary>
internal static class FichaDeVenta
{
    public static async Task<VentaDeMostradorDto> ArmarAsync(
        VentaDeMostrador venta, IDirectorioDeUsuarios directorio, IClienteRepositorio clientes, CancellationToken ct) =>
        (await ArmarAsync([venta], directorio, clientes, ct))[0];

    public static async Task<IReadOnlyList<VentaDeMostradorDto>> ArmarAsync(
        IReadOnlyList<VentaDeMostrador> ventas, IDirectorioDeUsuarios directorio, IClienteRepositorio clientes, CancellationToken ct)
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

        return ventas.Select(v => VentaDeMostradorDto.Desde(v, usuarios, nombresClientes)).ToList();
    }
}
