using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Celulares;

/// <summary>
/// Compra de iPhones (dominio): un pedido de la tienda reserva el celular a su nombre, lo libera solo si es suyo y lo vende
/// al entregarse, sin reserva con seña.
/// </summary>
public class CelularReservadoPorPedidoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Pedido = Guid.NewGuid();
    private static readonly Guid OtroPedido = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();

    private static CelularEnVenta Reservado(Guid pedidoId)
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        celular.ReservarParaPedido(pedidoId);
        return celular;
    }

    private static VentaDeCelular Vender(
        CelularEnVenta celular,
        Guid pedidoId,
        decimal precio = 850_000m,
        string metodo = MetodosDePago.Efectivo,
        string garantia = "30_dias",
        decimal? costo = 620_000m) =>
        VentaDeCelular.VenderPorPedido(celular, pedidoId, null, precio, metodo, garantia, costo, Gestor, Ahora);

    [Fact]
    public void Reservar_para_un_pedido_exige_disponible_con_precio_y_lo_deja_a_su_nombre()
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);

        celular.ReservarParaPedido(Pedido);

        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)Pedido), (celular.Estado, celular.ReservadoPorPedidoId));
        Assert.False(celular.EsEditable);
        Assert.Throws<InvalidOperationException>(() => celular.ReservarParaPedido(OtroPedido));
        Assert.Equal(Pedido, celular.ReservadoPorPedidoId);
    }

    [Theory]
    [InlineData(EstadosDeCelular.Borrador)]
    [InlineData(EstadosDeCelular.Oculto)]
    [InlineData(EstadosDeCelular.Archivado)]
    public void Reservar_para_un_pedido_falla_si_no_esta_disponible(string estado)
    {
        var celular = CelularEnVentaTests.EnEstado(estado);

        Assert.Throws<InvalidOperationException>(() => celular.ReservarParaPedido(Pedido));
        Assert.Equal((estado, (Guid?)null), (celular.Estado, celular.ReservadoPorPedidoId));
    }

    [Fact]
    public void Liberar_solo_si_lo_reservo_ese_pedido()
    {
        var celular = Reservado(Pedido);

        Assert.False(celular.LiberarDePedido(OtroPedido, volverALaTienda: true));
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)Pedido), (celular.Estado, celular.ReservadoPorPedidoId));

        Assert.True(celular.LiberarDePedido(Pedido, volverALaTienda: false));
        Assert.Equal((EstadosDeCelular.Oculto, (Guid?)null), (celular.Estado, celular.ReservadoPorPedidoId));
    }

    [Fact]
    public void Liberar_hacia_la_tienda_lo_deja_disponible()
    {
        var celular = Reservado(Pedido);

        Assert.True(celular.LiberarDePedido(Pedido, volverALaTienda: true));
        Assert.Equal((EstadosDeCelular.Disponible, (Guid?)null), (celular.Estado, celular.ReservadoPorPedidoId));

        // Una segunda liberación del mismo pedido no toca nada, aunque después lo haya reservado otro.
        Assert.False(celular.LiberarDePedido(Pedido, volverALaTienda: false));
        celular.ReservarParaPedido(OtroPedido);
        Assert.False(celular.LiberarDePedido(Pedido, volverALaTienda: false));
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)OtroPedido), (celular.Estado, celular.ReservadoPorPedidoId));
    }

    [Fact]
    public void Un_pedido_no_libera_un_celular_reservado_con_sena()
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        ReservaDeCelular.Crear(celular, Guid.NewGuid(), 90_000m, MetodosDePago.Efectivo, Ahora.AddHours(72), null, Gestor, Ahora);

        Assert.False(celular.LiberarDePedido(Pedido, volverALaTienda: true));
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)null), (celular.Estado, celular.ReservadoPorPedidoId));
    }

    [Fact]
    public void Vender_por_pedido_copia_garantia_costo_y_ganancia_y_el_celular_queda_vendido()
    {
        var celular = Reservado(Pedido);

        var venta = Vender(celular, Pedido);

        Assert.Equal((850_000m, 0m, 850_000m, 230_000m), (venta.PrecioFinal, venta.SenaAplicada, venta.Saldo, venta.GananciaSnapshot));
        Assert.Equal(((Guid?)Pedido, (Guid?)null, 30), (venta.PedidoId, venta.ReservaId, venta.GarantiaDias));
        Assert.Equal((EstadosDeCelular.Vendido, (Guid?)null), (celular.Estado, celular.ReservadoPorPedidoId));
        Assert.Equal((celular.Id, celular.LocalId, (Guid?)null), (venta.CelularId, venta.LocalId, venta.ClienteId));
        Assert.Equal((MetodosDePago.Efectivo, "30_dias", (decimal?)620_000m), (venta.MetodoPagoSaldo, venta.Garantia, venta.CostoTotalSnapshot));
        Assert.Equal(new DateOnly(2027, 1, 21), venta.GarantiaVenceEn);
        Assert.Equal((Ahora, (Guid?)Gestor), (venta.VendidaEn, venta.VendidaPorUsuarioId));
    }

    [Fact]
    public void Vender_por_pedido_sin_costo_cargado_no_inventa_ganancia()
    {
        var venta = Vender(Reservado(Pedido), Pedido, garantia: OpcionesDeGarantia.SinGarantia, costo: null);

        Assert.Null(venta.CostoTotalSnapshot);
        Assert.Null(venta.GananciaSnapshot);
        Assert.Null(venta.GarantiaDias);
        Assert.Null(venta.GarantiaVenceEn);
    }

    [Fact]
    public void Vender_por_pedido_falla_si_lo_reservo_otro_pedido()
    {
        var celular = Reservado(OtroPedido);

        Assert.Throws<InvalidOperationException>(() => Vender(celular, Pedido));
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)OtroPedido), (celular.Estado, celular.ReservadoPorPedidoId));

        Assert.Throws<InvalidOperationException>(
            () => Vender(CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible), Pedido));
    }

    [Fact]
    public void Vender_por_pedido_valida_precio_metodo_y_garantia_sin_tocar_el_celular()
    {
        var celular = Reservado(Pedido);

        Assert.Throws<ArgumentException>(() => Vender(celular, Pedido, precio: 0m));
        Assert.Throws<ArgumentException>(() => Vender(celular, Pedido, metodo: "trueque"));
        Assert.Throws<ArgumentException>(() => Vender(celular, Pedido, garantia: "eterna"));
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)Pedido), (celular.Estado, celular.ReservadoPorPedidoId));
    }

    [Fact]
    public void Vender_a_mano_un_reservado_por_pedido_falla()
    {
        var celular = Reservado(Pedido);

        Assert.Throws<InvalidOperationException>(() => VentaDeCelular.Vender(
            celular, null, null, 850_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, null, Gestor, Ahora));
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)Pedido), (celular.Estado, celular.ReservadoPorPedidoId));
    }

    [Theory]
    [InlineData("Apple", "iPhone 13", "128 GB", "Azul", "iPhone 13 128 GB Azul")]
    [InlineData("APPLE", "iPhone 13", "128 GB", null, "iPhone 13 128 GB")]
    [InlineData("Samsung", "Galaxy S23", "256 GB", null, "Samsung Galaxy S23 256 GB")]
    [InlineData("Samsung", "samsung Galaxy S23", "256 GB", null, "samsung Galaxy S23 256 GB")]
    public void Nombre_comercial_omite_apple_y_la_marca_repetida(
        string marca, string modelo, string almacenamiento, string? color, string esperado)
    {
        var datos = new DatosDeCelular(
            marca, modelo, almacenamiento, color, EstadosFisicos.Excelente, null, null, [], null, 850_000m);

        var celular = CelularEnVenta.Registrar(Guid.NewGuid(), datos, CelularEnVentaTests.Imei, null, Ahora);

        Assert.Equal(esperado, celular.NombreComercial);
    }
}
