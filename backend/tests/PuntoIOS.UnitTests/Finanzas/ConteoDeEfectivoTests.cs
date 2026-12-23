using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.UnitTests.Finanzas;

public class ConteoDeEfectivoTests
{
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid CuentaId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();
    private static readonly DateTimeOffset Ahora = new(2026, 12, 23, 23, 10, 0, TimeSpan.Zero);

    private static ConteoDeEfectivo Contar(decimal esperado, decimal contado, bool esInicial = false, string? nota = null) =>
        ConteoDeEfectivo.Contar(LocalId, CuentaId, esperado, contado, esInicial, nota, UsuarioId, Ahora);

    [Theory]
    [InlineData(31_000, 31_000, 0, null)]
    [InlineData(31_000, 31_500.50, 500.50, TiposDeMovimientoDeDinero.Ingreso)]
    [InlineData(31_000, 30_999.99, -0.01, TiposDeMovimientoDeDinero.Egreso)]
    [InlineData(31_000, 0, -31_000, TiposDeMovimientoDeDinero.Egreso)]
    [InlineData(-2_000, 0, 2_000, TiposDeMovimientoDeDinero.Ingreso)]
    [InlineData(-2_000, 500, 2_500, TiposDeMovimientoDeDinero.Ingreso)]
    public void La_diferencia_es_lo_contado_menos_lo_esperado_y_el_ajuste_deja_el_saldo_en_lo_contado(
        decimal esperado, decimal contado, decimal diferencia, string? tipo)
    {
        foreach (var esInicial in new[] { false, true })
        {
            var conteo = Contar(esperado, contado, esInicial, " Vuelto ");
            var ajuste = conteo.Ajuste();

            Assert.Equal(
                (esperado, contado, diferencia, esInicial, "Vuelto", (Guid?)UsuarioId, Ahora),
                (conteo.Esperado, conteo.Contado, conteo.Diferencia, conteo.EsInicial, conteo.Nota, conteo.UsuarioId, conteo.Fecha));
            Assert.Equal(tipo, ajuste?.Tipo);
            Assert.Equal(contado, esperado + (ajuste?.EfectoSobreSaldo ?? 0m));
            if (ajuste is not null)
            {
                Assert.Equal(
                    esInicial
                        ? (OrigenesDeMovimientoDeDinero.EfectivoInicial, CategoriasDeMovimientoDeDinero.EfectivoInicial)
                        : (OrigenesDeMovimientoDeDinero.Cierre, CategoriasDeMovimientoDeDinero.AjusteDeCaja),
                    (ajuste.Origen, ajuste.Categoria));
                Assert.Equal(
                    (LocalId, CuentaId, conteo.Id, "Vuelto", (Guid?)UsuarioId, Ahora, Ahora),
                    (ajuste.LocalId, ajuste.CuentaId, ajuste.OrigenId, ajuste.Descripcion, ajuste.UsuarioId, ajuste.Fecha, ajuste.CreadoEn));
            }
        }
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1_234.5, true)]
    [InlineData(99_999_999.99, true)]
    [InlineData(-0.01, false)]
    [InlineData(1.005, false)]
    [InlineData(100_000_000, false)]
    public void Se_cuenta_de_cero_al_maximo_con_dos_decimales(decimal contado, bool valido)
    {
        Assert.Equal(valido, ConteoDeEfectivo.ContadoEsValido(contado));
        if (!valido)
        {
            Assert.Throws<ArgumentException>(() => Contar(0m, contado));
        }
    }

    [Fact]
    public void La_nota_nunca_es_obligatoria_y_admite_hasta_300()
    {
        Assert.Null(Contar(10m, 5m, nota: "   ").Nota);
        Assert.Null(Contar(10m, 5m).Nota);
        Assert.Equal("x", Contar(10m, 5m, nota: "x").Nota);
        Assert.True(ConteoDeEfectivo.NotaEsValida($"  {new string('x', 300)}  "));
        Assert.False(ConteoDeEfectivo.NotaEsValida(new string('x', 301)));
        Assert.Throws<ArgumentException>(() => Contar(10m, 5m, nota: new string('x', 301)));
    }
}
