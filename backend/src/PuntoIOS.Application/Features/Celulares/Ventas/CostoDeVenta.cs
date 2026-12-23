using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.Ventas;

/// <summary>
/// Costo que se copia en la venta de un celular, a mano, en el mostrador, al entregar un pedido de la tienda o al recalcular la ganancia de una
/// venta que quedó sin costo: la única regla, para que la ganancia signifique lo mismo en todas.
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
