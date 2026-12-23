using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Finanzas.Ventas;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.UnitTests.Finanzas;

/// <summary>Sección Ventas: totales y serie del período, y el acumulado de ganancia de las ventas de un día (ADR-0002).</summary>
public class VentasDelNegocioTests
{
    private const string Mostrador = OrigenesDeMovimientoDeDinero.Mostrador;
    private const string Celular = OrigenesDeMovimientoDeDinero.VentaCelular;
    private const string Web = OrigenesDeMovimientoDeDinero.PedidoWeb;

    private static readonly DateOnly Dia = new(2026, 12, 10);

    private static DateTimeOffset Hora(int hora, int minuto = 0, DateOnly? dia = null) =>
        new((dia ?? Dia).ToDateTime(new TimeOnly(hora, minuto)), TimeSpan.FromHours(-3));

    /// <summary>Una venta con un renglón de una unidad por costo (null = sin cargar), todos del mismo importe.</summary>
    private static VentaDelPeriodo Venta(
        string fuente, decimal monto, DateTimeOffset fecha, decimal?[] costos, bool anulada = false, Guid? id = null) =>
        new(fuente, fecha, monto, anulada, costos.Select(c => new LineaDeCosto(1, c, monto / costos.Length)).ToList())
        {
            Detalle = new DetalleDeVenta(id ?? Guid.NewGuid(), fuente == Celular ? null : "V-000001", "Funda", null),
        };

    private static VentasDelPeriodoDto Periodo(string canal, DateOnly desde, DateOnly hasta, params VentaDelPeriodo[] ventas) =>
        CalculadoraDeVentas.DelPeriodo(desde, hasta, canal, ventas);

    private static VentasDelDiaDto DelDia(string canal, params VentaDelPeriodo[] ventas) =>
        CalculadoraDeVentas.DelDia(Dia, canal, ventas);

    [Fact]
    public void Los_totales_dejan_aparte_los_renglones_sin_costo_y_las_anuladas()
    {
        VentaDelPeriodo[] ventas =
        [
            new(Mostrador, Hora(10), 30_000m, false, [new LineaDeCosto(3, 7_000m, 30_000m)]),
            Venta(Celular, 900_000m, Hora(11), [620_000m]),
            Venta(Web, 850_000m, Hora(12), [600_000m, 9_000m]),
            Venta(Mostrador, 25_000m, Hora(13), [4_000m, null]), // un renglón de 12.500 sin costo: solo ese va aparte
            Venta(Celular, 15_000m, Hora(14), [null]),
            Venta(Mostrador, 99_000m, Hora(15), [1_000m], anulada: true),
            Venta(Mostrador, 88_000m, Hora(15), [null], anulada: true),
        ];

        var todas = Periodo("todas", Dia, Dia, ventas);

        Assert.Equal((Dia, Dia, "todas"), (todas.Desde, todas.Hasta, todas.Canal));
        Assert.Equal((1_820_000m, 1_254_000m, 538_500m, 5), (todas.Vendido, todas.Costo, todas.Ganancia, todas.Cantidad));
        Assert.Equal(new VentasSinCostoDto(2, 27_500m), todas.SinCosto);
        Assert.Equal(new DiaDeVentasDto(Dia, 970_000m, 850_000m, 538_500m, 5, 2), Assert.Single(todas.SerieDiaria));

        var locales = Periodo("locales", Dia, Dia, ventas);
        Assert.Equal((970_000m, 645_000m, 297_500m, 4), (locales.Vendido, locales.Costo, locales.Ganancia, locales.Cantidad));
        Assert.Equal(new DiaDeVentasDto(Dia, 970_000m, 0m, 297_500m, 4, 2), Assert.Single(locales.SerieDiaria));

        var web = Periodo("web", Dia, Dia, ventas);
        Assert.Equal((850_000m, 609_000m, 241_000m, 1), (web.Vendido, web.Costo, web.Ganancia, web.Cantidad));
        Assert.Equal(new VentasSinCostoDto(0, 0m), web.SinCosto);
        Assert.Equal(new DiaDeVentasDto(Dia, 0m, 850_000m, 241_000m, 1, 0), Assert.Single(web.SerieDiaria));

        Assert.All([todas, locales, web], v => Assert.Equal(v.Ganancia, v.Vendido - v.SinCosto.Monto - v.Costo));
    }

    [Fact]
    public void Las_reparaciones_nunca_cuentan()
    {
        var reparacion = Venta(OrigenesDeMovimientoDeDinero.Reparacion, 45_000m, Hora(10), [15_000m]);

        Assert.All(CanalesDeVenta.Todos, canal =>
        {
            Assert.Equal((0m, 0), (Periodo(canal, Dia, Dia, reparacion).Vendido, Periodo(canal, Dia, Dia, reparacion).Cantidad));
            Assert.Empty(DelDia(canal, reparacion).Ventas);
        });
    }

    [Fact]
    public void La_serie_trae_todos_los_dias_y_cada_venta_cae_en_su_dia_de_Argentina()
    {
        var periodo = Periodo(
            "todas", Dia.AddDays(-1), Dia.AddDays(2),
            Venta(Mostrador, 10_000m, Hora(23, 30).ToUniversalTime(), [4_000m]),
            Venta(Web, 20_000m, Hora(0, 10, Dia.AddDays(1)).ToUniversalTime(), [5_000m]));

        Assert.Equal(
            [
                new DiaDeVentasDto(Dia.AddDays(-1), 0m, 0m, 0m, 0, 0),
                new DiaDeVentasDto(Dia, 10_000m, 0m, 6_000m, 1, 0),
                new DiaDeVentasDto(Dia.AddDays(1), 0m, 20_000m, 15_000m, 1, 0),
                new DiaDeVentasDto(Dia.AddDays(2), 0m, 0m, 0m, 0, 0),
            ],
            periodo.SerieDiaria);
        Assert.Equal(
            (periodo.Vendido, periodo.Ganancia, periodo.Cantidad),
            (periodo.SerieDiaria.Sum(d => d.VendidoLocales + d.VendidoWeb), periodo.SerieDiaria.Sum(d => d.Ganancia), periodo.SerieDiaria.Sum(d => d.Cantidad)));
    }

    [Fact]
    public void El_acumulado_del_dia_va_en_orden_de_hora_y_suma_solo_la_parte_conocida()
    {
        VentaDelPeriodo[] ventas =
        [
            Venta(Web, 850_000m, Hora(16, 40), [620_000m]),
            Venta(Mostrador, 30_000m, Hora(10, 12), [21_000m]),
            Venta(Mostrador, 25_000m, Hora(12), [4_000m, null]),
            Venta(Mostrador, 7_000m, Hora(13), [null]),
            Venta(Celular, 900_000m, Hora(18), [800_000m]),
            Venta(Mostrador, 99_000m, Hora(11), [1_000m], anulada: true),
        ];

        var todas = DelDia("todas", ventas);

        Assert.Equal((Dia, "todas", 1_812_000m, 347_500m), (todas.Fecha, todas.Canal, todas.Vendido, todas.Ganancia));
        Assert.Equal(
            [
                (Mostrador, "locales", 21_000m, 9_000m, 0m, 0m, 9_000m),
                (Mostrador, "locales", 4_000m, 8_500m, 12_500m, 9_000m, 17_500m),
                (Mostrador, "locales", null, null, 7_000m, 17_500m, 17_500m),
                (Web, "web", 620_000m, 230_000m, 0m, 17_500m, 247_500m),
                (Celular, "locales", 800_000m, 100_000m, 0m, 247_500m, 347_500m),
            ],
            todas.Ventas.Select(Resumida).ToList());
        Assert.Equal([false, true, true, false, false], todas.Ventas.Select(v => v.CostoFaltante));

        // El acumulado es el del canal pedido.
        var locales = DelDia("locales", ventas);
        Assert.Equal((962_000m, 117_500m), (locales.Vendido, locales.Ganancia));
        Assert.Equal(
            [(0m, 9_000m), (9_000m, 17_500m), (17_500m, 17_500m), (17_500m, 117_500m)],
            locales.Ventas.Select(v => (v.GananciaAntes, v.GananciaDespues)).ToList());
        var web = Assert.Single(DelDia("web", ventas).Ventas);
        Assert.Equal((0m, 230_000m), (web.GananciaAntes, web.GananciaDespues));
    }

    private static (string, string, decimal?, decimal?, decimal, decimal, decimal) Resumida(VentaDelDiaDto v) =>
        (v.Fuente, v.Canal, v.Costo, v.Ganancia, v.MontoSinCosto, v.GananciaAntes, v.GananciaDespues);

    [Fact]
    public void Una_venta_por_debajo_del_costo_baja_el_acumulado()
    {
        var perdida = Venta(Web, 10_000m, Hora(11), [14_000m]);
        var dia = DelDia("todas", Venta(Mostrador, 5_000m, Hora(10), [3_000m]), perdida);

        Assert.Equal((-2_000m, -4_000m), (dia.Ganancia, dia.Ventas[1].Ganancia));
        Assert.Equal((2_000m, -2_000m), (dia.Ventas[1].GananciaAntes, dia.Ventas[1].GananciaDespues));
        Assert.Equal(-4_000m, Periodo("web", Dia, Dia, perdida).Ganancia);
    }

    [Fact]
    public void A_igual_hora_el_orden_es_por_fuente_e_id()
    {
        var ids = Enumerable.Range(1, 2).Select(n => new Guid(n, 0, 0, new byte[8])).ToArray();
        VentaDelPeriodo[] ventas =
        [
            Venta(Celular, 1m, Hora(10), [0m], id: ids[0]),
            Venta(Web, 1m, Hora(10), [0m], id: ids[0]),
            Venta(Mostrador, 1m, Hora(10), [0m], id: ids[1]),
            Venta(Mostrador, 1m, Hora(10), [0m], id: ids[0]),
        ];
        (string, Guid)[] esperado = [(Mostrador, ids[0]), (Mostrador, ids[1]), (Web, ids[0]), (Celular, ids[0])];

        Assert.Equal(esperado, DelDia("todas", ventas).Ventas.Select(v => (v.Fuente, v.Id)));
        Assert.Equal(esperado, DelDia("todas", ventas.Reverse().ToArray()).Ventas.Select(v => (v.Fuente, v.Id)));
    }

    [Fact]
    public void Un_dia_sin_ventas_da_ceros_y_la_lista_vacia()
    {
        var dia = DelDia("web");
        Assert.Equal((Dia, "web", 0m, 0m, 0), (dia.Fecha, dia.Canal, dia.Vendido, dia.Ganancia, dia.Ventas.Count));

        var periodo = Periodo("web", Dia, Dia);
        Assert.Equal((0m, 0m, 0m, 0), (periodo.Vendido, periodo.Costo, periodo.Ganancia, periodo.Cantidad));
        Assert.Equal(new DiaDeVentasDto(Dia, 0m, 0m, 0m, 0, 0), Assert.Single(periodo.SerieDiaria));
    }

    [Fact]
    public void La_descripcion_nombra_los_celulares_primero_y_la_cantidad_solo_si_es_mas_de_una()
    {
        var iphone = CelularEnVenta.NombreComercialDe("Apple", "iPhone 13", "128 GB", "Azul");
        var samsung = CelularEnVenta.NombreComercialDe("Samsung", "Galaxy S23", "256 GB", null);

        Assert.Equal(
            "iPhone 13 128 GB Azul, Samsung Galaxy S23 256 GB, Funda de silicona × 2, Templado",
            DescripcionDeVenta.De([iphone, samsung], [("Funda de silicona", 2), ("Templado", 1)]));
        Assert.Equal("Templado", DescripcionDeVenta.De([], [("Templado", 1)]));
    }

    [Theory]
    [InlineData(null, "todas", new[] { Mostrador, Celular, Web })]
    [InlineData("todas", "todas", new[] { Mostrador, Celular, Web })]
    [InlineData("locales", "locales", new[] { Mostrador, Celular })]
    [InlineData("web", "web", new[] { Web })]
    public async Task Solo_se_leen_las_fuentes_del_canal_y_el_detalle_solo_para_el_dia(string? canal, string esperado, string[] fuentes)
    {
        var lecturas = new LecturasFalsas();

        var periodo = await new ObtenerVentasDelPeriodoHandler(lecturas).HandleAsync(new(Dia, Dia, canal), default);
        var dia = await new ObtenerVentasDelDiaHandler(lecturas).HandleAsync(new(Dia, canal), default);

        Assert.Equal((esperado, esperado), (periodo.Valor!.Canal, dia.Valor!.Canal));
        Assert.Equal([false, true], lecturas.Pedidas.Select(p => p.ConDetalle));
        Assert.All(lecturas.Pedidas, p =>
        {
            Assert.Equal(fuentes.Order(), p.Fuentes.Order());
            Assert.Equal((Hora(0), Hora(0, 0, Dia.AddDays(1))), (p.Desde, p.Hasta));
        });
    }

    [Fact]
    public async Task Canal_y_fechas_invalidos_no_llegan_a_la_base()
    {
        var lecturas = new LecturasFalsas();
        var periodo = new ObtenerVentasDelPeriodoHandler(lecturas);
        var dia = new ObtenerVentasDelDiaHandler(lecturas);

        Assert.Equal("canal_invalido", (await periodo.HandleAsync(new(Dia, Dia, "reparacion"), default)).Error!.Codigo);
        Assert.Equal("canal_invalido", (await dia.HandleAsync(new(Dia, "reparacion"), default)).Error!.Codigo);
        Assert.Equal("rango_obligatorio", (await periodo.HandleAsync(new(Dia, null, null), default)).Error!.Codigo);
        Assert.Equal("rango_obligatorio", (await dia.HandleAsync(new(null, null), default)).Error!.Codigo);
        Assert.Equal("rango_invalido", (await dia.HandleAsync(new(DateOnly.MaxValue, null), default)).Error!.Codigo);
        Assert.Empty(lecturas.Pedidas);
    }

    [Fact]
    public void Una_venta_dice_que_celulares_no_tienen_costo()
    {
        var iphone = new CelularSinCosto(Guid.NewGuid(), "iPhone 13 128 GB Azul");
        var web = Venta(Web, 850_000m, Hora(11), [600_000m, null]);

        var dia = DelDia(
            "todas",
            Venta(Mostrador, 25_000m, Hora(10), [null]), // un accesorio sin costo no es culpa de un celular
            web with { Detalle = web.Detalle! with { CelularesSinCosto = [iphone] } });

        Assert.Empty(dia.Ventas[0].CelularesSinCosto);
        Assert.True(dia.Ventas[0].CostoFaltante);
        Assert.Equal([iphone], dia.Ventas[1].CelularesSinCosto);
    }

    /// <summary>Registra qué se pidió leer; el resumen completo (reparaciones y libro) no se tiene que pedir nunca.</summary>
    private sealed class LecturasFalsas : IResumenFinancieroRepositorio
    {
        public List<(DateTimeOffset Desde, DateTimeOffset Hasta, IReadOnlyCollection<string> Fuentes, bool ConDetalle)> Pedidas { get; } = [];

        public Task<IReadOnlyList<VentaDelPeriodo>> ObtenerVentasAsync(
            DateTimeOffset desde, DateTimeOffset hasta, IReadOnlyCollection<string> fuentes, bool conDetalle, CancellationToken ct)
        {
            Pedidas.Add((desde, hasta, fuentes, conDetalle));
            return Task.FromResult<IReadOnlyList<VentaDelPeriodo>>([]);
        }

        public Task<DatosDelResumen> ObtenerDatosAsync(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken ct) =>
            throw new InvalidOperationException("La sección Ventas no lee el resumen completo.");

        public Task<IReadOnlyList<MovimientoDeDinero>> ListarMovimientosAsync(
            DateTimeOffset desde, DateTimeOffset hasta, Guid? cuentaId, CancellationToken ct) =>
            throw new InvalidOperationException("La sección Ventas no lee el libro.");
    }
}
