using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.UnitTests.Celulares;

/// <summary>Reglas de dominio de S22: precio, costo de compra, gastos y rentabilidad estimada.</summary>
public class CostosDeCelularTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void La_rentabilidad_suma_compra_y_gastos_y_calcula_ganancia_y_margen_con_un_decimal()
    {
        var r = RentabilidadDeCelular.Calcular(300_000m, [20_000m, 30_000m], 450_000m);

        Assert.Equal(50_000m, r.TotalGastos);
        Assert.Equal(350_000m, r.CostoTotal);
        Assert.Equal(100_000m, r.GananciaEstimada);
        Assert.Equal(28.6m, r.MargenSobreCosto); // 100.000 / 350.000 = 28,57 %
    }

    [Fact]
    public void Una_ganancia_negativa_da_un_margen_negativo()
    {
        var r = RentabilidadDeCelular.Calcular(500_000m, [50_000m], 450_000m);

        Assert.Equal(550_000m, r.CostoTotal);
        Assert.Equal(-100_000m, r.GananciaEstimada);
        Assert.Equal(-18.2m, r.MargenSobreCosto);
    }

    [Fact]
    public void Sin_precio_o_sin_costo_de_compra_no_hay_ganancia_ni_margen()
    {
        var sinCompra = RentabilidadDeCelular.Calcular(null, [10_000m], 450_000m);
        Assert.Equal(10_000m, sinCompra.CostoTotal); // el costo total igual suma los gastos
        Assert.Null(sinCompra.GananciaEstimada);
        Assert.Null(sinCompra.MargenSobreCosto);

        var sinPrecio = RentabilidadDeCelular.Calcular(300_000m, [], null);
        Assert.Equal(300_000m, sinPrecio.CostoTotal);
        Assert.Null(sinPrecio.GananciaEstimada);
        Assert.Null(sinPrecio.MargenSobreCosto);
    }

    [Fact]
    public void Con_costo_total_cero_hay_ganancia_pero_no_margen()
    {
        var r = RentabilidadDeCelular.Calcular(0m, [], 1_000m);

        Assert.Equal(0m, r.CostoTotal);
        Assert.Equal(1_000m, r.GananciaEstimada);
        Assert.Null(r.MargenSobreCosto);
    }

    [Fact]
    public void El_margen_redondea_la_mitad_hacia_afuera()
    {
        Assert.Equal(6.3m, RentabilidadDeCelular.Calcular(16m, [], 17m).MargenSobreCosto); // 6,25 %
        Assert.Equal(-6.3m, RentabilidadDeCelular.Calcular(16m, [], 15m).MargenSobreCosto);
    }

    [Theory]
    [InlineData(EstadosDeCelular.Borrador, true)]
    [InlineData(EstadosDeCelular.Disponible, true)]
    [InlineData(EstadosDeCelular.Oculto, true)]
    [InlineData(EstadosDeCelular.Reservado, true)]
    [InlineData(EstadosDeCelular.Vendido, false)]
    [InlineData(EstadosDeCelular.Archivado, false)]
    public void Costos_y_gastos_se_cambian_en_todo_estado_menos_vendido_y_archivado(string estado, bool admite)
    {
        Assert.Equal(admite, EstadosDeCelular.AdmiteCambiosDeCostos(estado));
        Assert.Equal(estado is EstadosDeCelular.Disponible or EstadosDeCelular.Reservado, EstadosDeCelular.ExigePrecio(estado));
    }

    [Fact]
    public void Publicar_exige_el_precio_de_venta()
    {
        var sinPrecio = CelularEnVentaTests.Nuevo(precioVenta: null);

        Assert.Throws<InvalidOperationException>(() => sinPrecio.CambiarEstado(EstadosDeCelular.Disponible, 1));
        Assert.Equal(EstadosDeCelular.Borrador, sinPrecio.Estado);

        var conPrecio = CelularEnVentaTests.Nuevo();
        conPrecio.CambiarEstado(EstadosDeCelular.Disponible, 1);
        Assert.Equal(EstadosDeCelular.Disponible, conPrecio.Estado);
    }

    [Fact]
    public void El_precio_se_puede_borrar_en_borrador_pero_no_publicado()
    {
        var borrador = CelularEnVentaTests.Nuevo();
        var cambios = borrador.Actualizar(CelularEnVentaTests.Datos(precioVenta: null), false, null);
        Assert.Equal(new CambioDeCampo("precio_venta", "450000.00", null), Assert.Single(cambios));
        Assert.Null(borrador.PrecioVenta);

        var publicado = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        Assert.Throws<InvalidOperationException>(() => publicado.Actualizar(CelularEnVentaTests.Datos(precioVenta: null), false, null));
        Assert.Equal(450_000m, publicado.PrecioVenta);

        var nuevoPrecio = publicado.Actualizar(CelularEnVentaTests.Datos(precioVenta: 470_000.5m), false, null);
        Assert.Equal("470000.50", Assert.Single(nuevoPrecio).Nuevo);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("100.123")]
    [InlineData("100000000")]
    public void Rechaza_un_precio_invalido(string precio)
    {
        var valor = decimal.Parse(precio, System.Globalization.CultureInfo.InvariantCulture);

        Assert.False(CelularEnVenta.PrecioEsValido(valor));
        Assert.Throws<ArgumentException>(() => CelularEnVentaTests.Nuevo(precioVenta: valor));
    }

    [Fact]
    public void El_costo_de_compra_admite_cero_devuelve_el_cambio_y_no_cambia_si_es_igual()
    {
        var celular = CelularEnVentaTests.Nuevo();

        var cambio = celular.CambiarCostoCompra(300_000m);
        Assert.Equal(new CambioDeCampo("costo_compra", null, "300000.00"), cambio);
        Assert.Null(celular.CambiarCostoCompra(300_000.00m));
        Assert.Equal("0.00", celular.CambiarCostoCompra(0m)!.Nuevo);
        Assert.Null(celular.CambiarCostoCompra(null)!.Nuevo);
        Assert.Null(celular.CostoCompra);
        Assert.Throws<ArgumentException>(() => celular.CambiarCostoCompra(-1m));
        Assert.Throws<ArgumentException>(() => celular.CambiarCostoCompra(1.005m));
    }

    [Fact]
    public void Un_archivado_no_admite_cambiar_costo_ni_gastos()
    {
        var archivado = CelularEnVentaTests.EnEstado(EstadosDeCelular.Archivado);

        Assert.False(archivado.AdmiteCambiosDeCostos);
        Assert.Throws<InvalidOperationException>(() => archivado.CambiarCostoCompra(1_000m));
        Assert.Throws<InvalidOperationException>(() => archivado.RegistrarGasto("Batería", 1_000m, null, Ahora));
    }

    [Fact]
    public void Un_gasto_recorta_el_concepto_y_valida_concepto_y_monto()
    {
        var celular = CelularEnVentaTests.Nuevo();
        var usuario = Guid.NewGuid();

        var gasto = celular.RegistrarGasto("  Batería nueva ", 25_000.5m, usuario, Ahora);

        Assert.Equal(("Batería nueva", 25_000.5m, celular.Id, celular.LocalId), (gasto.Concepto, gasto.Monto, gasto.CelularId, gasto.LocalId));
        Assert.Equal((usuario, Ahora), (gasto.CreadoPorUsuarioId!.Value, gasto.CreadoEn));
        Assert.Throws<ArgumentException>(() => celular.RegistrarGasto("   ", 1m, null, Ahora));
        Assert.Throws<ArgumentException>(() => celular.RegistrarGasto(new string('x', 121), 1m, null, Ahora));
        Assert.Equal(120, celular.RegistrarGasto(new string('x', 120), 1m, null, Ahora).Concepto.Length);
        Assert.Throws<ArgumentException>(() => celular.RegistrarGasto("Pantalla", 0m, null, Ahora));
        Assert.Throws<ArgumentException>(() => celular.RegistrarGasto("Pantalla", 1.001m, null, Ahora));
        Assert.Throws<ArgumentException>(() => celular.RegistrarGasto("Pantalla", CelularEnVenta.MontoMaximo + 1, null, Ahora));
    }
}
