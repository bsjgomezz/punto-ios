using PuntoIOS.Domain.Testeos;

namespace PuntoIOS.UnitTests.Testeos;

public class TesteoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 27, 15, 0, 0, TimeSpan.Zero);

    private static Testeo Nuevo() => Testeo.Iniciar(
        Guid.NewGuid(), OrigenesDeTesteo.Canje, Guid.NewGuid(), "iPhone 13 128 GB", new string('a', 64), null, Ahora);

    [Fact]
    public void El_codigo_generado_se_reconoce_aunque_se_escriba_con_guiones_y_minusculas()
    {
        var codigo = CodigoDeTesteo.Generar();

        Assert.Equal(CodigoDeTesteo.Largo, codigo.Length);
        Assert.Equal(codigo, CodigoDeTesteo.Normalizar($" {codigo[..5].ToLowerInvariant()}-{codigo[5..]} "));
        Assert.NotEqual(codigo, CodigoDeTesteo.Generar());
    }

    [Fact]
    public void El_codigo_corrige_las_letras_que_se_confunden() =>
        Assert.Equal("1100ABCDEF", CodigoDeTesteo.Normalizar("ilo0abcdef"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABC")]
    [InlineData("ABCDEFGHJKM")]
    [InlineData("ABCDE*GHJK")]
    public void Un_texto_que_no_puede_ser_un_codigo_da_null(string? texto) => Assert.Null(CodigoDeTesteo.Normalizar(texto));

    [Fact]
    public void Vence_a_las_dos_horas()
    {
        var testeo = Nuevo();

        Assert.False(testeo.Vencido(Ahora.AddMinutes(119)));
        Assert.True(testeo.Vencido(Ahora.AddHours(2)));
    }

    [Fact]
    public void Lo_que_no_se_mando_queda_sin_probar_y_en_el_orden_del_catalogo()
    {
        var testeo = Nuevo();

        testeo.Completar([new("microfono", ResultadosDePrueba.Falla), new("tactil", ResultadosDePrueba.Anda)], "Nota", Ahora);

        Assert.Equal(PruebasDeTesteo.Catalogo.Select(p => p.Codigo), testeo.Resultados.Select(r => r.Codigo));
        Assert.Equal(ResultadosDePrueba.Anda, testeo.Resultados.Single(r => r.Codigo == "tactil").Resultado);
        Assert.Equal(ResultadosDePrueba.Falla, testeo.Resultados.Single(r => r.Codigo == "microfono").Resultado);
        Assert.Equal(12, testeo.Resultados.Count(r => r.Resultado == ResultadosDePrueba.SinProbar));
        Assert.Equal(Ahora, testeo.CompletadoEn);
    }

    [Fact]
    public void No_se_completa_dos_veces()
    {
        var testeo = Nuevo();
        testeo.Completar([new("tactil", ResultadosDePrueba.Anda)], null, Ahora);

        Assert.Throws<InvalidOperationException>(() => testeo.Completar([], null, Ahora));
    }

    [Fact]
    public void El_origen_tiene_que_existir() => Assert.Throws<ArgumentException>(() => Testeo.Iniciar(
        Guid.NewGuid(), "pedido", Guid.NewGuid(), "iPhone", new string('a', 64), null, Ahora));
}
