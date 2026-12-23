using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Finanzas.Ventas;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.UnitTests.Finanzas;

/// <summary>ADR-0002, regla 9: la ganancia se calcula por renglón, con una sola cuenta para el resumen y para Ventas.</summary>
public class CuentaDeVentaTests
{
    private const string Reparacion = OrigenesDeMovimientoDeDinero.Reparacion;
    private const string Celular = OrigenesDeMovimientoDeDinero.VentaCelular;
    private const string Mostrador = OrigenesDeMovimientoDeDinero.Mostrador;
    private const string Web = OrigenesDeMovimientoDeDinero.PedidoWeb;

    private static readonly DateOnly Dia = new(2026, 12, 10);
    private static readonly DateTimeOffset Fecha = new(2026, 12, 10, 15, 0, 0, TimeSpan.FromHours(-3));

    private static VentaDelPeriodo Venta(string fuente, decimal monto, params LineaDeCosto[] costos) =>
        new(fuente, Fecha, monto, false, costos) { Detalle = new DetalleDeVenta(Guid.NewGuid(), null, "Venta", null) };

    /// <summary>Un renglón de una unidad: lo que costó (null = sin cargar) y su importe en la venta.</summary>
    private static LineaDeCosto Renglon(decimal? costo, decimal importe) => new(1, costo, importe);

    /// <summary>Un repuesto usado en una reparación: el cobro no se reparte, no tiene importe propio.</summary>
    private static LineaDeCosto Repuesto(int cantidad, decimal? costo) => new(cantidad, costo, null);

    public static TheoryData<string, VentaDelPeriodo, decimal, decimal, decimal, int, bool> Casos() => new()
    {
        // caso, venta, sin costo, costo, ganancia, renglones sin costo, se conoce algún costo
        { "todo con costo", Venta(Mostrador, 30_000m, new LineaDeCosto(3, 7_000m, 30_000m)), 0m, 21_000m, 9_000m, 0, true },
        { "funda sin costo y iPhone con costo", Venta(Mostrador, 870_000m, Renglon(null, 20_000m), Renglon(600_000m, 850_000m)), 20_000m, 600_000m, 250_000m, 1, true },
        { "todo sin costo", Venta(Mostrador, 35_000m, Renglon(null, 20_000m), Renglon(null, 15_000m)), 35_000m, 0m, 0m, 2, false },
        { "todo sin costo y cobrado de menos", Venta(Web, 30_000m, Renglon(null, 20_000m), Renglon(null, 15_000m)), 30_000m, 0m, 0m, 2, false },
        { "todo sin costo y cobrado de más", Venta(Web, 40_000m, Renglon(null, 20_000m), Renglon(null, 15_000m)), 40_000m, 0m, 0m, 2, false },
        { "cobrado de menos: el descuento sale de la ganancia", Venta(Web, 860_000m, Renglon(null, 25_000m), Renglon(600_000m, 850_000m)), 25_000m, 600_000m, 235_000m, 1, true },
        { "cobrado de más: el extra va a la ganancia", Venta(Web, 880_000m, Renglon(null, 25_000m), Renglon(600_000m, 850_000m)), 25_000m, 600_000m, 255_000m, 1, true },
        { "sin costo con tope en lo cobrado", Venta(Web, 20_000m, Renglon(null, 25_000m), Renglon(3_000m, 10_000m)), 20_000m, 3_000m, -3_000m, 1, true },
        { "costo cero cargado no es un faltante", Venta(Mostrador, 12_000m, Renglon(0m, 12_000m)), 0m, 0m, 12_000m, 0, true },
        { "costo cero y otro sin cargar", Venta(Mostrador, 17_000m, Renglon(0m, 12_000m), Renglon(null, 5_000m)), 5_000m, 0m, 12_000m, 1, true },
        { "reparación con repuestos", Venta(Reparacion, 60_000m, Repuesto(2, 1_500m), Repuesto(1, 10_000m)), 0m, 13_000m, 47_000m, 0, true },
        { "reparación sin repuestos", Venta(Reparacion, 20_000m), 0m, 0m, 20_000m, 0, true },
        { "reparación con un repuesto sin costo: va entera aparte", Venta(Reparacion, 60_000m, Repuesto(2, 1_500m), Repuesto(1, null)), 60_000m, 0m, 0m, 1, false },
        { "pedido web con el celular sin costo", Venta(Web, 900_000m, new LineaDeCosto(2, 9_000m, 50_000m), Renglon(null, 850_000m)), 850_000m, 18_000m, 32_000m, 1, true },
        { "pedido web con el accesorio sin costo", Venta(Web, 900_000m, new LineaDeCosto(2, null, 50_000m), Renglon(600_000m, 850_000m)), 50_000m, 600_000m, 250_000m, 1, true },
        { "venta de monto cero con costo", Venta(Web, 0m, Renglon(4_000m, 10_000m)), 0m, 4_000m, -4_000m, 0, true },
        { "venta de monto cero con parte sin costo", Venta(Web, 0m, Renglon(4_000m, 10_000m), Renglon(null, 5_000m)), 0m, 4_000m, -4_000m, 1, true },
        { "venta de monto cero sin ningún costo", Venta(Reparacion, 0m, Repuesto(1, null)), 0m, 0m, 0m, 1, false },
        { "se vendió perdiendo", Venta(Celular, 500_000m, Renglon(620_000.50m, 500_000m)), 0m, 620_000.50m, -120_000.50m, 0, true },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public void La_cuenta_de_una_venta(
        string caso, VentaDelPeriodo venta, decimal sinCosto, decimal costo, decimal ganancia, int renglones, bool seConoceAlgo)
    {
        var cuenta = CuentaDeVenta.De(venta);

        Assert.Equal(
            (caso, venta.Monto, sinCosto, costo, ganancia, renglones, seConoceAlgo),
            (caso, cuenta.Vendido, cuenta.SinCosto, cuenta.Costo, cuenta.Ganancia, cuenta.RenglonesSinCosto, cuenta.SeConoceAlgo));
        Assert.Equal(cuenta.Vendido - cuenta.SinCosto - cuenta.Costo, cuenta.Ganancia);
    }

    /// <summary>El resumen y Ventas dicen lo mismo de cada caso; las reparaciones están solo en el resumen.</summary>
    [Theory]
    [MemberData(nameof(Casos))]
    public void Las_dos_calculadoras_usan_la_misma_cuenta(
        string caso, VentaDelPeriodo venta, decimal sinCosto, decimal costo, decimal ganancia, int renglones, bool seConoceAlgo)
    {
        var resumen = CalculadoraDeResumenFinanciero.Calcular(
            Dia, Dia, new DatosDelResumen([venta, venta with { Anulada = true }], [], new HashSet<Guid>()), []);

        Assert.Equal((caso, venta.Monto, costo, ganancia, ganancia), (caso, resumen.Ventas.Total, resumen.CostoDeLoVendido.Total, resumen.GananciaBruta, resumen.GananciaNeta));
        Assert.Equal(new SinCostoDto(renglones, sinCosto), resumen.SinCosto);
        Assert.Equal(sinCosto, resumen.SinCostoPorFuente.Total);
        Assert.Equal(ganancia, Assert.Single(resumen.SerieDiaria).GananciaNeta);
        Assert.Equal(renglones, resumen.Advertencias.Sum(a => a.Cantidad));
        if (venta.Fuente == Reparacion)
        {
            Assert.Equal(sinCosto, resumen.SinCostoPorFuente.Reparaciones);
            return;
        }

        var periodo = CalculadoraDeVentas.DelPeriodo(Dia, Dia, "todas", [venta, venta with { Anulada = true }]);
        Assert.Equal((venta.Monto, costo, ganancia, 1), (periodo.Vendido, periodo.Costo, periodo.Ganancia, periodo.Cantidad));
        Assert.Equal(new VentasSinCostoDto(renglones > 0 ? 1 : 0, sinCosto), periodo.SinCosto);

        var dia = CalculadoraDeVentas.DelDia(Dia, "todas", [venta, venta with { Anulada = true }]);
        var delDia = Assert.Single(dia.Ventas);
        Assert.Equal((venta.Monto, ganancia, ganancia), (dia.Vendido, dia.Ganancia, delDia.GananciaDespues));
        Assert.Equal(
            (renglones > 0, sinCosto, seConoceAlgo ? costo : (decimal?)null, seConoceAlgo ? ganancia : (decimal?)null),
            (delDia.CostoFaltante, delDia.MontoSinCosto, delDia.Costo, delDia.Ganancia));
    }
}
