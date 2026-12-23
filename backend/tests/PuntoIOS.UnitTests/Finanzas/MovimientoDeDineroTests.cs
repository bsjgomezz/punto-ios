using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Finanzas;

public class MovimientoDeDineroTests
{
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid CuentaId = Guid.NewGuid();
    private static readonly DateTimeOffset Ahora = new(2026, 12, 18, 15, 0, 0, TimeSpan.Zero);

    private static MovimientoDeDinero Crear(
        decimal monto = 1500m,
        string tipo = TiposDeMovimientoDeDinero.Ingreso,
        string origen = OrigenesDeMovimientoDeDinero.Mostrador,
        Guid? origenId = null,
        Guid? cuentaId = null,
        string categoria = CategoriasDeMovimientoDeDinero.VentaMostrador,
        string? descripcion = "Venta mostrador V-000001") =>
        MovimientoDeDinero.Crear(
            LocalId, cuentaId ?? CuentaId, Ahora, tipo, categoria, monto, origen, origenId ?? Guid.NewGuid(), descripcion, null, Ahora);

    [Fact]
    public void Crea_un_ingreso_valido_con_sus_datos()
    {
        var origenId = Guid.NewGuid();
        var movimiento = Crear(origenId: origenId, descripcion: "  Venta mostrador V-000001  ");

        Assert.NotEqual(Guid.Empty, movimiento.Id);
        Assert.Equal(LocalId, movimiento.LocalId);
        Assert.Equal(CuentaId, movimiento.CuentaId);
        Assert.Equal(1500m, movimiento.Monto);
        Assert.Equal(TiposDeMovimientoDeDinero.Ingreso, movimiento.Tipo);
        Assert.Equal(OrigenesDeMovimientoDeDinero.Mostrador, movimiento.Origen);
        Assert.Equal(origenId, movimiento.OrigenId);
        Assert.Equal("Venta mostrador V-000001", movimiento.Descripcion);
        Assert.Equal(Ahora, movimiento.Fecha);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-0.01)]
    [InlineData(10.001)]
    public void El_monto_tiene_que_ser_mayor_a_cero_y_con_hasta_dos_decimales(decimal monto) =>
        Assert.Throws<ArgumentException>(() => Crear(monto: monto));

    [Fact]
    public void El_signo_lo_da_el_tipo()
    {
        Assert.Equal(250.50m, Crear(monto: 250.50m, tipo: TiposDeMovimientoDeDinero.Ingreso).EfectoSobreSaldo);
        Assert.Equal(-250.50m, Crear(monto: 250.50m, tipo: TiposDeMovimientoDeDinero.Egreso).EfectoSobreSaldo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("cobro")]
    [InlineData("INGRESO")]
    public void Rechaza_tipos_que_no_existen(string tipo) =>
        Assert.Throws<ArgumentException>(() => Crear(tipo: tipo));

    [Theory]
    [InlineData("")]
    [InlineData("venta")]
    [InlineData("Mostrador")]
    public void Rechaza_origenes_que_no_existen(string origen) =>
        Assert.Throws<ArgumentException>(() => Crear(origen: origen));

    [Fact]
    public void Exige_cuenta_origen_y_categoria()
    {
        Assert.Throws<ArgumentException>(() => Crear(cuentaId: Guid.Empty));
        Assert.Throws<ArgumentException>(() => Crear(origenId: Guid.Empty));
        Assert.Throws<ArgumentException>(() => Crear(categoria: " "));
        Assert.Throws<ArgumentException>(() => Crear(categoria: new string('x', 61)));
        Assert.Throws<ArgumentException>(() => Crear(descripcion: new string('x', 301)));
    }

    [Fact]
    public void Los_catalogos_de_tipos_y_origenes_son_los_del_plan()
    {
        Assert.Equal(["ingreso", "egreso", "transferencia", "ajuste_cierre"], TiposDeMovimientoDeDinero.Todos);
        Assert.Equal(
            ["reparacion", "sena", "venta_celular", "mostrador", "pedido_web", "compra", "gasto", "retiro", "transferencia", "cierre",
             "efectivo_inicial", "compra_celular", "arreglo_celular"],
            OrigenesDeMovimientoDeDinero.Todos);
    }

    [Theory]
    [InlineData(MetodosDePago.Efectivo, CuentasDeDineroPorDefecto.Efectivo)]
    [InlineData(MetodosDePago.TransferenciaBancaria, CuentasDeDineroPorDefecto.Banco)]
    [InlineData(MetodosDePago.TarjetaDebito, CuentasDeDineroPorDefecto.Banco)]
    [InlineData(MetodosDePago.TarjetaCredito, CuentasDeDineroPorDefecto.Banco)]
    [InlineData(MetodosDePago.MercadoPago, CuentasDeDineroPorDefecto.MercadoPago)]
    public void Mapa_por_defecto_de_metodo_a_cuenta(string metodo, string cuenta) =>
        Assert.Equal(cuenta, CuentasDeDineroPorDefecto.CuentaPorMetodo[metodo]);

    [Fact]
    public void Todo_metodo_de_pago_tiene_cuenta_y_toda_cuenta_del_mapa_existe()
    {
        Assert.Equal(MetodosDePago.Catalogo.Keys.Order(), CuentasDeDineroPorDefecto.CuentaPorMetodo.Keys.Order());
        Assert.All(CuentasDeDineroPorDefecto.CuentaPorMetodo.Values, c => Assert.True(CuentasDeDineroPorDefecto.Cuentas.ContainsKey(c)));
        Assert.Equal(["efectivo"], CuentasDeDineroPorDefecto.Cuentas.Where(c => c.Value.EsEfectivo).Select(c => c.Key));
        Assert.Contains(MetodosDePago.MercadoPago, MetodosDePago.Catalogo.Keys);
    }

    [Fact]
    public void Cuenta_de_dinero_normaliza_el_codigo_y_valida_el_nombre()
    {
        var cuenta = CuentaDeDinero.Crear(LocalId, "  Mercado Pago ", " MERCADO_PAGO ", false);
        Assert.Equal("Mercado Pago", cuenta.Nombre);
        Assert.Equal("mercado_pago", cuenta.Codigo);
        Assert.Throws<ArgumentException>(() => CuentaDeDinero.Crear(LocalId, " ", "banco", false));
        Assert.Throws<ArgumentException>(() => CuentaMetodoDePago.Crear(LocalId, "efectivo", Guid.Empty));
    }
}
