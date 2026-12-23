using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Celulares;

/// <summary>
/// Un celular vendido dentro de una venta de mostrador (dominio): solo disponible y con precio; al anular queda oculto con sus
/// datos y se puede volver a vender, y la venta anulada ya no admite cambios.
/// </summary>
public class CelularVendidoEnMostradorTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Mostrador = Guid.NewGuid();

    private static VentaDeCelular Vender(
        CelularEnVenta celular, decimal precio = 850_000m, string metodo = MetodosDePago.Efectivo, string garantia = "30_dias",
        decimal? costo = 620_000m) =>
        VentaDeCelular.VenderEnMostrador(celular, Mostrador, null, precio, metodo, garantia, costo, null, Ahora);

    [Fact]
    public void Vende_uno_disponible_con_su_garantia_costo_y_ganancia()
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);

        var venta = Vender(celular);

        Assert.Equal(EstadosDeCelular.Vendido, celular.Estado);
        Assert.Equal(
            ((Guid?)Mostrador, (Guid?)null, (Guid?)null, 850_000m, 0m, 850_000m),
            (venta.VentaMostradorId, venta.PedidoId, venta.ReservaId, venta.PrecioFinal, venta.SenaAplicada, venta.Saldo));
        Assert.Equal(
            (new DateOnly(2027, 1, 21), (decimal?)620_000m, (decimal?)230_000m, false),
            (venta.GarantiaVenceEn!.Value, venta.CostoTotalSnapshot, venta.GananciaSnapshot, venta.EstaAnulada));
    }

    [Theory]
    [InlineData(EstadosDeCelular.Borrador)]
    [InlineData(EstadosDeCelular.Oculto)]
    [InlineData(EstadosDeCelular.Archivado)]
    public void No_vende_uno_que_no_esta_disponible(string estado)
    {
        var celular = CelularEnVentaTests.EnEstado(estado);

        Assert.Throws<InvalidOperationException>(() => Vender(celular));
        Assert.Equal(estado, celular.Estado);
    }

    [Fact]
    public void No_vende_uno_reservado_por_un_pedido()
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        celular.ReservarParaPedido(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => Vender(celular));
        Assert.Equal(EstadosDeCelular.Reservado, celular.Estado);
    }

    [Fact]
    public void Valida_precio_metodo_y_garantia_sin_tocar_el_celular()
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);

        Assert.Throws<ArgumentException>(() => Vender(celular, precio: 0m));
        Assert.Throws<ArgumentException>(() => Vender(celular, metodo: "trueque"));
        Assert.Throws<ArgumentException>(() => Vender(celular, garantia: "eterna"));
        Assert.Equal(EstadosDeCelular.Disponible, celular.Estado);
    }

    [Fact]
    public void Anular_lo_deja_oculto_con_su_precio_y_se_puede_volver_a_vender()
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        var precio = celular.PrecioVenta;
        var venta = Vender(celular, costo: null);

        venta.Anular(celular, Ahora.AddHours(1));

        Assert.Equal((EstadosDeCelular.Oculto, precio), (celular.Estado, celular.PrecioVenta));
        Assert.Equal(((DateTimeOffset?)Ahora.AddHours(1), true), (venta.AnuladaEn, venta.EstaAnulada));
        Assert.Throws<InvalidOperationException>(() => venta.Anular(celular, Ahora.AddHours(2)));
        Assert.Throws<InvalidOperationException>(() => venta.CompletarCosto(1m));

        celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        Assert.False(Vender(celular).EstaAnulada);
        // La venta vieja no puede tocar al celular que ahora vendió otra.
        Assert.Throws<InvalidOperationException>(() => venta.Anular(celular, Ahora.AddHours(3)));
        Assert.Equal(EstadosDeCelular.Vendido, celular.Estado);
    }

    [Fact]
    public void Solo_se_anula_la_del_mostrador_y_con_su_celular()
    {
        var aMano = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        var ventaAMano = VentaDeCelular.Vender(
            aMano, null, null, 850_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, null, null, Ahora);
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        var venta = Vender(celular);

        Assert.Throws<InvalidOperationException>(() => ventaAMano.Anular(aMano, Ahora));
        Assert.Throws<InvalidOperationException>(() => venta.Anular(aMano, Ahora));
        Assert.Equal((EstadosDeCelular.Vendido, EstadosDeCelular.Vendido), (aMano.Estado, celular.Estado));
    }
}
