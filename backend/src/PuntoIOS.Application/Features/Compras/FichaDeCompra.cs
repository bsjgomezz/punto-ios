using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Compras;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Compras;

/// <summary>
/// Arma la ficha de una compra con el nombre actual del proveedor, los nombres del personal y el nombre de la cuenta
/// "Pagada con" (la del egreso "Mercadería" del libro de dinero, S31; null si la compra no tiene pago registrado).
/// </summary>
internal static class FichaDeCompra
{
    public static async Task<CompraDto> ArmarAsync(
        CompraAProveedor compra,
        IProveedorRepositorio proveedores,
        IDirectorioDeUsuarios directorio,
        IFinanzasRepositorio finanzas,
        CancellationToken ct)
    {
        var proveedor = (await proveedores.ObtenerPorIdsAsync([compra.ProveedorId], ct)).FirstOrDefault();
        var usuarioIds = new[] { compra.UsuarioId, compra.AnuladaPorUsuarioId }
            .Where(u => u is not null).Select(u => u!.Value).Distinct().ToList();
        var nombres = usuarioIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await directorio.ObtenerNombresAsync(usuarioIds, ct);
        var pago = await finanzas.ObtenerMovimientoAsync(
            OrigenesDeMovimientoDeDinero.Compra, compra.Id, TiposDeMovimientoDeDinero.Egreso, ct);
        var cuentaPago = pago is null ? null : await finanzas.ObtenerCuentaPorIdAsync(pago.CuentaId, ct);
        return CompraDto.Desde(compra, proveedor?.Nombre ?? string.Empty, nombres, cuentaPago?.Nombre);
    }
}
