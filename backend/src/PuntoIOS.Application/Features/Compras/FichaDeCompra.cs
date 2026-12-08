using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Compras;

namespace PuntoIOS.Application.Features.Compras;

/// <summary>Arma la ficha de una compra con el nombre actual del proveedor y los nombres del personal.</summary>
internal static class FichaDeCompra
{
    public static async Task<CompraDto> ArmarAsync(
        CompraAProveedor compra, IProveedorRepositorio proveedores, IDirectorioDeUsuarios directorio, CancellationToken ct)
    {
        var proveedor = (await proveedores.ObtenerPorIdsAsync([compra.ProveedorId], ct)).FirstOrDefault();
        var usuarioIds = new[] { compra.UsuarioId, compra.AnuladaPorUsuarioId }
            .Where(u => u is not null).Select(u => u!.Value).Distinct().ToList();
        var nombres = usuarioIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await directorio.ObtenerNombresAsync(usuarioIds, ct);
        return CompraDto.Desde(compra, proveedor?.Nombre ?? string.Empty, nombres);
    }
}
