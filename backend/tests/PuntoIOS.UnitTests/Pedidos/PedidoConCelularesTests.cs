using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.UnitTests.Celulares;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>Compra de iPhones: el pedido lleva celulares (copia del equipo y del precio) solos o junto con accesorios.</summary>
public class PedidoConCelularesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private static ItemDePedido Item(decimal precio = 25_000m, int cantidad = 2) =>
        ItemDePedido.Crear(Guid.NewGuid(), Guid.NewGuid(), "Funda de silicona MagSafe", "iPhone 15 · Lila", precio, cantidad);

    private static CelularDePedido Celular(decimal precio = 850_000m, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), "Apple", "iPhone 13", "128 GB", "Azul", null, precio);

    private static PedidoDeTienda Pedido(IReadOnlyList<ItemDePedido> items, IReadOnlyList<CelularDePedido>? celulares)
    {
        var cuenta = CuentaCliente.Crear("uid-ana", "ana@x.com", true, "Ana Firebase", Ahora);
        cuenta.ActualizarPerfil("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe", Ahora);
        return PedidoDeTienda.Crear(
            Guid.NewGuid(), 12, cuenta, TiposDeEntrega.Retiro, null, null, items, Ahora, 12, celulares: celulares);
    }

    [Fact]
    public void Un_pedido_solo_con_un_iphone_es_valido()
    {
        var iphone = Celular();

        var pedido = Pedido([], [iphone]);

        Assert.Empty(pedido.Items);
        Assert.Equal(iphone, Assert.Single(pedido.Celulares));
        Assert.Equal(850_000m, pedido.Total);
        Assert.Equal(1, pedido.CantidadDeUnidades);
    }

    [Fact]
    public void Mezcla_iphone_y_accesorios_y_suma_los_dos()
    {
        var pedido = Pedido([Item(25_000m, 2)], [Celular(850_000m), Celular(600_000.50m)]);

        Assert.Equal(1_500_000.50m, pedido.Total);
        Assert.Equal(4, pedido.CantidadDeUnidades);
    }

    [Fact]
    public void Un_pedido_sin_celulares_sigue_igual()
    {
        var pedido = Pedido([Item(25_000m, 2)], null);

        Assert.Empty(pedido.Celulares);
        Assert.Equal((50_000m, 2), (pedido.Total, pedido.CantidadDeUnidades));
    }

    [Fact]
    public void Sin_nada_repetido_o_con_mas_de_20_lineas_falla()
    {
        var id = Guid.NewGuid();
        var dieciocho = Enumerable.Range(0, 18).Select(_ => Item()).ToList();

        Assert.Throws<ArgumentException>(() => Pedido([], null));
        Assert.Throws<ArgumentException>(() => Pedido([], []));
        Assert.Throws<ArgumentException>(() => Pedido([], [Celular(id: id), Celular(id: id)]));
        Assert.Equal(38, Pedido(dieciocho, [Celular(), Celular()]).CantidadDeUnidades);
        Assert.Throws<ArgumentException>(() => Pedido([.. dieciocho, Item()], [Celular(), Celular()]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100.001)]
    public void El_precio_del_iphone_tiene_que_ser_valido(decimal precio)
    {
        Assert.Throws<ArgumentException>(() => Pedido([Item()], [Celular(precio)]));
    }

    [Fact]
    public void La_copia_toma_los_datos_y_el_precio_del_celular()
    {
        var celular = CelularEnVentaTests.Nuevo(precioVenta: 850_000m);
        var foto = Guid.NewGuid();

        var copia = CelularDePedido.Desde(celular, foto);

        Assert.Equal(new CelularDePedido(celular.Id, "Apple", "iPhone 13", "128 GB", "Azul", foto, 850_000m), copia);
        Assert.Throws<ArgumentException>(() => CelularDePedido.Desde(CelularEnVentaTests.Nuevo(precioVenta: null), foto));
    }

    [Fact]
    public void La_copia_no_tiene_imei_ni_costo()
    {
        string[] prohibidos = ["Imei", "Serie", "Costo", "Ganancia"];

        Assert.All(
            typeof(CelularDePedido).GetProperties(),
            p => Assert.DoesNotContain(prohibidos, x => p.Name.Contains(x, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Un_celular_en_el_carrito_es_de_una_cuenta()
    {
        var (cuenta, celular) = (Guid.NewGuid(), Guid.NewGuid());

        var linea = CelularDeCarrito.Crear(cuenta, celular, Ahora);

        Assert.NotEqual(Guid.Empty, linea.Id);
        Assert.Equal((cuenta, celular, Ahora), (linea.CuentaClienteId, linea.CelularId, linea.AgregadoEn));
        Assert.Equal(2, PedidoDeTienda.MaximoCelularesSinPagarPorCuenta);
    }
}
