using PuntoIOS.Application.Features.Finanzas.Puertos;

namespace PuntoIOS.Application.Features.Finanzas.Resumen;

/// <summary>
/// La cuenta de una venta (ADR-0002, regla 9): cuánto se cobró, cuánto de eso queda aparte por no tener el costo cargado
/// (<paramref name="SinCosto"/>) y el costo del resto. Es la única definición de ganancia: la usan el resumen y Ventas.
/// </summary>
/// <param name="RenglonesSinCosto">Cuántos renglones (o repuestos de una reparación) no tienen el costo cargado.</param>
/// <param name="SeConoceAlgo">Falso si la venta entera quedó aparte: no se puede decir nada de su costo ni de su ganancia.</param>
public sealed record CuentaDeVenta(decimal Vendido, decimal SinCosto, decimal Costo, int RenglonesSinCosto, bool SeConoceAlgo)
{
    /// <summary>Lo que dejó la parte con costo conocido; puede ser negativo.</summary>
    public decimal Ganancia => Vendido - SinCosto - Costo;

    /// <summary>
    /// Un renglón sin costo (null; cero sí es un costo) queda aparte por su importe y el resto de la venta da ganancia. La
    /// diferencia entre lo cobrado y la suma de los renglones (un descuento o un extra) queda del lado de la ganancia, y lo
    /// apartado nunca pasa de lo cobrado. La venta va entera aparte si no se conoce el costo de ningún renglón o si el que
    /// falta no tiene importe propio (una reparación: el cobro no se reparte por repuesto).
    /// </summary>
    public static CuentaDeVenta De(VentaDelPeriodo venta)
    {
        ArgumentNullException.ThrowIfNull(venta);
        var faltantes = venta.Costos.Where(c => c.CostoUnitario is null).ToList();
        if (faltantes.Count > 0 && (faltantes.Count == venta.Costos.Count || faltantes.Any(c => c.Importe is null)))
        {
            return new CuentaDeVenta(venta.Monto, venta.Monto, 0m, faltantes.Count, SeConoceAlgo: false);
        }

        return new CuentaDeVenta(
            venta.Monto,
            Math.Min(faltantes.Sum(c => c.Importe!.Value), venta.Monto),
            venta.Costos.Sum(c => (c.CostoUnitario ?? 0m) * c.Cantidad),
            faltantes.Count,
            SeConoceAlgo: true);
    }
}
