using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.UnitTests.Clientes;

/// <summary>S23.8b: dominio de la ficha anulada y del traspaso del código de seguimiento.</summary>
public class AnulacionDeFichaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private static Cliente Ficha(string nombre = "Ana", string apellido = "Pérez") =>
        Cliente.Registrar(LocalId, nombre, apellido, "3498 111111", null, null, null, null, Ahora.AddDays(-10));

    [Fact]
    public void Anular_marca_la_ficha_con_quien_cuando_y_la_ficha_que_la_reemplaza()
    {
        var vieja = Ficha();
        var nueva = Ficha();

        vieja.Anular(nueva.Id, UsuarioId, Ahora);

        Assert.True(vieja.EstaAnulada);
        Assert.Equal(Ahora, vieja.AnuladaEn);
        Assert.Equal(UsuarioId, vieja.AnuladaPorUsuarioId);
        Assert.Equal(nueva.Id, vieja.ReemplazadaPorClienteId);
        Assert.False(nueva.EstaAnulada);
    }

    [Fact]
    public void No_se_puede_anular_dos_veces_ni_reemplazar_por_si_misma_ni_por_un_id_vacio()
    {
        var vieja = Ficha();

        Assert.Throws<ArgumentException>(() => vieja.Anular(vieja.Id, UsuarioId, Ahora));
        Assert.Throws<ArgumentException>(() => vieja.Anular(Guid.Empty, UsuarioId, Ahora));

        vieja.Anular(Guid.NewGuid(), UsuarioId, Ahora);
        Assert.Throws<InvalidOperationException>(() => vieja.Anular(Guid.NewGuid(), UsuarioId, Ahora));
    }

    [Fact]
    public void Una_ficha_anulada_no_se_edita_ni_recibe_codigo()
    {
        var vieja = Ficha();
        vieja.Anular(Guid.NewGuid(), UsuarioId, Ahora);

        Assert.Throws<InvalidOperationException>(() => vieja.Actualizar("Ana", "Gómez", "3498 111111", null, null, null));
        Assert.Throws<InvalidOperationException>(() => vieja.AsignarCodigoSeguimiento("huella", "cifrado", Ahora));
        Assert.Throws<InvalidOperationException>(() =>
            vieja.RecibirCodigoSeguimiento(new CodigoSeguimientoGuardado("huella", "cifrado", Ahora)));
        Assert.Equal("Pérez", vieja.Apellido);
    }

    [Fact]
    public void TomarCodigoDe_pasa_huella_cifrado_y_fecha_y_la_otra_queda_sin_codigo()
    {
        var vieja = Ficha();
        var nueva = Ficha();
        var generadoEn = Ahora.AddDays(-3);
        vieja.AsignarCodigoSeguimiento("huella-vieja", "cifrado-viejo", generadoEn);

        Assert.True(nueva.TomarCodigoDe(vieja));

        Assert.Equal("huella-vieja", nueva.CodigoSeguimientoHuella);
        Assert.Equal("cifrado-viejo", nueva.CodigoSeguimientoCifrado);
        Assert.Equal(generadoEn, nueva.CodigoSeguimientoGeneradoEn);
        Assert.Null(vieja.CodigoSeguimientoHuella);
        Assert.Null(vieja.CodigoSeguimientoCifrado);
        Assert.Null(vieja.CodigoSeguimientoGeneradoEn);
    }

    [Fact]
    public void TomarCodigoDe_una_ficha_sin_codigo_no_cambia_nada_y_no_se_toma_el_propio()
    {
        var vieja = Ficha();
        var nueva = Ficha();
        nueva.AsignarCodigoSeguimiento("huella-nueva", "cifrado-nuevo", Ahora);

        Assert.False(nueva.TomarCodigoDe(vieja));
        Assert.Equal("huella-nueva", nueva.CodigoSeguimientoHuella);
        Assert.Throws<InvalidOperationException>(() => nueva.TomarCodigoDe(nueva));
    }

    [Fact]
    public void CederCodigoSeguimiento_devuelve_el_codigo_guardado_o_null()
    {
        var ficha = Ficha();
        Assert.Null(ficha.CederCodigoSeguimiento());

        ficha.AsignarCodigoSeguimiento("huella", "cifrado", Ahora);
        var codigo = ficha.CederCodigoSeguimiento();

        Assert.Equal(new CodigoSeguimientoGuardado("huella", "cifrado", Ahora), codigo);
        Assert.Null(ficha.CodigoSeguimientoHuella);
    }
}
