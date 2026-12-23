using PuntoIOS.Domain.Comentarios;

namespace PuntoIOS.UnitTests.Comentarios;

/// <summary>Alta y baja de un comentario: quién lo borró decide si se puede volver a mostrar o a escribir.</summary>
public class ComentarioDeClienteTests
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.Parse("2026-12-23T15:00:00Z");
    private static readonly Guid Encargado = Guid.NewGuid();

    private static CompraComentada Compra(string tipo = TiposDeCompra.Reparacion, string? equipo = "iPhone 13") =>
        new(tipo, Guid.NewGuid(), "25", "Reparación · iPhone 13", equipo, Ahora);

    private static ComentarioDeCliente Crear(
        CompraComentada? compra = null, int estrellas = 5, string texto = "Muy buena atención", DateTimeOffset? cuando = null) =>
        ComentarioDeCliente.Crear(
            Guid.NewGuid(), compra ?? Compra(), Guid.NewGuid(), null, "Ana P.", estrellas, texto, cuando ?? Ahora);

    [Fact]
    public void Nace_visible_con_la_copia_de_la_compra()
    {
        var comentario = Crear();

        Assert.True(comentario.EstaVisible);
        Assert.Equal(
            ("Ana P.", 5, "Muy buena atención", "iPhone 13", MotivosDeComentario.Reparacion, 25L),
            (comentario.Nombre, comentario.Estrellas, comentario.Texto, comentario.Equipo, comentario.Motivo, comentario.NumeroDeOrden));
    }

    [Theory]
    [InlineData(TiposDeCompra.Pedido)]
    [InlineData(TiposDeCompra.Venta)]
    [InlineData(TiposDeCompra.Celular)]
    public void Una_compra_no_lleva_equipo_ni_numero_de_orden(string tipo)
    {
        var comentario = Crear(Compra(tipo));

        Assert.Null(comentario.Equipo);
        Assert.Null(comentario.NumeroDeOrden);
        Assert.Equal(MotivosDeComentario.Compra, comentario.Motivo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public void Las_estrellas_van_de_1_a_5(int estrellas) =>
        Assert.Throws<ArgumentException>(() => Crear(estrellas: estrellas));

    [Fact]
    public void No_se_crea_con_un_texto_invalido_un_enlace_ni_un_tipo_desconocido()
    {
        Assert.Throws<ArgumentException>(() => Crear(texto: "corto"));
        Assert.Throws<ArgumentException>(() => Crear(texto: "Entren a www.sitio.com"));
        Assert.Throws<ArgumentException>(() => Crear(Compra("canje")));
    }

    [Fact]
    public void El_mes_es_el_de_argentina()
    {
        Assert.Equal("2026-12", Crear(cuando: DateTimeOffset.Parse("2027-01-01T02:59:00Z")).Mes);
        Assert.Equal("2027-01", Crear(cuando: DateTimeOffset.Parse("2027-01-01T03:00:00Z")).Mes);
    }

    [Fact]
    public void El_local_lo_quita_y_lo_vuelve_a_mostrar_y_repetir_no_cambia_nada()
    {
        var comentario = Crear();

        Assert.True(comentario.Quitar(Encargado, Ahora.AddHours(1)));
        Assert.False(comentario.Quitar(Guid.NewGuid(), Ahora.AddHours(2)));
        Assert.Equal((Encargado, Ahora.AddHours(1)), (comentario.QuitadoPorUsuarioId!.Value, comentario.QuitadoEn!.Value));
        Assert.False(comentario.EstaVisible);

        Assert.True(comentario.VolverAMostrar());
        Assert.False(comentario.VolverAMostrar());
        Assert.True(comentario.EstaVisible);
        Assert.Null(comentario.QuitadoPorUsuarioId);
    }

    [Fact]
    public void Lo_que_borro_el_cliente_no_lo_toca_nadie_y_lo_que_quito_el_local_no_lo_borra_el_cliente()
    {
        var propio = Crear();
        propio.BorrarPorElCliente(Ahora);
        Assert.False(propio.EstaVisible);
        Assert.Throws<InvalidOperationException>(() => propio.Quitar(Encargado, Ahora));
        Assert.Throws<InvalidOperationException>(() => propio.VolverAMostrar());
        Assert.Throws<InvalidOperationException>(() => propio.BorrarPorElCliente(Ahora));

        var quitado = Crear();
        quitado.Quitar(Encargado, Ahora);
        Assert.Throws<InvalidOperationException>(() => quitado.BorrarPorElCliente(Ahora));
    }
}
