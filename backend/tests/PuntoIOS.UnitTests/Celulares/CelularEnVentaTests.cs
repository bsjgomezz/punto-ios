using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.UnitTests.Celulares;

public class CelularEnVentaTests
{
    internal const string Imei = "490154203237518";
    internal const string OtroImei = "356938035643809";
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    internal static DatosDeCelular Datos(
        string modelo = "iPhone 13",
        string almacenamiento = "128 GB",
        string estadoFisico = EstadosFisicos.Excelente,
        int? saludBateria = 88,
        IReadOnlyCollection<string>? accesorios = null,
        decimal? precioVenta = 450_000m) =>
        new("Apple", modelo, almacenamiento, "Azul", estadoFisico, saludBateria, null, accesorios ?? [], null, precioVenta);

    internal static CelularEnVenta Nuevo(string imei = Imei, decimal? precioVenta = 450_000m) =>
        CelularEnVenta.Registrar(Guid.NewGuid(), Datos(precioVenta: precioVenta), imei, null, Ahora);

    /// <summary>Lleva el celular al estado pedido siguiendo transiciones permitidas (con una foto para poder publicar).</summary>
    internal static CelularEnVenta EnEstado(string estado, string imei = Imei)
    {
        var celular = Nuevo(imei);
        switch (estado)
        {
            case EstadosDeCelular.Disponible:
                celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
                break;
            case EstadosDeCelular.Oculto:
                celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
                celular.CambiarEstado(EstadosDeCelular.Oculto, 1);
                break;
            case EstadosDeCelular.Archivado:
                celular.CambiarEstado(EstadosDeCelular.Archivado, 0);
                break;
        }

        return celular;
    }

    [Fact]
    public void Nace_en_borrador_con_el_imei_normalizado_y_enmascarado()
    {
        var celular = CelularEnVenta.Registrar(Guid.NewGuid(), Datos(), " 49 0154 2032 3751 8 ", null, Ahora);

        Assert.Equal(EstadosDeCelular.Borrador, celular.Estado);
        Assert.Equal(Imei, celular.Imei);
        Assert.Equal("•••••••••••7518", celular.ImeiEnmascarado);
        Assert.True(celular.EsEditable);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("490154203237519")] // falla el dígito verificador de Luhn
    [InlineData("ABC")]
    public void El_imei_es_obligatorio_y_se_valida_como_el_de_los_equipos(string? imei)
    {
        Assert.Throws<ArgumentException>(() => CelularEnVenta.Registrar(Guid.NewGuid(), Datos(), imei!, null, Ahora));
    }

    [Fact]
    public void Valida_almacenamiento_estado_fisico_bateria_y_accesorios()
    {
        Assert.Throws<ArgumentException>(() => CelularEnVenta.Registrar(Guid.NewGuid(), Datos(almacenamiento: " "), Imei, null, Ahora));
        Assert.Throws<ArgumentException>(() => CelularEnVenta.Registrar(Guid.NewGuid(), Datos(estadoFisico: "roto"), Imei, null, Ahora));
        Assert.Throws<ArgumentException>(() => CelularEnVenta.Registrar(Guid.NewGuid(), Datos(saludBateria: 101), Imei, null, Ahora));
        Assert.Throws<ArgumentException>(() => CelularEnVenta.Registrar(Guid.NewGuid(), Datos(saludBateria: -1), Imei, null, Ahora));
        Assert.Throws<ArgumentException>(() => CelularEnVenta.Registrar(Guid.NewGuid(), Datos(accesorios: ["mochila"]), Imei, null, Ahora));
    }

    [Fact]
    public void Los_accesorios_quedan_sin_repetidos_y_en_el_orden_del_catalogo()
    {
        var celular = CelularEnVenta.Registrar(
            Guid.NewGuid(),
            Datos(accesorios: [AccesoriosDeCelular.Funda, AccesoriosDeCelular.Caja, AccesoriosDeCelular.Funda]),
            Imei,
            null,
            Ahora);

        Assert.Equal([AccesoriosDeCelular.Caja, AccesoriosDeCelular.Funda], celular.Accesorios);
    }

    [Fact]
    public void Transiciones_manuales_son_exactamente_las_acordadas()
    {
        var esperadas = new Dictionary<string, string[]>
        {
            [EstadosDeCelular.Borrador] = [EstadosDeCelular.Disponible, EstadosDeCelular.Archivado],
            [EstadosDeCelular.Disponible] = [EstadosDeCelular.Oculto, EstadosDeCelular.Borrador],
            [EstadosDeCelular.Oculto] = [EstadosDeCelular.Disponible, EstadosDeCelular.Archivado],
            [EstadosDeCelular.Archivado] = [EstadosDeCelular.Borrador],
            [EstadosDeCelular.Reservado] = [],
            [EstadosDeCelular.Vendido] = [],
        };

        Assert.Equal(EstadosDeCelular.Catalogo.Keys.Order(), MaquinaDeEstadosDeCelular.TransicionesManuales.Keys.Order());
        foreach (var (desde, hacia) in esperadas)
        {
            Assert.Equal(hacia.Order(), MaquinaDeEstadosDeCelular.SiguientesEstados(desde).Order());
        }

        // Nadie pasa a mano a reservado ni a vendido: eso lo hará el sistema (Fase 9).
        Assert.DoesNotContain(
            MaquinaDeEstadosDeCelular.TransicionesManuales.Values.SelectMany(v => v),
            e => e is EstadosDeCelular.Reservado or EstadosDeCelular.Vendido);
    }

    [Theory]
    [InlineData(EstadosDeCelular.Borrador, EstadosDeCelular.Oculto)]
    [InlineData(EstadosDeCelular.Borrador, EstadosDeCelular.Borrador)]
    [InlineData(EstadosDeCelular.Borrador, EstadosDeCelular.Vendido)]
    [InlineData(EstadosDeCelular.Disponible, EstadosDeCelular.Archivado)]
    [InlineData(EstadosDeCelular.Disponible, EstadosDeCelular.Reservado)]
    [InlineData(EstadosDeCelular.Archivado, EstadosDeCelular.Disponible)]
    public void Rechaza_las_transiciones_no_permitidas(string desde, string hacia)
    {
        var celular = EnEstado(desde);

        Assert.Throws<ArgumentException>(() => celular.CambiarEstado(hacia, 3));
        Assert.Equal(desde, celular.Estado);
    }

    [Fact]
    public void Publicar_exige_al_menos_una_foto()
    {
        var celular = Nuevo();

        Assert.Throws<InvalidOperationException>(() => celular.CambiarEstado(EstadosDeCelular.Disponible, 0));
        Assert.Equal(EstadosDeCelular.Borrador, celular.Estado);

        celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        Assert.Equal(EstadosDeCelular.Disponible, celular.Estado);
    }

    [Theory]
    [InlineData(EstadosDeCelular.Borrador, true)]
    [InlineData(EstadosDeCelular.Disponible, true)]
    [InlineData(EstadosDeCelular.Oculto, true)]
    [InlineData(EstadosDeCelular.Reservado, false)]
    [InlineData(EstadosDeCelular.Vendido, false)]
    [InlineData(EstadosDeCelular.Archivado, false)]
    public void Solo_se_edita_en_borrador_disponible_u_oculto(string estado, bool editable)
    {
        Assert.Equal(editable, EstadosDeCelular.EsEditable(estado));
    }

    [Fact]
    public void Un_archivado_no_se_puede_editar()
    {
        var celular = EnEstado(EstadosDeCelular.Archivado);

        Assert.False(celular.EsEditable);
        Assert.Throws<InvalidOperationException>(() => celular.Actualizar(Datos(modelo: "iPhone 14"), false, null));
        Assert.False(celular.PuedeAgregarFoto(0));
        Assert.False(celular.PuedeQuitarFoto(2));
    }

    [Fact]
    public void Editar_devuelve_los_cambios_y_el_imei_queda_enmascarado_en_el_historial()
    {
        var celular = Nuevo();

        var sinImei = celular.Actualizar(Datos(modelo: "iPhone 13 Pro", saludBateria: 90), false, null);
        Assert.Equal(["modelo", "salud_bateria"], sinImei.Select(c => c.Campo));
        Assert.Equal(Imei, celular.Imei);

        var conImei = celular.Actualizar(
            Datos(modelo: "iPhone 13 Pro", saludBateria: 90, accesorios: [AccesoriosDeCelular.Cargador]), true, OtroImei);
        Assert.Equal(["imei", "accesorios"], conImei.Select(c => c.Campo));
        Assert.Equal("•••••••••••3809", conImei[0].Nuevo);
        Assert.Equal("•••••••••••7518", conImei[0].Anterior);
        Assert.Equal(OtroImei, celular.Imei);

        Assert.Throws<ArgumentException>(() => celular.Actualizar(Datos(), true, ""));
    }

    [Fact]
    public void Hasta_seis_fotos_y_un_publicado_no_se_queda_sin_fotos()
    {
        var borrador = Nuevo();
        Assert.True(borrador.PuedeAgregarFoto(CelularEnVenta.MaximoFotos - 1));
        Assert.False(borrador.PuedeAgregarFoto(CelularEnVenta.MaximoFotos));
        Assert.True(borrador.PuedeQuitarFoto(1));

        var publicado = EnEstado(EstadosDeCelular.Disponible);
        Assert.False(publicado.PuedeQuitarFoto(1));
        Assert.True(publicado.PuedeQuitarFoto(2));

        Assert.True(EnEstado(EstadosDeCelular.Oculto).PuedeQuitarFoto(1));
    }

    [Fact]
    public void Quitar_una_foto_la_marca_sin_borrarla()
    {
        var foto = FotoCelular.Registrar(Guid.NewGuid(), Guid.NewGuid(), "jpg", "image/jpeg", 100, null, Ahora, 0);
        var usuario = Guid.NewGuid();

        foto.Eliminar(usuario, Ahora.AddMinutes(5));
        foto.Eliminar(Guid.NewGuid(), Ahora.AddMinutes(9));

        Assert.True(foto.EstaEliminada);
        Assert.Equal(Ahora.AddMinutes(5), foto.EliminadaEn);
        Assert.Equal(usuario, foto.EliminadaPorUsuarioId);
        Assert.StartsWith($"celulares/{foto.CelularId}/", foto.Ruta);
    }

    [Fact]
    public void Una_foto_nueva_va_despues_de_la_ultima_sin_quitar()
    {
        var celularId = Guid.NewGuid();
        var primera = FotoCelular.Registrar(Guid.NewGuid(), celularId, "jpg", "image/jpeg", 100, null, Ahora, 0);
        var segunda = FotoCelular.Registrar(Guid.NewGuid(), celularId, "jpg", "image/jpeg", 100, null, Ahora, 4);

        Assert.Equal(0, FotoCelular.SiguienteOrden([]));
        Assert.Equal(5, FotoCelular.SiguienteOrden([primera, segunda]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FotoCelular.Registrar(Guid.NewGuid(), celularId, "jpg", "image/jpeg", 100, null, Ahora, -1));
    }

    [Fact]
    public void El_orden_pedido_tiene_que_nombrar_exactamente_las_fotos_sin_quitar()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        Guid[] actuales = [a, b, c];

        Assert.True(FotoCelular.EsOrdenValido(actuales, [c, a, b]));
        Assert.True(FotoCelular.EsOrdenValido([], []));
        Assert.False(FotoCelular.EsOrdenValido(actuales, null));
        Assert.False(FotoCelular.EsOrdenValido(actuales, [c, a]));
        Assert.False(FotoCelular.EsOrdenValido(actuales, [c, a, b, Guid.NewGuid()]));
        Assert.False(FotoCelular.EsOrdenValido(actuales, [c, a, Guid.NewGuid()]));
        Assert.False(FotoCelular.EsOrdenValido(actuales, [c, a, a]));
    }

    [Fact]
    public void Cambiar_el_orden_no_admite_posiciones_negativas()
    {
        var foto = FotoCelular.Registrar(Guid.NewGuid(), Guid.NewGuid(), "jpg", "image/jpeg", 100, null, Ahora, 3);

        foto.CambiarOrden(0);

        Assert.Equal(0, foto.Orden);
        Assert.Throws<ArgumentOutOfRangeException>(() => foto.CambiarOrden(-1));
    }
}
