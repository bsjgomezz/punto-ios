using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.UnitTests.Identidad;

public class SolicitudAccesoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Ana Pérez ", "Ana Pérez")]
    public void El_nombre_se_normaliza(string? nombre, string? esperado)
    {
        Assert.Equal(esperado, SolicitudAcceso.NormalizarNombre(nombre));
    }

    [Fact]
    public void El_nombre_se_recorta_al_largo_maximo_y_el_uid_es_obligatorio()
    {
        var solicitud = SolicitudAcceso.Registrar("uid-1", "A@B.com", false, new string('x', 300), Ahora);

        Assert.Equal("a@b.com", solicitud.Email);
        Assert.Equal(SolicitudAcceso.LargoMaximoNombre, solicitud.Nombre!.Length);
        Assert.Throws<ArgumentException>(() => SolicitudAcceso.Registrar(" ", "a@b.com", true, null, Ahora));
        Assert.Throws<ArgumentException>(() => SolicitudAcceso.Registrar("uid-1", " ", true, null, Ahora));
    }
}
