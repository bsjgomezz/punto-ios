using System.Diagnostics;
using PuntoIOS.Domain.Comentarios;

namespace PuntoIOS.UnitTests.Comentarios;

/// <summary>Qué texto se acepta en un comentario, cómo queda guardado y qué cuenta como enlace.</summary>
public class TextoDeComentarioTests
{
    private const string Familia = "👨‍👩‍👧‍👦";

    [Theory]
    [InlineData("  Muy buena atención  ", "Muy buena atención")]
    [InlineData("Rápido\r\ny\tprolijo   siempre", "Rápido\ny prolijo siempre")]
    [InlineData("Primero\n\n\n\n\nsegundo", "Primero\n\nsegundo")]
    [InlineData("Muy\u200B buena\u202E atención\u0000", "Muy buena atención")]
    [InlineData("Volvería\u00A0\u3000siempre", "Volvería siempre")]
    [InlineData("<b>Muy bueno</b> & rápido", "<b>Muy bueno</b> & rápido")]
    [InlineData("Atencio\u0301n excelente", "Atención excelente")]
    public void Limpia_espacios_e_invisibles_y_deja_el_resto_como_texto_plano(string escrito, string guardado)
    {
        Assert.Equal(guardado, TextoDeComentario.Limpiar(escrito));
        Assert.True(TextoDeComentario.EsValido(TextoDeComentario.Limpiar(escrito)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("              ")]
    [InlineData("\n\n\n\n\n\n\n\n\n\n\n\n")]
    [InlineData("\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B")]
    [InlineData("\u3164\u3164\u3164\u3164\u3164\u3164\u3164\u3164\u3164\u3164\u3164\u3164")]
    [InlineData("\u2800\u2800\u2800\u2800\u2800\u2800\u2800\u2800\u2800\u2800\u2800\u2800")]
    [InlineData("\uFE0F\uFE0F\uFE0F\uFE0F\uFE0F\uFE0F\uFE0F\uFE0F\uFE0F\uFE0F\uFE0F\uFE0F")]
    [InlineData(". . . . . . . . . . . .")]
    [InlineData("..................")]
    [InlineData("aaaaaaaaaaaaaaa")]
    [InlineData("a              b")]
    [InlineData("a\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200Bb")]
    [InlineData("Muy bueno")]
    public void Rechaza_lo_vacio_lo_invisible_lo_repetido_y_lo_corto(string? escrito) =>
        Assert.False(TextoDeComentario.EsValido(TextoDeComentario.Limpiar(escrito)));

    [Fact]
    public void Cuenta_los_caracteres_que_se_ven()
    {
        // 9 y 10 a la vista; la familia es un solo carácter aunque ocupe 11 unidades.
        Assert.False(TextoDeComentario.EsValido(TextoDeComentario.Limpiar("Genial " + Familia + "!")));
        Assert.True(TextoDeComentario.EsValido(TextoDeComentario.Limpiar("Genial " + Familia + "!!")));
        Assert.Equal("Genial " + Familia + "!!", TextoDeComentario.Limpiar("Genial " + Familia + "!!"));

        var justo = string.Concat(Enumerable.Repeat("á😀", 250));
        Assert.Equal(500, TextoDeComentario.Largo(justo));
        Assert.True(TextoDeComentario.EsValido(TextoDeComentario.Limpiar(justo)));
        Assert.False(TextoDeComentario.EsValido(TextoDeComentario.Limpiar(justo + "x")));
    }

    [Fact]
    public void Un_caracter_no_puede_esconder_un_texto_enorme()
    {
        // Tildes apiladas: la que se une a la letra y dos más.
        Assert.Equal("Buê\u0302\u0302no", TextoDeComentario.Limpiar("Bue" + new string('\u0302', 300) + "no"));

        // Una cadena de emojis unidos es un solo carácter: la frena el tope de lo que se guarda.
        var cadena = "Excelente todo " + string.Concat(Enumerable.Repeat("👨‍", 3_000)) + "👨";
        Assert.False(TextoDeComentario.EsValido(TextoDeComentario.Limpiar(cadena)));

        // Medio emoji suelto (UTF-16 roto) no rompe nada.
        Assert.Equal("Muy buena atención", TextoDeComentario.Limpiar("Muy buena\uD83D atención"));
    }

    [Theory]
    [InlineData("Miren https://sitio-raro.xyz/promo")]
    [InlineData("Miren HTTP://sitio")]
    [InlineData("Entren a www.sitio.algo ya")]
    [InlineData("Entren a WWW.sitio ya")]
    [InlineData("Compren en sitio.com que conviene")]
    [InlineData("Compren en SITIO.COM.AR que conviene")]
    [InlineData("Compren en mi-sitio.com.ar/ofertas")]
    [InlineData("(sitio.net)")]
    [InlineData("Escribime a ana@gmail.com por favor")]
    [InlineData("Escribime por wa.me/5493498123456")]
    [InlineData("Escribime por t.me/ana")]
    [InlineData("Miren bit.ly/3abc y listo")]
    [InlineData("Miren mitienda.online y listo")]
    [InlineData("Miren algo.es/promo y listo")]
    [InlineData("Miren sitio\u200B.com y listo")]
    [InlineData("Miren sitio．com y listo")]
    public void Reconoce_enlaces_con_y_sin_http(string texto) =>
        Assert.True(TextoDeComentario.TieneEnlace(TextoDeComentario.Limpiar(texto)));

    [Theory]
    [InlineData("Me arreglaron el iPhone.Excelente atención")]
    [InlineData("Me cobraron 10.000 pesos, menos que en otros")]
    [InlineData("Pagué 1.250.000,50 y quedó perfecto")]
    [InlineData("Quedó perfecto.es muy buena la atención")]
    [InlineData("Un genio.me atendió en el día")]
    [InlineData("Quedó impecable.no lo puedo creer")]
    [InlineData("Muy bueno.Online también responden")]
    [InlineData("Compré el iPhone 14.pro max")]
    [InlineData("Los sigo en @punto.ios_ hace rato")]
    [InlineData("Excelente...muy recomendable")]
    [InlineData("Volví a las 18.30 y ya estaba")]
    [InlineData("Gracias.Comentario aparte, muy amables")]
    [InlineData("La batería y/o la pantalla, todo bien")]
    [InlineData("Atienden de 9 a 13 hs. y de 17 a 20 hs.")]
    public void No_confunde_puntos_ni_numeros_con_enlaces(string texto) =>
        Assert.False(TextoDeComentario.TieneEnlace(TextoDeComentario.Limpiar(texto)));

    [Fact]
    public void Un_texto_gigante_se_rechaza_enseguida()
    {
        var reloj = Stopwatch.StartNew();
        Assert.False(TextoDeComentario.EsValido(TextoDeComentario.Limpiar(new string('a', 5_000_000) + "b")));
        Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(2), $"Tardó {reloj.Elapsed}.");
    }
}
