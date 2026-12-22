using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>Datos bancarios del local para cobrar por transferencia: validadores, normalización y cambios auditables.</summary>
public class DatosParaTransferirTests
{
    private const string CbuValido = "2850590940090418135201";

    [Theory]
    [InlineData("2850590940090418135201", true)]
    [InlineData("0170099220000067797370", true)]
    [InlineData("285 0590 9400 9041 8135 201", true)]
    [InlineData("2850590940090418135202", false)]
    [InlineData("2850591940090418135201", false)]
    [InlineData("285059094009041813520", false)]
    [InlineData("28505909400904181352011", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Cbu_de_22_digitos_con_sus_dos_digitos_verificadores(string? cbu, bool valido) =>
        Assert.Equal(valido, DatosParaTransferir.CbuEsValido(cbu));

    [Theory]
    [InlineData("20123456786", true)]
    [InlineData("20-12345678-6", true)]
    [InlineData("30500010912", true)]
    [InlineData("20123456780", false)]
    [InlineData("2012345678", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Cuit_de_11_digitos_con_digito_verificador(string? cuit, bool valido) =>
        Assert.Equal(valido, DatosParaTransferir.CuitEsValido(cuit));

    [Fact]
    public void Cuit_cuyo_verificador_da_10_no_vale_con_ningun_digito() =>
        Assert.All(Enumerable.Range(0, 10), digito => Assert.False(DatosParaTransferir.CuitEsValido($"2000000001{digito}")));

    [Theory]
    [InlineData("punto.ios.mp", true)]
    [InlineData("PUNTO-IOS", true)]
    [InlineData(" punto.ios ", true)]
    [InlineData("abc12", false)]
    [InlineData("alias.demasiado.largo.x", false)]
    [InlineData("punto ios", false)]
    [InlineData("puntoñios", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Alias_de_6_a_20_letras_numeros_puntos_o_guiones(string? alias, bool valido) =>
        Assert.Equal(valido, DatosParaTransferir.AliasEsValido(alias));

    [Theory]
    [InlineData("20-12345678-6", "20123456786")]
    [InlineData(" 285 0590 ", "2850590")]
    [InlineData("sin números", null)]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void Normalizar_digitos_deja_solo_los_digitos(string? texto, string? esperado) =>
        Assert.Equal(esperado, DatosParaTransferir.NormalizarDigitos(texto));

    [Fact]
    public void Campos_invalidos_los_nombra_en_orden_y_el_cuit_es_opcional()
    {
        Assert.Equal(
            ["cbu", "banco"],
            DatosParaTransferir.CamposInvalidos("punto.ios", "2850590940090418135202", "Punto iOS SRL", "", null));
        Assert.Equal(["alias", "cbu", "titular", "banco"], DatosParaTransferir.CamposInvalidos(null, null, null, null, " "));
        Assert.Equal(["cuit"], DatosParaTransferir.CamposInvalidos("punto.ios", CbuValido, "Punto iOS SRL", "Macro", "20123456780"));
    }

    [Fact]
    public void Un_cuit_escrito_sin_digitos_no_se_toma_como_vacio() =>
        Assert.Equal(["cuit"], DatosParaTransferir.CamposInvalidos("punto.ios", CbuValido, "Punto iOS SRL", "Macro", "no tengo"));

    [Theory]
    [InlineData(2, 2, new[] { "titular" })]
    [InlineData(3, 2, new string[0])]
    [InlineData(100, 60, new string[0])]
    [InlineData(101, 61, new[] { "titular", "banco" })]
    [InlineData(3, 1, new[] { "banco" })]
    public void Titular_y_banco_respetan_sus_largos(int titular, int banco, string[] invalidos) =>
        Assert.Equal(
            invalidos,
            DatosParaTransferir.CamposInvalidos("punto.ios", CbuValido, new string('a', titular), new string('b', banco), null));

    [Fact]
    public void Normalizar_limpia_cada_dato_y_rechaza_los_invalidos()
    {
        Assert.Equal(
            new DatosParaTransferir("Punto.iOS", CbuValido, "Punto iOS SRL", "Banco Macro", "20123456786"),
            DatosParaTransferir.Normalizar(
                " Punto.iOS ", "285 0590 9400 9041 8135 201", "  Punto   iOS SRL ", " Banco  Macro ", "20-12345678-6"));
        Assert.Null(DatosParaTransferir.Normalizar("punto.ios", CbuValido, "Punto iOS SRL", "Macro", " ").Cuit);
        Assert.Throws<ArgumentException>(
            () => DatosParaTransferir.Normalizar("punto.ios", "2850590940090418135202", "Punto iOS SRL", "Macro", null));
    }

    [Fact]
    public void El_local_guarda_quita_y_registra_los_cambios()
    {
        var local = new Local(Guid.NewGuid(), "Punto iOS");
        Assert.Null(local.DatosParaTransferir);

        var cambios = local.CambiarDatosParaTransferir(
            DatosParaTransferir.Normalizar(" punto.ios ", "285 0590 9400 9041 8135 201", "Punto iOS SRL", "Macro", null));

        Assert.Equal(CbuValido, local.DatosParaTransferir!.Cbu);
        Assert.Equal("punto.ios", local.DatosParaTransferir.Alias);
        Assert.Equal(
            [
                new CambioDeCampo("transferencia_alias", null, "punto.ios"),
                new CambioDeCampo("transferencia_cbu", null, CbuValido),
                new CambioDeCampo("transferencia_titular", null, "Punto iOS SRL"),
                new CambioDeCampo("transferencia_banco", null, "Macro"),
            ],
            cambios);
        Assert.Empty(local.CambiarDatosParaTransferir(local.DatosParaTransferir));

        var conCuit = local.CambiarDatosParaTransferir(local.DatosParaTransferir with { Cuit = "20123456786" });
        Assert.Equal([new CambioDeCampo("transferencia_cuit", null, "20123456786")], conCuit);

        var quitados = local.CambiarDatosParaTransferir(null);
        Assert.Equal(
            ["transferencia_alias", "transferencia_cbu", "transferencia_titular", "transferencia_banco", "transferencia_cuit"],
            quitados.Select(c => c.Campo));
        Assert.All(quitados, c => Assert.Null(c.Nuevo));
        Assert.Null(local.DatosParaTransferir);
        Assert.Null(local.TransferenciaCuit);
        Assert.Empty(local.CambiarDatosParaTransferir(null));
    }

    [Fact]
    public void El_local_no_guarda_datos_invalidos_armados_a_mano()
    {
        var local = new Local(Guid.NewGuid(), "Punto iOS");

        Assert.Throws<ArgumentException>(() => local.CambiarDatosParaTransferir(
            new DatosParaTransferir("punto.ios", "2850590940090418135202", "Punto iOS SRL", "Macro", null)));
        Assert.Null(local.TransferenciaAlias);
        Assert.Null(local.DatosParaTransferir);
    }
}
