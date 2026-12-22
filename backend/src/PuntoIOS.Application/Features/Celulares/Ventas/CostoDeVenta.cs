using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.Ventas;

/// <summary>
/// Costo que se copia en la venta de un celular, a mano o al entregar un pedido de la tienda: la única regla, para que la
/// ganancia signifique lo mismo en las dos.
/// </summary>
internal static class CostoDeVenta
{
    /// <summary>
    /// Compra + gastos de este momento, con el celular ya bloqueado. Null si el costo de compra no está cargado, aunque
    /// tenga gastos: no se inventa una ganancia.
    /// </summary>
    public static async Task<decimal?> CalcularAsync(ICelularRepositorio celulares, CelularEnVenta celular, CancellationToken ct) =>
        celular.CostoCompra is null
            ? null
            : RentabilidadDeCelular.Calcular(
                celular.CostoCompra, (await celulares.ListarGastosAsync(celular.Id, ct)).Select(g => g.Monto), null).CostoTotal;
}
