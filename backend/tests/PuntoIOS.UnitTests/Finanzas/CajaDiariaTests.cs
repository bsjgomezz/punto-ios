using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.UnitTests.Finanzas;

public class CajaDiariaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 18, 21, 0, 0, TimeSpan.Zero);

    private static CajaDiaria Abierta(decimal inicial = 10_000m) =>
        CajaDiaria.Abrir(Guid.NewGuid(), Guid.NewGuid(), inicial, Guid.NewGuid(), Ahora.AddHours(-10));

    [Theory]
    [InlineData(10_000, 25_000, 4_000, 31_000)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(5_000.50, 1_000.25, 6_000.75, 0)]
    [InlineData(1_000, 0, 3_000, -2_000)]
    public void El_esperado_es_inicial_mas_ingresos_menos_egresos(decimal inicial, decimal ingresos, decimal egresos, decimal esperado) =>
        Assert.Equal(esperado, CajaDiaria.CalcularEsperado(inicial, ingresos, egresos));

    [Fact]
    public void Cerrar_sin_diferencia_no_deja_ajuste_y_la_nota_es_opcional()
    {
        var caja = Abierta();
        var cerradoPor = Guid.NewGuid();

        var ajuste = caja.Cerrar(31_000m, 25_000m, 4_000m, null, cerradoPor, Ahora);

        Assert.Null(ajuste);
        Assert.Equal(
            (EstadosDeCajaDiaria.Cerrada, 31_000m, (decimal?)31_000m, (decimal?)0m, (string?)null, (Guid?)cerradoPor, (DateTimeOffset?)Ahora),
            (caja.Estado, caja.EfectivoContado!.Value, caja.Esperado, caja.Diferencia, caja.NotaCierre, caja.CerradaPorUsuarioId, caja.CerradaEn));
        Assert.False(caja.EstaAbierta);
    }

    [Fact]
    public void Un_sobrante_es_un_ingreso_por_la_diferencia()
    {
        var caja = Abierta();

        var ajuste = caja.Cerrar(31_500.50m, 25_000m, 4_000m, "  Vuelto de más del cliente  ", null, Ahora);

        Assert.Equal(new AjusteDeCierre(TiposDeMovimientoDeDinero.Ingreso, 500.50m), ajuste);
        Assert.Equal(500.50m, caja.Diferencia);
        Assert.Equal("Vuelto de más del cliente", caja.NotaCierre);
    }

    [Fact]
    public void Un_faltante_es_un_egreso_por_el_valor_absoluto()
    {
        var caja = Abierta();

        var ajuste = caja.Cerrar(30_000m, 25_000m, 4_000m, "Faltan mil", null, Ahora);

        Assert.Equal(new AjusteDeCierre(TiposDeMovimientoDeDinero.Egreso, 1_000m), ajuste);
        Assert.Equal(-1_000m, caja.Diferencia);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(0.01, TiposDeMovimientoDeDinero.Ingreso)]
    [InlineData(-0.01, TiposDeMovimientoDeDinero.Egreso)]
    public void La_direccion_del_ajuste_sale_del_signo_de_la_diferencia(decimal diferencia, string? tipo)
    {
        var ajuste = CajaDiaria.AjusteParaDiferencia(diferencia);

        Assert.Equal(tipo, ajuste?.Tipo);
        if (ajuste is not null)
        {
            Assert.Equal(Math.Abs(diferencia), ajuste.Monto);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Con_diferencia_la_nota_es_obligatoria(string? nota)
    {
        var caja = Abierta();

        Assert.Throws<ArgumentException>(() => caja.Cerrar(1m, 0m, 0m, nota, null, Ahora));
        Assert.True(caja.EstaAbierta);
    }

    [Fact]
    public void Una_caja_cerrada_no_se_vuelve_a_cerrar()
    {
        var caja = Abierta(0m);
        caja.Cerrar(0m, 0m, 0m, null, null, Ahora);

        Assert.Throws<InvalidOperationException>(() => caja.Cerrar(0m, 0m, 0m, null, null, Ahora));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.005)]
    [InlineData(100_000_000)]
    public void Montos_negativos_con_mas_de_dos_decimales_o_sobre_el_maximo_no_son_validos(decimal monto)
    {
        Assert.False(CajaDiaria.MontoEsValido(monto));
        Assert.Throws<ArgumentException>(() => Abierta(monto));
        Assert.Throws<ArgumentException>(() => Abierta().Cerrar(monto, 0m, 0m, "Nota de cierre", null, Ahora));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(99_999_999.99, true)]
    [InlineData(1_234.5, true)]
    public void Cero_y_hasta_el_maximo_son_validos(decimal monto, bool valido) => Assert.Equal(valido, CajaDiaria.MontoEsValido(monto));

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("ab", false)]
    [InlineData("abc", true)]
    public void La_nota_si_viene_tiene_de_3_a_300(string? nota, bool valida) => Assert.Equal(valida, CajaDiaria.NotaEsValida(nota));

    [Fact]
    public void La_nota_de_mas_de_300_no_es_valida() => Assert.False(CajaDiaria.NotaEsValida(new string('x', 301)));
}
