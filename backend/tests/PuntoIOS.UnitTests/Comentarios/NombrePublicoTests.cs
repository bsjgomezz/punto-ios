using PuntoIOS.Domain.Comentarios;

namespace PuntoIOS.UnitTests.Comentarios;

/// <summary>El nombre que se publica: nombre e inicial del apellido, nunca el apellido completo ni otro dato.</summary>
public class NombrePublicoTests
{
    [Theory]
    [InlineData("Ana", "Pérez", "Ana P.")]
    [InlineData("  Ana   María ", "  Pérez  García ", "Ana P.")]
    [InlineData("ana", "pérez", "Ana P.")]
    [InlineData("Íñigo", "ñandú", "Íñigo Ñ.")]
    [InlineData("Jose\u0301", "A\u0301lvarez", "José Á.")]
    [InlineData("Jean-Pierre", "de la Cruz", "Jean-Pierre D.")]
    [InlineData("D'Angelo", "Ruiz", "D'Angelo R.")]
    [InlineData("🔥Ana🔥", "🔥", "Ana")]
    [InlineData("🔥", "Pérez", "Cliente")]
    [InlineData("Ana", null, "Ana")]
    [InlineData("Ana", "   ", "Ana")]
    [InlineData(null, "Pérez", "Cliente")]
    [InlineData("   ", "", "Cliente")]
    [InlineData(null, null, "Cliente")]
    [InlineData("\u200B\u200B", "Pérez", "Cliente")]
    public void Nombre_e_inicial_del_apellido(string? nombre, string? apellido, string esperado) =>
        Assert.Equal(esperado, NombrePublico.Desde(nombre, apellido));

    [Theory]
    [InlineData("Ana Pérez", null, "Ana P.")] // el nombre que informa Google trae el apellido adentro
    [InlineData("Ana María Pérez", null, "Ana P.")]
    [InlineData("Ana Pérez", "Pérez", "Ana P.")]
    [InlineData("Pérez Ana", "perez", "Ana P.")]
    [InlineData("ana.perez@gmail.com", null, "Cliente")]
    [InlineData("ana.perez", null, "Ana")]
    [InlineData("3498123456", "Pérez", "Cliente")]
    [InlineData("Ana 3498123456", "Pérez", "Ana P.")]
    [InlineData("www.sitio.com", "Pérez", "Cliente")]
    [InlineData("https://sitio.com", "Pérez", "Cliente")]
    public void Nunca_se_escapa_el_apellido_ni_un_dato_de_contacto(string? nombre, string? apellido, string esperado) =>
        Assert.Equal(esperado, NombrePublico.Desde(nombre, apellido));

    [Fact]
    public void Un_nombre_larguisimo_entra_en_la_columna() =>
        Assert.True(NombrePublico.Desde(new string('a', 100), "Pérez").Length <= NombrePublico.LargoMaximo);

    [Fact]
    public void Sin_nombre_usable_se_prueba_con_el_siguiente()
    {
        Assert.Equal("Ana P.", NombrePublico.PrimeroUsable((null, null), ("Ana", "Pérez")));
        Assert.Equal("Luz G.", NombrePublico.PrimeroUsable(("Luz", "Gómez"), ("Ana", "Pérez")));
        Assert.Equal("Cliente", NombrePublico.PrimeroUsable((null, null)));
    }
}
