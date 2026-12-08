using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.UnitTests.Accesorios;

/// <summary>S23.9: reglas del producto (límites, modelos compatibles, búsqueda, estados y fotos).</summary>
public class ProductoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();

    private static DatosDeProducto Datos(
        string tipo = TiposDeAccesorio.Funda,
        string nombre = "Funda de silicona MagSafe",
        string? marca = "Apple",
        string? descripcion = null,
        IReadOnlyCollection<string>? modelos = null) =>
        new(tipo, nombre, marca, descripcion, modelos ?? ["iPhone 15"]);

    private static Producto Nuevo(DatosDeProducto? datos = null) => Producto.Registrar(LocalId, datos ?? Datos(), null, Ahora);

    [Fact]
    public void Nace_en_borrador_con_los_datos_limpios()
    {
        var producto = Nuevo(Datos(nombre: "  Funda   de silicona ", marca: "  ", modelos: [" iPhone  15 ", "iphone 15", "iPhone 15 Pro"]));

        Assert.Equal(EstadosDeProducto.Borrador, producto.Estado);
        Assert.Equal("Funda de silicona", producto.Nombre);
        Assert.Null(producto.Marca);
        Assert.Equal(["iPhone 15", "iPhone 15 Pro"], producto.ModelosCompatibles);
        Assert.False(producto.EsUniversal);
        Assert.True(Nuevo(Datos(modelos: [])).EsUniversal);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("")]
    public void El_nombre_tiene_que_tener_entre_2_y_80_caracteres(string nombre)
    {
        Assert.Throws<ArgumentException>(() => Nuevo(Datos(nombre: nombre)));
        Assert.Throws<ArgumentException>(() => Nuevo(Datos(nombre: new string('a', Producto.LargoMaximoNombre + 1))));
        Assert.Equal(Producto.LargoMaximoNombre, Nuevo(Datos(nombre: new string('a', Producto.LargoMaximoNombre))).Nombre.Length);
    }

    [Fact]
    public void Tipo_marca_y_descripcion_respetan_el_catalogo_y_los_largos()
    {
        Assert.Throws<ArgumentException>(() => Nuevo(Datos(tipo: "parlante")));
        Assert.Throws<ArgumentException>(() => Nuevo(Datos(marca: new string('m', Producto.LargoMaximoMarca + 1))));
        Assert.Throws<ArgumentException>(() => Nuevo(Datos(descripcion: new string('d', Producto.LargoMaximoDescripcion + 1))));
        Assert.Equal(9, TiposDeAccesorio.Catalogo.Count);
        Assert.Equal("Repuesto", TiposDeAccesorio.Nombre(TiposDeAccesorio.Repuesto));
        Assert.Equal("Vidrio templado", TiposDeAccesorio.Nombre(TiposDeAccesorio.Vidrio));
    }

    [Fact]
    public void Modelos_compatibles_hasta_30_de_2_a_40_caracteres()
    {
        var treinta = Enumerable.Range(1, Producto.MaximoModelos).Select(i => $"Modelo {i}").ToList();
        Assert.Equal(Producto.MaximoModelos, Nuevo(Datos(modelos: treinta)).ModelosCompatibles.Count);

        Assert.Throws<ArgumentException>(() => Nuevo(Datos(modelos: [.. treinta, "Modelo 31"])));
        Assert.Throws<ArgumentException>(() => Nuevo(Datos(modelos: ["X"])));
        Assert.Throws<ArgumentException>(() => Nuevo(Datos(modelos: [new string('m', Producto.LargoMaximoModelo + 1)])));
    }

    [Fact]
    public void El_texto_de_busqueda_queda_en_minusculas_y_sin_tildes()
    {
        var producto = Nuevo(Datos(nombre: "Batería MagSafe", marca: "Ñandú", modelos: ["iPhone 13"]));

        Assert.Equal("bateria magsafe nandu iphone 13", producto.TextoBusqueda);
        Assert.Equal("bateria", Producto.NormalizarParaBusqueda("BATERÍA"));
    }

    [Fact]
    public void Actualizar_devuelve_solo_lo_que_cambio_y_recalcula_la_busqueda()
    {
        var producto = Nuevo();

        var cambios = producto.Actualizar(Datos(nombre: "Funda transparente", modelos: ["iPhone 15", "iPhone 15 Plus"]));

        Assert.Equal(
            [
                new CambioDeCampo("nombre", "Funda de silicona MagSafe", "Funda transparente"),
                new CambioDeCampo("modelos_compatibles", "iPhone 15", "iPhone 15, iPhone 15 Plus"),
            ],
            cambios);
        Assert.Contains("transparente", producto.TextoBusqueda);
        Assert.Empty(producto.Actualizar(Datos(nombre: "Funda transparente", modelos: ["iPhone 15", "iPhone 15 Plus"])));
    }

    [Fact]
    public void Publicar_exige_una_foto_y_una_variante_activa()
    {
        var producto = Nuevo();

        Assert.Throws<InvalidOperationException>(() => producto.CambiarEstado(EstadosDeProducto.Publicado, 0, 1));
        Assert.Throws<InvalidOperationException>(() => producto.CambiarEstado(EstadosDeProducto.Publicado, 1, 0));

        producto.CambiarEstado(EstadosDeProducto.Publicado, 1, 1);
        Assert.Equal(EstadosDeProducto.Publicado, producto.Estado);
    }

    [Fact]
    public void Un_repuesto_se_publica_sin_foto_pero_con_una_variante_activa()
    {
        var repuesto = Nuevo(Datos(tipo: TiposDeAccesorio.Repuesto, nombre: "Módulo de pantalla iPhone 13"));

        Assert.Throws<InvalidOperationException>(() => repuesto.CambiarEstado(EstadosDeProducto.Publicado, 0, 0));

        repuesto.CambiarEstado(EstadosDeProducto.Publicado, 0, 1);
        Assert.Equal(EstadosDeProducto.Publicado, repuesto.Estado);
        Assert.True(repuesto.PuedeQuitarFoto(1));
        Assert.False(TiposDeAccesorio.SeVeEnTienda(TiposDeAccesorio.Repuesto));
    }

    [Fact]
    public void Un_accesorio_sigue_exigiendo_foto_para_publicarse()
    {
        foreach (var tipo in TiposDeAccesorio.Catalogo.Keys.Where(t => t != TiposDeAccesorio.Repuesto))
        {
            var producto = Nuevo(Datos(tipo: tipo));
            Assert.Throws<InvalidOperationException>(() => producto.CambiarEstado(EstadosDeProducto.Publicado, 0, 1));
            Assert.True(TiposDeAccesorio.SeVeEnTienda(tipo));
        }
    }

    [Fact]
    public void Transiciones_borrador_publicado_oculto_y_archivado_terminal()
    {
        Assert.True(MaquinaDeEstadosDeProducto.PuedeTransicionar(EstadosDeProducto.Borrador, EstadosDeProducto.Publicado));
        Assert.True(MaquinaDeEstadosDeProducto.PuedeTransicionar(EstadosDeProducto.Publicado, EstadosDeProducto.Oculto));
        Assert.True(MaquinaDeEstadosDeProducto.PuedeTransicionar(EstadosDeProducto.Oculto, EstadosDeProducto.Publicado));
        foreach (var estado in new[] { EstadosDeProducto.Borrador, EstadosDeProducto.Publicado, EstadosDeProducto.Oculto })
        {
            Assert.True(MaquinaDeEstadosDeProducto.PuedeTransicionar(estado, EstadosDeProducto.Archivado));
            Assert.False(MaquinaDeEstadosDeProducto.PuedeTransicionar(estado, estado));
        }

        Assert.False(MaquinaDeEstadosDeProducto.PuedeTransicionar(EstadosDeProducto.Borrador, EstadosDeProducto.Oculto));
        Assert.False(MaquinaDeEstadosDeProducto.PuedeTransicionar(EstadosDeProducto.Publicado, EstadosDeProducto.Borrador));
        Assert.Empty(MaquinaDeEstadosDeProducto.Transiciones[EstadosDeProducto.Archivado]);

        var producto = Nuevo();
        producto.CambiarEstado(EstadosDeProducto.Archivado, 0, 0);
        Assert.False(producto.EsEditable);
        Assert.Throws<InvalidOperationException>(() => producto.Actualizar(Datos()));
        Assert.Throws<ArgumentException>(() => producto.CambiarEstado(EstadosDeProducto.Borrador, 1, 1));
    }

    [Fact]
    public void Fotos_hasta_6_y_un_publicado_no_se_queda_sin_fotos()
    {
        var producto = Nuevo();
        Assert.True(producto.PuedeAgregarFoto(Producto.MaximoFotos - 1));
        Assert.False(producto.PuedeAgregarFoto(Producto.MaximoFotos));
        Assert.True(producto.PuedeQuitarFoto(1));

        producto.CambiarEstado(EstadosDeProducto.Publicado, 1, 1);
        Assert.False(producto.PuedeQuitarFoto(1));
        Assert.True(producto.PuedeQuitarFoto(2));
        Assert.False(producto.PuedeQuedarSinVariantesActivas);
    }

    [Fact]
    public void La_disponibilidad_publica_nunca_dice_la_cantidad()
    {
        Assert.Equal(DisponibilidadDeAccesorio.SinStock, DisponibilidadDeAccesorio.Calcular(0));
        Assert.Equal(DisponibilidadDeAccesorio.UltimasUnidades, DisponibilidadDeAccesorio.Calcular(1));
        Assert.Equal(DisponibilidadDeAccesorio.UltimasUnidades, DisponibilidadDeAccesorio.Calcular(3));
        Assert.Equal(DisponibilidadDeAccesorio.Disponible, DisponibilidadDeAccesorio.Calcular(4));
    }
}
