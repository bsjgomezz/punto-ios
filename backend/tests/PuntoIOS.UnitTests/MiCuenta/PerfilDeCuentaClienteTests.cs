using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.UnitTests.MiCuenta;

/// <summary>S23.8: perfil, foto y vínculo de la cuenta de cliente (dominio).</summary>
public class PerfilDeCuentaClienteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private static CuentaCliente Cuenta(string? nombre = "Ana Firebase") =>
        CuentaCliente.Crear("uid-ana", "ana@x.com", true, nombre, Ahora);

    [Fact]
    public void ActualizarPerfil_guarda_los_datos_recortados_y_devuelve_solo_lo_que_cambio()
    {
        var cuenta = Cuenta();

        var cambios = cuenta.ActualizarPerfil(
            "  Ana ", " Pérez ", " +54 9 3498 12-3456 ", " San Justo ", " Santa_Fe ", Ahora.AddMinutes(1));

        Assert.Equal("Ana", cuenta.Nombre);
        Assert.Equal("Pérez", cuenta.Apellido);
        Assert.Equal("+54 9 3498 12-3456", cuenta.Telefono);
        Assert.Equal("San Justo", cuenta.Localidad);
        Assert.Equal("santa_fe", cuenta.Provincia);
        Assert.Equal(Ahora.AddMinutes(1), cuenta.PerfilEditadoEn);
        Assert.Equal(
            new[]
            {
                new CambioDeCampo("nombre", "Ana Firebase", "Ana"),
                new CambioDeCampo("apellido", null, "Pérez"),
                new CambioDeCampo("telefono", null, "+54 9 3498 12-3456"),
                new CambioDeCampo("localidad", null, "San Justo"),
                new CambioDeCampo("provincia", null, "santa_fe"),
            },
            cambios);

        // Los opcionales vacíos quedan en null; lo que no cambia no figura.
        var segundos = cuenta.ActualizarPerfil("Ana", "Pérez", "  ", "", null, Ahora.AddMinutes(2));
        Assert.Null(cuenta.Telefono);
        Assert.Null(cuenta.Localidad);
        Assert.Null(cuenta.Provincia);
        Assert.Equal(new[] { "telefono", "localidad", "provincia" }, segundos.Select(c => c.Campo));
        Assert.Equal(Ahora.AddMinutes(2), cuenta.PerfilEditadoEn);
    }

    [Fact]
    public void Guardar_sin_cambios_no_devuelve_cambios_pero_marca_el_perfil_como_editado()
    {
        var cuenta = Cuenta("Ana");

        var cambios = cuenta.ActualizarPerfil("Ana", "Pérez", null, null, null, Ahora);
        var repetidos = cuenta.ActualizarPerfil("Ana", "Pérez", null, null, null, Ahora.AddDays(1));

        Assert.Single(cambios);
        Assert.Empty(repetidos);
        Assert.Equal(Ahora.AddDays(1), cuenta.PerfilEditadoEn);
    }

    [Theory]
    [InlineData(null, "Pérez", null, null, null, "nombre")]
    [InlineData("   ", "Pérez", null, null, null, "nombre")]
    [InlineData("N61", "Pérez", null, null, null, "nombre")]
    [InlineData("Ana", null, null, null, null, "apellido")]
    [InlineData("Ana", "", null, null, null, "apellido")]
    [InlineData("Ana", "A61", null, null, null, "apellido")]
    [InlineData("Ana", "Pérez", "123 4567", null, null, "telefono")]
    [InlineData("Ana", "Pérez", "sin números", null, null, "telefono")]
    [InlineData("Ana", "Pérez", "T31", null, null, "telefono")]
    [InlineData("Ana", "Pérez", null, "L81", null, "localidad")]
    [InlineData("Ana", "Pérez", null, null, "narnia", "provincia")]
    [InlineData("Ana", "Pérez", null, null, "santa fe", "provincia")]
    public void CampoInvalidoDelPerfil_devuelve_el_primer_campo_que_no_cumple(
        string? nombre, string? apellido, string? telefono, string? localidad, string? provincia, string esperado)
    {
        nombre = Largo(nombre);
        apellido = Largo(apellido);
        telefono = Largo(telefono);
        localidad = Largo(localidad);

        Assert.Equal(esperado, CuentaCliente.CampoInvalidoDelPerfil(nombre, apellido, telefono, localidad, provincia));
        var cuenta = Cuenta();
        var ex = Assert.Throws<ArgumentException>(
            () => cuenta.ActualizarPerfil(nombre, apellido, telefono, localidad, provincia, Ahora));
        Assert.Equal(esperado, ex.ParamName);
        Assert.Null(cuenta.PerfilEditadoEn);
    }

    [Fact]
    public void Los_limites_exactos_son_validos()
    {
        Assert.Null(CuentaCliente.CampoInvalidoDelPerfil(
            new string('n', 60), new string('a', 60), "1234-5678" + new string(' ', 21), new string('l', 80), "caba"));
        Assert.Null(CuentaCliente.CampoInvalidoDelPerfil("Ana", "Pérez", "12345678", null, "tierra_del_fuego"));
        Assert.Null(CuentaCliente.CampoInvalidoDelPerfil("Ana", "Pérez", null, null, null));
    }

    [Fact]
    public void Despues_de_editar_el_perfil_Firebase_ya_no_pisa_el_nombre()
    {
        var cuenta = Cuenta("Ana Firebase");
        Assert.True(cuenta.Difiere("ana@x.com", true, "Otro nombre"));

        cuenta.ActualizarPerfil("Anita", "Pérez", null, null, null, Ahora);

        Assert.False(cuenta.Difiere("ana@x.com", true, "Otro nombre"));
        Assert.True(cuenta.Difiere("nuevo@x.com", true, "Otro nombre"));
        cuenta.Refrescar("nuevo@x.com", false, "Otro nombre", Ahora.AddHours(1));
        Assert.Equal("Anita", cuenta.Nombre);
        Assert.Equal("nuevo@x.com", cuenta.Email);
        Assert.False(cuenta.EmailVerificado);
        Assert.Equal(Ahora.AddHours(1), cuenta.UltimoIngresoEn);
    }

    [Fact]
    public void Antes_de_editar_el_perfil_Refrescar_sigue_tomando_el_nombre_de_Firebase()
    {
        var cuenta = Cuenta("Ana Firebase");

        cuenta.Refrescar("ana@x.com", true, "Ana Nueva", Ahora.AddHours(1));

        Assert.Equal("Ana Nueva", cuenta.Nombre);
        Assert.Null(cuenta.PerfilEditadoEn);
    }

    [Fact]
    public void CambiarFoto_devuelve_la_clave_anterior_y_QuitarFoto_la_deja_sin_foto()
    {
        var cuenta = Cuenta();
        Assert.False(cuenta.TieneFoto);

        Assert.Null(cuenta.CambiarFoto("cuentas/1/a.png", Ahora));
        Assert.True(cuenta.TieneFoto);
        Assert.Equal(Ahora, cuenta.FotoActualizadaEn);

        Assert.Equal("cuentas/1/a.png", cuenta.CambiarFoto("cuentas/1/b.jpg", Ahora.AddMinutes(5)));
        Assert.Equal("cuentas/1/b.jpg", cuenta.FotoClave);
        Assert.Equal(Ahora.AddMinutes(5), cuenta.FotoActualizadaEn);

        Assert.Equal("cuentas/1/b.jpg", cuenta.QuitarFoto());
        Assert.False(cuenta.TieneFoto);
        Assert.Null(cuenta.FotoActualizadaEn);
        Assert.Null(cuenta.QuitarFoto());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("larga")]
    public void CambiarFoto_exige_una_clave_valida(string clave)
    {
        var cuenta = Cuenta();
        var valor = clave == "larga" ? new string('x', CuentaCliente.LargoMaximoFotoClave + 1) : clave;

        Assert.Throws<ArgumentException>(() => cuenta.CambiarFoto(valor, Ahora));
        Assert.False(cuenta.TieneFoto);
    }

    [Fact]
    public void Vincular_y_desvincular()
    {
        var cuenta = Cuenta();
        var ficha = Guid.NewGuid();

        cuenta.Vincular(ficha, Ahora);
        Assert.True(cuenta.EstaVinculada);
        Assert.Equal(ficha, cuenta.ClienteId);
        Assert.Equal(Ahora, cuenta.VinculadaEn);

        // La misma ficha otra vez no cambia nada; otra ficha sin desvincular es un error.
        cuenta.Vincular(ficha, Ahora.AddDays(1));
        Assert.Equal(Ahora, cuenta.VinculadaEn);
        Assert.Throws<InvalidOperationException>(() => cuenta.Vincular(Guid.NewGuid(), Ahora));
        Assert.Throws<ArgumentException>(() => cuenta.Vincular(Guid.Empty, Ahora));

        Assert.Equal(ficha, cuenta.Desvincular());
        Assert.False(cuenta.EstaVinculada);
        Assert.Null(cuenta.VinculadaEn);
        Assert.Null(cuenta.Desvincular());
    }

    [Fact]
    public void El_catalogo_de_provincias_tiene_las_23_y_CABA_en_orden()
    {
        Assert.Equal(24, Provincias.Catalogo.Count);
        Assert.Equal("buenos_aires", Provincias.Catalogo[0].Codigo);
        Assert.Equal("caba", Provincias.Catalogo[1].Codigo);
        Assert.Equal("tucuman", Provincias.Catalogo[^1].Codigo);
        Assert.Equal(24, Provincias.Catalogo.Select(p => p.Codigo).Distinct().Count());
        Assert.Equal("Córdoba", Provincias.Nombre("cordoba"));
        Assert.Equal("Ciudad Autónoma de Buenos Aires", Provincias.Nombre("caba"));
        Assert.True(Provincias.Existe("santiago_del_estero"));
        Assert.False(Provincias.Existe("Santa_Fe"));
        Assert.Null(Provincias.Nombre(null));
        Assert.Null(Provincias.Nombre("narnia"));
        Assert.All(Provincias.Catalogo, p => Assert.True(p.Codigo.Length <= Provincias.LargoMaximoCodigo));
    }

    /// <summary>"N61" → 61 caracteres, "T31" → 31 dígitos, etc.; el resto queda igual.</summary>
    private static string? Largo(string? valor) =>
        valor is { Length: 3 } && char.IsAsciiLetterUpper(valor[0]) && int.TryParse(valor[1..], out var largo)
            ? new string(valor[0] == 'T' ? '1' : 'x', largo)
            : valor;
}
