using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.UnitTests.Celulares;

namespace PuntoIOS.UnitTests.Mostrador;

public class VentaDeMostradorTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 15, 13, 0, 0, TimeSpan.Zero);

    private static ItemDeVentaDeMostrador Item(
        int cantidad = 1, decimal lista = 1_000m, decimal? precio = null, decimal? costo = null) =>
        ItemDeVentaDeMostrador.Crear(
            Guid.NewGuid(), Guid.NewGuid(), "Funda", "Única", "ACC-000001", "funda", cantidad, lista, precio ?? lista, costo);

    private static VentaDeMostrador Venta(params ItemDeVentaDeMostrador[] items) =>
        VentaDeMostrador.Registrar(Guid.NewGuid(), "V-000001", items, "efectivo", null, "  nota  ", Guid.NewGuid(), Ahora);

    [Fact]
    public void Registrar_calcula_total_unidades_y_descuento()
    {
        var venta = Venta(Item(2, 1_000m), Item(1, 5_000m, 4_500.50m));

        Assert.Equal((6_500.50m, 3, true), (venta.Total, venta.CantidadDeUnidades, venta.TieneDescuento));
        Assert.Equal(("registrada", "nota", Ahora), (venta.Estado, venta.Nota, venta.RegistradaEn));
        Assert.Equal("Venta V-000001", venta.MotivoDeMovimiento());
        Assert.Equal("Anulación de venta V-000001", venta.MotivoDeAnulacion());
    }

    [Fact]
    public void Cada_linea_guarda_la_copia_del_costo_al_vender_o_null_sin_costo()
    {
        var venta = Venta(Item(2, 1_000m, costo: 400.50m), Item(1, 5_000m));

        Assert.Equal([(decimal?)400.50m, null], venta.Items.Select(i => i.CostoUnitario).ToList());
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.001)]
    public void Rechaza_un_costo_invalido(double costo) =>
        Assert.Throws<ArgumentException>(() => Venta(Item(costo: (decimal)costo)));

    [Fact]
    public void El_numero_tiene_prefijo_y_seis_digitos() =>
        Assert.Equal("V-000045", VentaDeMostrador.NumeroGenerado(45));

    [Theory]
    [InlineData(0, 1_000, 1_000)]
    [InlineData(1_000, 1_000, 1_000.01)]
    [InlineData(1, 1_000, 0)]
    [InlineData(1, 1_000, 10.001)]
    public void Rechaza_cantidades_y_precios_invalidos(int cantidad, double lista, double precio) =>
        Assert.Throws<ArgumentException>(() => Venta(Item(cantidad, (decimal)lista, (decimal)precio)));

    [Fact]
    public void Rechaza_items_repetidos_vacios_metodo_y_nota_invalidos()
    {
        var item = Item();
        Assert.Throws<ArgumentException>(() => Venta(item, item));
        Assert.Throws<ArgumentException>(() => Venta());
        Assert.Throws<ArgumentException>(() =>
            VentaDeMostrador.Registrar(Guid.NewGuid(), "V-1", [Item()], "cheque", null, null, null, Ahora));
        Assert.Throws<ArgumentException>(() =>
            VentaDeMostrador.Registrar(Guid.NewGuid(), "V-1", [Item()], "efectivo", null, new string('x', 301), null, Ahora));
    }

    private static CelularEnVenta Celular() => CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);

    [Fact]
    public void Un_celular_va_en_su_renglon_sin_costo_ni_imei_y_suma_al_total()
    {
        var celular = Celular();
        var venta = Venta(Item(2, 1_000m), ItemDeVentaDeMostrador.DeCelular(celular, celular.PrecioVenta!.Value + 500m));

        Assert.Equal((celular.PrecioVenta.Value + 2_500m, 3, false), (venta.Total, venta.CantidadDeUnidades, venta.TieneDescuento));
        Assert.Single(venta.Accesorios);
        var renglon = Assert.Single(venta.Celulares);
        Assert.Equal(
            (celular.Id, (Guid?)null, (Guid?)null, 1, (decimal?)null),
            (renglon.CelularId!.Value, renglon.VarianteId, renglon.ProductoId, renglon.Cantidad, renglon.CostoUnitario));
        Assert.Equal(celular.NombreComercial, renglon.NombreCompleto);
        Assert.DoesNotContain(celular.Imei, renglon.ToString());
    }

    [Fact]
    public void Un_renglon_es_de_un_accesorio_o_de_un_celular_y_el_celular_va_una_vez_y_de_a_uno()
    {
        var celular = ItemDeVentaDeMostrador.DeCelular(Celular(), 1_000m);

        Assert.Throws<ArgumentException>(() => Venta(celular, celular));
        Assert.Throws<ArgumentException>(() => Venta(celular with { VarianteId = Guid.NewGuid() }));
        Assert.Throws<ArgumentException>(() => Venta(celular with { ProductoId = Guid.NewGuid() }));
        Assert.Throws<ArgumentException>(() => Venta(celular with { CelularId = null }));
        Assert.Throws<ArgumentException>(() => Venta(Item() with { ProductoId = null }));
        Assert.Throws<ArgumentException>(() => Venta(celular with { Cantidad = 2, Subtotal = 2_000m }));
        Assert.Throws<ArgumentException>(() => Venta(celular with { CostoUnitario = 1m }));
        Assert.Throws<ArgumentException>(() => Venta(celular with { PrecioUnitario = 0m, Subtotal = 0m }));
    }

    [Fact]
    public void Anular_una_sola_vez_con_motivo()
    {
        var venta = Venta(Item());
        var usuario = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => venta.Anular("no", usuario, Ahora));
        venta.Anular("  Se   arrepintió ", usuario, Ahora);

        Assert.True(venta.EstaAnulada);
        Assert.Equal(("Se arrepintió", usuario, (DateTimeOffset?)Ahora), (venta.MotivoAnulacion, venta.AnuladaPorUsuarioId, venta.AnuladaEn));
        Assert.Throws<InvalidOperationException>(() => venta.Anular("Otra vez", usuario, Ahora));
    }
}
