using System.Text;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.UnitTests.Finanzas;

/// <summary>S33 / ADR-0002: reglas anti doble conteo del resumen financiero, rango del reporte y CSV del libro (S34).</summary>
public class ResumenFinancieroTests
{
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly CuentaParaResumen Efectivo = new(Guid.NewGuid(), "Efectivo", "efectivo", 1_000m);
    private static readonly CuentaParaResumen Banco = new(Guid.NewGuid(), "Banco", "banco", 2_000m);
    private static readonly DateOnly Dia = new(2026, 12, 10);

    /// <summary>15:00 de Argentina del día indicado.</summary>
    private static DateTimeOffset Momento(DateOnly dia, int hora = 15) =>
        new(dia.ToDateTime(new TimeOnly(hora, 0)), TimeSpan.FromHours(-3));

    private static MovimientoDeDinero Mov(
        string tipo, string origen, string categoria, decimal monto, Guid? cuentaId = null, Guid? origenId = null, DateTimeOffset? fecha = null) =>
        MovimientoDeDinero.Crear(
            LocalId, cuentaId ?? Efectivo.Id, fecha ?? Momento(Dia), tipo, categoria, monto, origen, origenId ?? Guid.NewGuid(),
            null, null, DateTimeOffset.UtcNow);

    private static VentaDelPeriodo Venta(
        string fuente, decimal monto, bool anulada = false, DateTimeOffset? fecha = null, params LineaDeCosto[] costos) =>
        new(fuente, fecha ?? Momento(Dia), monto, anulada, costos);

    private static ResumenFinancieroDto Calcular(
        IReadOnlyList<VentaDelPeriodo>? ventas = null,
        IReadOnlyList<MovimientoDeDinero>? movimientos = null,
        IReadOnlySet<Guid>? anulados = null,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        IReadOnlyCollection<string>? ocultos = null) =>
        CalculadoraDeResumenFinanciero.Calcular(
            desde ?? Dia,
            hasta ?? Dia,
            new DatosDelResumen(ventas ?? [], movimientos ?? [], anulados ?? new HashSet<Guid>()),
            [Efectivo, Banco],
            ocultos);

    /// <summary>El equipo se descuenta una sola vez: como costo, cuando se vende.</summary>
    [Fact]
    public void Lo_pagado_por_equipos_y_arreglos_no_es_gasto_y_va_aparte()
    {
        var vuelta = Guid.NewGuid();
        MovimientoDeDinero[] movimientos =
        [
            Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.CompraCelular, CategoriasDeMovimientoDeDinero.CompraDeCelular, 200_000m),
            Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.ArregloCelular, CategoriasDeMovimientoDeDinero.ArregloDeCelular, 15_000m),
            Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.CompraCelular, CategoriasDeMovimientoDeDinero.CompraDeCelular, 900m, origenId: vuelta),
            Mov(TiposDeMovimientoDeDinero.Ingreso, OrigenesDeMovimientoDeDinero.CompraCelular, CategoriasDeMovimientoDeDinero.CompraDeCelular, 900m, origenId: vuelta),
        ];
        VentaDelPeriodo[] ventas =
            [Venta(OrigenesDeMovimientoDeDinero.VentaCelular, 300_000m, costos: new LineaDeCosto(1, 215_000m, 300_000m))];

        var resumen = Calcular(ventas, movimientos, new HashSet<Guid> { vuelta });

        Assert.Equal((215_000m, 0m, 85_000m), (resumen.PusisteEnEquipos, resumen.GastosOperativos.Total, resumen.GananciaNeta));
        Assert.Equal(85_000m, Assert.Single(resumen.SerieDiaria).GananciaNeta);
        Assert.False(resumen.HayMovimientosOcultos);

        // Sin poder ver costos, ni el renglón ni la suma de la cuenta.
        var sinCostos = Calcular(ventas, movimientos, new HashSet<Guid> { vuelta }, ocultos:
            [OrigenesDeMovimientoDeDinero.CompraCelular, OrigenesDeMovimientoDeDinero.ArregloCelular]);
        Assert.Equal((null, 0m, true, 85_000m), (sinCostos.PusisteEnEquipos, sinCostos.Retiros, sinCostos.HayMovimientosOcultos, sinCostos.GananciaNeta));
        Assert.All(sinCostos.Cuentas, c => Assert.Equal((0m, 0m), (c.Ingresos, c.Egresos)));
    }

    [Fact]
    public void La_sena_no_cuenta_como_venta_y_la_venta_del_celular_la_incluye_una_sola_vez()
    {
        // Seña de 50.000 cobrada (ingreso) y una devuelta de otra reserva (egreso): ninguna es venta ni gasto.
        var resumen = Calcular(
            ventas: [Venta(OrigenesDeMovimientoDeDinero.VentaCelular, 300_000m, costos: new LineaDeCosto(1, 200_000m, 300_000m))],
            movimientos:
            [
                Mov(TiposDeMovimientoDeDinero.Ingreso, OrigenesDeMovimientoDeDinero.Sena, CategoriasDeMovimientoDeDinero.SenaReserva, 50_000m),
                Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Sena, CategoriasDeMovimientoDeDinero.SenaReserva, 20_000m),
                Mov(TiposDeMovimientoDeDinero.Ingreso, OrigenesDeMovimientoDeDinero.VentaCelular, CategoriasDeMovimientoDeDinero.VentaCelular, 250_000m),
            ]);

        Assert.Equal(new MontosPorFuenteDto(0m, 300_000m, 0m, 0m, 300_000m), resumen.Ventas);
        Assert.Equal(200_000m, resumen.CostoDeLoVendido.Total);
        Assert.Equal((100_000m, 0m, 100_000m), (resumen.GananciaBruta, resumen.GastosOperativos.Total, resumen.GananciaNeta));
        // El dinero sí entró y salió: lo muestra el flujo de la cuenta.
        var efectivo = resumen.Cuentas.Single(c => c.CuentaId == Efectivo.Id);
        Assert.Equal((300_000m, 20_000m, 1_000m), (efectivo.Ingresos, efectivo.Egresos, efectivo.SaldoActual));
        Assert.Empty(resumen.Advertencias);
    }

    [Fact]
    public void Una_compra_de_mercaderia_no_es_gasto_operativo()
    {
        var resumen = Calcular(
            ventas: [Venta(OrigenesDeMovimientoDeDinero.Reparacion, 40_000m, costos: new LineaDeCosto(2, 5_000m, null))],
            movimientos:
            [
                Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Compra, CategoriasDeMovimientoDeDinero.Mercaderia, 80_000m, Banco.Id),
                Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Gasto, CategoriasDeGasto.Servicios, 7_000m),
            ]);

        Assert.Equal(10_000m, resumen.CostoDeLoVendido.Reparaciones); // solo lo consumido, no lo comprado
        Assert.Equal(30_000m, resumen.GananciaBruta);
        Assert.Equal(new GastoPorCategoriaDto(CategoriasDeGasto.Servicios, 7_000m), Assert.Single(resumen.GastosOperativos.PorCategoria));
        Assert.Equal((7_000m, 23_000m), (resumen.GastosOperativos.Total, resumen.GananciaNeta));
        Assert.Equal(80_000m, resumen.Cuentas.Single(c => c.CuentaId == Banco.Id).Egresos);
    }

    [Fact]
    public void Un_retiro_no_reduce_la_ganancia_neta_y_el_anulado_no_se_informa()
    {
        var anulado = Guid.NewGuid();
        var resumen = Calcular(
            ventas: [Venta(OrigenesDeMovimientoDeDinero.Mostrador, 10_000m, costos: new LineaDeCosto(1, 4_000m, 10_000m))],
            movimientos:
            [
                Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Retiro, CategoriasDeMovimientoDeDinero.RetiroPersonal, 30_000m),
                Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Retiro, CategoriasDeMovimientoDeDinero.RetiroPersonal, 5_000m, origenId: anulado),
                Mov(TiposDeMovimientoDeDinero.Ingreso, OrigenesDeMovimientoDeDinero.Retiro, CategoriasDeMovimientoDeDinero.RetiroPersonal, 5_000m, origenId: anulado),
            ],
            anulados: new HashSet<Guid> { anulado });

        Assert.Equal(30_000m, resumen.Retiros);
        Assert.Equal((6_000m, 0m, 6_000m), (resumen.GananciaBruta, resumen.GastosOperativos.Total, resumen.GananciaNeta));
        var efectivo = resumen.Cuentas.Single(c => c.CuentaId == Efectivo.Id);
        Assert.Equal((5_000m, 35_000m), (efectivo.Ingresos, efectivo.Egresos));
    }

    [Fact]
    public void Una_venta_de_mostrador_anulada_se_resta_con_su_costo_y_se_informa_aparte()
    {
        var resumen = Calcular(ventas:
        [
            Venta(OrigenesDeMovimientoDeDinero.Mostrador, 10_000m, costos: new LineaDeCosto(2, null, 10_000m)),
            Venta(OrigenesDeMovimientoDeDinero.Mostrador, 4_000m, anulada: true, costos: new LineaDeCosto(1, null, 4_000m)),
        ]);

        Assert.Equal((10_000m, 10_000m), (resumen.Ventas.Mostrador, resumen.Ventas.Total));
        Assert.Equal(new VentasAnuladasDto(1, 4_000m), resumen.VentasAnuladas);
        // La línea de la venta anulada no cuenta como ítem sin costo.
        Assert.Equal(new SinCostoDto(1, 10_000m), resumen.SinCosto);
        Assert.Equal(1, Assert.Single(resumen.Advertencias).Cantidad);
        Assert.Equal(10_000m, Assert.Single(resumen.SerieDiaria).Ventas);
    }

    [Fact]
    public void Un_gasto_anulado_queda_fuera_de_los_gastos_operativos()
    {
        var anulado = Guid.NewGuid();
        var resumen = Calcular(
            ventas: [Venta(OrigenesDeMovimientoDeDinero.PedidoWeb, 50_000m)],
            movimientos:
            [
                Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Gasto, CategoriasDeGasto.Alquiler, 100_000m, origenId: anulado),
                Mov(TiposDeMovimientoDeDinero.Ingreso, OrigenesDeMovimientoDeDinero.Gasto, CategoriasDeGasto.Alquiler, 100_000m, origenId: anulado),
                Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Gasto, CategoriasDeGasto.Servicios, 20_000m),
                Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Gasto, CategoriasDeGasto.Publicidad, 25_000m),
            ],
            anulados: new HashSet<Guid> { anulado });

        Assert.Equal(45_000m, resumen.GastosOperativos.Total);
        Assert.Equal(
            [new GastoPorCategoriaDto(CategoriasDeGasto.Publicidad, 25_000m), new GastoPorCategoriaDto(CategoriasDeGasto.Servicios, 20_000m)],
            resumen.GastosOperativos.PorCategoria);
        Assert.Equal(5_000m, resumen.GananciaNeta);
    }

    [Fact]
    public void Lo_vendido_sin_costo_queda_aparte_por_fuente_sin_inventarlo()
    {
        var resumen = Calcular(ventas:
        [
            Venta(OrigenesDeMovimientoDeDinero.Reparacion, 60_000m, costos: [new LineaDeCosto(2, 1_500m, null), new LineaDeCosto(1, null, null)]),
            Venta(OrigenesDeMovimientoDeDinero.VentaCelular, 500_000m, costos: new LineaDeCosto(1, null, 500_000m)),
            Venta(OrigenesDeMovimientoDeDinero.Mostrador, 9_000m, costos: [new LineaDeCosto(3, null, 6_000m), new LineaDeCosto(1, null, 1_000m), new LineaDeCosto(1, 500m, 2_000m)]),
        ]);

        // La reparación y el celular van enteros aparte; del mostrador, solo los dos renglones sin costo.
        Assert.Equal(new MontosPorFuenteDto(60_000m, 500_000m, 9_000m, 0m, 569_000m), resumen.Ventas);
        Assert.Equal(new SinCostoDto(4, 567_000m), resumen.SinCosto);
        Assert.Equal(new MontosPorFuenteDto(60_000m, 500_000m, 7_000m, 0m, 567_000m), resumen.SinCostoPorFuente);
        Assert.Equal(new MontosPorFuenteDto(0m, 0m, 500m, 0m, 500m), resumen.CostoDeLoVendido);
        Assert.Equal((1_500m, 1_500m), (resumen.GananciaBruta, resumen.GananciaNeta));
        Assert.Equal(1_500m, Assert.Single(resumen.SerieDiaria).GananciaNeta);
        Assert.Equal(
            [
                (CalculadoraDeResumenFinanciero.CodigoCostoFaltante, OrigenesDeMovimientoDeDinero.Reparacion, 1),
                (CalculadoraDeResumenFinanciero.CodigoCostoFaltante, OrigenesDeMovimientoDeDinero.VentaCelular, 1),
                (CalculadoraDeResumenFinanciero.CodigoCostoFaltante, OrigenesDeMovimientoDeDinero.Mostrador, 2),
            ],
            resumen.Advertencias.Select(a => (a.Codigo, a.Fuente, a.Cantidad)).ToList());
        Assert.Equal(
            ["1 ítem de celulares sin costo cargado: lo cobrado por eso queda aparte, no suma ni resta en la ganancia.",
             "2 ítems de mostrador sin costo cargado: lo cobrado por eso queda aparte, no suma ni resta en la ganancia."],
            resumen.Advertencias.Skip(1).Select(a => a.Mensaje));
    }

    [Fact]
    public void Mostrador_y_pedido_web_con_costo_en_las_lineas_dan_la_ganancia_exacta_y_solo_advierten_las_lineas_sin_costo()
    {
        var resumen = Calcular(ventas:
        [
            Venta(OrigenesDeMovimientoDeDinero.Mostrador, 12_000m, costos: [new LineaDeCosto(2, 3_500.50m, 10_000m), new LineaDeCosto(1, 0m, 2_000m)]),
            Venta(OrigenesDeMovimientoDeDinero.PedidoWeb, 48_500m, costos: new LineaDeCosto(2, 9_000m, 50_000m)),
            // Venta histórica cuya variante no tenía costo al migrar: sigue sin costo, va aparte y se advierte.
            Venta(OrigenesDeMovimientoDeDinero.Mostrador, 5_000m, costos: new LineaDeCosto(4, null, 5_000m)),
        ]);

        Assert.Equal(new MontosPorFuenteDto(0m, 0m, 7_001m, 18_000m, 25_001m), resumen.CostoDeLoVendido);
        Assert.Equal(new SinCostoDto(1, 5_000m), resumen.SinCosto);
        Assert.Equal(65_500m - 5_000m - 25_001m, resumen.GananciaBruta);
        Assert.Equal(
            [(CalculadoraDeResumenFinanciero.CodigoCostoFaltante, OrigenesDeMovimientoDeDinero.Mostrador, 1)],
            resumen.Advertencias.Select(a => (a.Codigo, a.Fuente, a.Cantidad)).ToList());
    }

    [Fact]
    public void Transferencias_y_ajustes_de_caja_no_son_ventas_ni_gastos_y_los_ajustes_se_informan_netos()
    {
        var transferencia = Guid.NewGuid();
        var resumen = Calcular(movimientos:
        [
            Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Transferencia, CategoriasDeMovimientoDeDinero.Transferencia, 9_000m, origenId: transferencia),
            Mov(TiposDeMovimientoDeDinero.Ingreso, OrigenesDeMovimientoDeDinero.Transferencia, CategoriasDeMovimientoDeDinero.Transferencia, 9_000m, Banco.Id, transferencia),
            Mov(TiposDeMovimientoDeDinero.Ingreso, OrigenesDeMovimientoDeDinero.Cierre, CategoriasDeMovimientoDeDinero.AjusteDeCaja, 500m),
            Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Cierre, CategoriasDeMovimientoDeDinero.AjusteDeCaja, 200m),
            // El primer conteo es el punto de partida: mueve la cuenta, pero no sobró ni faltó.
            Mov(TiposDeMovimientoDeDinero.Ingreso, OrigenesDeMovimientoDeDinero.EfectivoInicial, CategoriasDeMovimientoDeDinero.EfectivoInicial, 5_000m),
        ]);

        Assert.Equal((0m, 0m, 0m, 0m), (resumen.Ventas.Total, resumen.GastosOperativos.Total, resumen.GananciaNeta, resumen.Retiros));
        Assert.Equal(300m, resumen.AjustesDeCaja);
        Assert.Equal(
            [(Efectivo.Id, 5_500m, 9_200m), (Banco.Id, 9_000m, 0m)],
            resumen.Cuentas.Select(c => (c.CuentaId, c.Ingresos, c.Egresos)).ToList());
    }

    [Fact]
    public void La_serie_diaria_cubre_todo_el_rango_en_dias_de_Argentina()
    {
        var hasta = Dia.AddDays(2);
        // 23:00 de Argentina del día 10 son las 02:00 UTC del 11: cuenta en el 10.
        var resumen = Calcular(
            ventas:
            [
                Venta(OrigenesDeMovimientoDeDinero.Reparacion, 8_000m, fecha: Momento(Dia, 23), costos: new LineaDeCosto(1, 3_000m, null)),
                Venta(OrigenesDeMovimientoDeDinero.Mostrador, 2_000m, fecha: Momento(hasta, 0)),
            ],
            movimientos: [Mov(TiposDeMovimientoDeDinero.Egreso, OrigenesDeMovimientoDeDinero.Gasto, CategoriasDeGasto.Otros, 1_000m, fecha: Momento(hasta))],
            hasta: hasta);

        Assert.Equal(
            [
                new DiaDelResumenDto(Dia, 8_000m, 0m, 5_000m),
                new DiaDelResumenDto(Dia.AddDays(1), 0m, 0m, 0m),
                new DiaDelResumenDto(hasta, 2_000m, 1_000m, 1_000m),
            ],
            resumen.SerieDiaria);
        Assert.Equal(resumen.GananciaNeta, resumen.SerieDiaria.Sum(d => d.GananciaNeta));
    }

    [Theory]
    [InlineData(null, "2026-12-10", "rango_obligatorio")]
    [InlineData("2026-12-10", null, "rango_obligatorio")]
    [InlineData("2026-12-11", "2026-12-10", "rango_invalido")]
    [InlineData("2025-01-01", "2026-01-02", "rango_demasiado_largo")]
    [InlineData("2024-01-01", "2024-12-31", null)] // 366 días (bisiesto)
    [InlineData("2026-12-10", "2026-12-10", null)]
    public void El_rango_es_obligatorio_ordenado_y_de_hasta_366_dias(string? desde, string? hasta, string? codigo)
    {
        var error = RangoDelReporte.Validar(
            desde is null ? null : DateOnly.Parse(desde, System.Globalization.CultureInfo.InvariantCulture),
            hasta is null ? null : DateOnly.Parse(hasta, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(codigo, error?.Codigo);
    }

    [Theory]
    [InlineData("Venta", "Venta")]
    [InlineData("Uno; dos", "\"Uno; dos\"")]
    [InlineData("Dijo \"hola\"", "\"Dijo \"\"hola\"\"\"")]
    [InlineData("línea\nnueva", "\"línea\nnueva\"")]
    [InlineData("=SUMA(A1)", "'=SUMA(A1)")]
    [InlineData("-5 de descuento; ok", "\"'-5 de descuento; ok\"")]
    [InlineData(null, "")]
    public void Los_campos_del_csv_se_escapan(string? valor, string esperado) =>
        Assert.Equal(esperado, CsvDeMovimientos.Campo(valor));

    [Fact]
    public void El_csv_lleva_bom_encabezado_coma_decimal_y_hora_de_Argentina()
    {
        var fecha = new DateTimeOffset(2026, 12, 10, 2, 5, 0, TimeSpan.Zero); // 09/12 23:05 en Argentina
        var movimientos = new[]
        {
            MovimientoDeDinero.Crear(
                LocalId, Efectivo.Id, fecha, TiposDeMovimientoDeDinero.Ingreso, CategoriasDeMovimientoDeDinero.Reparacion, 1_234.5m,
                OrigenesDeMovimientoDeDinero.Reparacion, Guid.NewGuid(), "Reparación 1040", null, fecha),
            MovimientoDeDinero.Crear(
                LocalId, Banco.Id, fecha.AddHours(1), TiposDeMovimientoDeDinero.Egreso, CategoriasDeGasto.Servicios, 99_999_999.99m,
                OrigenesDeMovimientoDeDinero.Gasto, Guid.NewGuid(), "Luz; agua", null, fecha),
        };

        var bytes = CsvDeMovimientos.Generar(movimientos, new Dictionary<Guid, string> { [Efectivo.Id] = "Efectivo", [Banco.Id] = "Banco" });

        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        Assert.Equal(
            "Fecha;Cuenta;Tipo;Origen;Categoría;Descripción;Entró;Salió\r\n" +
            "09/12/2026 23:05;Efectivo;Entró;Reparación;Reparación;Reparación 1040;1234,50;\r\n" +
            "10/12/2026 00:05;Banco;Salió;Gasto;Servicios;\"Luz; agua\";;99999999,99\r\n",
            Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
    }

    /// <summary>Los mismos nombres que las pantallas (frontend, <c>nombreDeOrigen</c>).</summary>
    [Fact]
    public void El_csv_nombra_cada_origen_como_las_pantallas()
    {
        var nombres = new Dictionary<string, string>
        {
            ["reparacion"] = "Reparación",
            ["sena"] = "Seña",
            ["venta_celular"] = "Venta de celular",
            ["mostrador"] = "Mostrador",
            ["pedido_web"] = "Pedido web",
            ["compra"] = "Compra",
            ["gasto"] = "Gasto",
            ["retiro"] = "Retiro",
            ["transferencia"] = "Transferencia",
            ["cierre"] = "Al contar la plata",
            ["efectivo_inicial"] = "Efectivo inicial",
            ["compra_celular"] = "Compra de celular",
            ["arreglo_celular"] = "Arreglo de celular",
        };

        Assert.Equal(nombres.Keys.Order(), OrigenesDeMovimientoDeDinero.Todos.Order());
        Assert.All(nombres, n => Assert.Equal(n.Value, CsvDeMovimientos.NombreDeOrigen(n.Key)));
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-23", "Punto iOS - plata del 01-12-2026 al 23-12-2026.csv")]
    [InlineData("2026-12-23", "2026-12-23", "Punto iOS - plata del 23-12-2026.csv")]
    public void El_archivo_se_llama_con_las_fechas_como_se_leen(string desde, string hasta, string esperado) =>
        Assert.Equal(
            esperado,
            CsvDeMovimientos.NombreDeArchivo(
                DateOnly.Parse(desde, System.Globalization.CultureInfo.InvariantCulture),
                DateOnly.Parse(hasta, System.Globalization.CultureInfo.InvariantCulture)));
}
