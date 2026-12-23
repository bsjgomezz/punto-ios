using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Reparaciones;

public class VencimientoDeGarantiaTests
{
    [Theory]
    [InlineData("2026-12-22T15:00:00-03:00")]
    [InlineData("2026-12-22T23:30:00-03:00")]
    [InlineData("2026-12-23T02:30:00+00:00")]
    [InlineData("2026-12-22T00:00:00-03:00")]
    public void Cuenta_desde_el_dia_de_Argentina_tambien_de_noche(string ahora) =>
        Assert.Equal(new DateOnly(2027, 1, 21), OpcionesDeGarantia.VenceEn(30, DateTimeOffset.Parse(ahora, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Sin_garantia_no_vence() => Assert.Null(OpcionesDeGarantia.VenceEn(null, DateTimeOffset.UnixEpoch));
}
