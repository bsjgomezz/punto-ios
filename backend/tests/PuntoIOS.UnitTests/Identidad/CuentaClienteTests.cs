using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.UnitTests.Identidad;

public class CuentaClienteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void El_email_puede_faltar_y_queda_vacio(string? email)
    {
        var cuenta = CuentaCliente.Crear("uid-x", email!, true, null, Ahora);

        Assert.Equal(string.Empty, cuenta.Email);
        Assert.Equal(7, cuenta.Id.Version);
        Assert.Equal(Ahora, cuenta.CreadaEn);
        Assert.Equal(Ahora, cuenta.UltimoIngresoEn);
    }

    [Fact]
    public void Normaliza_email_y_nombre_y_recorta_el_nombre_a_100()
    {
        var cuenta = CuentaCliente.Crear("uid-x", "  Ana@Taller.com ", false, new string('x', 150), Ahora);

        Assert.Equal("ana@taller.com", cuenta.Email);
        Assert.Equal(100, cuenta.Nombre!.Length);
        Assert.False(cuenta.EmailVerificado);
    }

    [Fact]
    public void Difiere_y_refresca_sin_cambiar_la_fecha_de_creacion()
    {
        var cuenta = CuentaCliente.Crear("uid-x", "ana@taller.com", false, null, Ahora);

        Assert.False(cuenta.Difiere(" ANA@taller.com ", false, "   "));
        Assert.True(cuenta.Difiere("ana@taller.com", true, "Ana"));

        cuenta.Refrescar("otro@taller.com", true, "Ana", Ahora.AddMinutes(10));
        Assert.Equal("otro@taller.com", cuenta.Email);
        Assert.Equal("Ana", cuenta.Nombre);
        Assert.Equal(Ahora, cuenta.CreadaEn);
        Assert.Equal(Ahora.AddMinutes(10), cuenta.UltimoIngresoEn);
    }

    [Fact]
    public void RegistrarIngreso_actualiza_solo_el_ultimo_ingreso()
    {
        var cuenta = CuentaCliente.Crear("uid-x", "a@b.com", true, "A", Ahora);

        cuenta.RegistrarIngreso(Ahora.AddDays(1));

        Assert.Equal(Ahora, cuenta.CreadaEn);
        Assert.Equal(Ahora.AddDays(1), cuenta.UltimoIngresoEn);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void El_uid_es_obligatorio(string? uid)
    {
        Assert.Throws<ArgumentException>(() => CuentaCliente.Crear(uid!, "a@b.com", true, null, Ahora));
    }
}
