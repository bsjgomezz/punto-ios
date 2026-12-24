using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.UnitTests.Notificaciones;

public class NotificacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();
    private static readonly Guid OrdenId = Guid.NewGuid();

    private static Notificacion Crear(
        string titulo = "Orden 7: En pruebas",
        string texto = "Apple iPhone 13 de Ana Pérez.",
        string enlace = "/reparaciones/x",
        string tipo = TiposDeNotificacion.EstadoCambiado,
        Guid? usuarioId = null,
        Guid? localId = null) =>
        Notificacion.Crear(localId ?? LocalId, usuarioId ?? UsuarioId, tipo, titulo, texto, enlace, OrdenId, Ahora);

    [Fact]
    public void Crear_guarda_todos_los_datos_sin_leer()
    {
        var notificacion = Crear(titulo: "  Orden 7: En pruebas  ", texto: " Texto ");

        Assert.Equal(7, notificacion.Id.Version);
        Assert.Equal(LocalId, notificacion.LocalId);
        Assert.Equal(UsuarioId, notificacion.UsuarioId);
        Assert.Equal(TiposDeNotificacion.EstadoCambiado, notificacion.Tipo);
        Assert.Equal("Orden 7: En pruebas", notificacion.Titulo);
        Assert.Equal("Texto", notificacion.Texto);
        Assert.Equal("/reparaciones/x", notificacion.Enlace);
        Assert.Equal(OrdenId, notificacion.EntidadId);
        Assert.Equal(Ahora, notificacion.CreadaEn);
        Assert.Null(notificacion.LeidaEn);
    }

    [Fact]
    public void Un_titulo_o_texto_largo_se_recorta_con_puntos_en_lugar_de_fallar()
    {
        var notificacion = Crear(titulo: new string('a', 300), texto: new string('b', 2000));

        Assert.Equal(Notificacion.LargoMaximoTitulo, notificacion.Titulo.Length);
        Assert.EndsWith(Notificacion.Puntos, notificacion.Titulo);
        Assert.StartsWith(new string('a', 100), notificacion.Titulo);
        Assert.Equal(Notificacion.LargoMaximoTexto, notificacion.Texto.Length);
        Assert.EndsWith(Notificacion.Puntos, notificacion.Texto);
    }

    [Fact]
    public void Lo_que_entra_justo_en_el_maximo_no_se_recorta()
    {
        var titulo = new string('a', Notificacion.LargoMaximoTitulo);

        Assert.Equal(titulo, Crear(titulo: titulo).Titulo);
    }

    [Fact]
    public void Los_espacios_y_saltos_de_linea_seguidos_se_juntan_en_uno()
    {
        var notificacion = Crear(texto: "No carga\r\n\r\ny   se apaga\tsolo");

        Assert.Equal("No carga y se apaga solo", notificacion.Texto);
    }

    [Fact]
    public void Recortar_no_parte_un_emoji_al_medio()
    {
        // 9 letras + un emoji (2 unidades UTF-16): cortar en 10 dejaría media pareja suelta.
        var recortado = Notificacion.Recortar("abcdefghi😀xyz", 11);

        Assert.Equal("abcdefghi" + Notificacion.Puntos, recortado);
    }

    [Theory]
    [InlineData("", "texto")]
    [InlineData("   ", "texto")]
    [InlineData("título", "")]
    [InlineData("título", " \n ")]
    public void Titulo_y_texto_son_obligatorios(string titulo, string texto)
    {
        Assert.Throws<ArgumentException>(() => Crear(titulo: titulo, texto: texto));
    }

    [Fact]
    public void Un_tipo_desconocido_destinatario_o_local_vacio_es_un_error()
    {
        Assert.Throws<ArgumentException>(() => Crear(tipo: "otra_cosa"));
        Assert.Throws<ArgumentException>(() => Crear(usuarioId: Guid.Empty));
        Assert.Throws<ArgumentException>(() => Crear(localId: Guid.Empty));
    }

    [Theory]
    [InlineData("")]
    [InlineData("reparaciones/x")]
    [InlineData("https://otro.sitio/x")]
    [InlineData("//otro.sitio/x")]
    public void El_enlace_tiene_que_ser_una_ruta_relativa(string enlace)
    {
        Assert.Throws<ArgumentException>(() => Crear(enlace: enlace));
    }

    [Fact]
    public void Un_enlace_largo_se_rechaza_en_lugar_de_recortarse()
    {
        Assert.Throws<ArgumentException>(() => Crear(enlace: "/" + new string('x', Notificacion.LargoMaximoEnlace)));
    }

    [Fact]
    public void Cada_tipo_del_catalogo_se_puede_usar()
    {
        Assert.Equal(17, TiposDeNotificacion.Todos.Count);
        Assert.Contains(TiposDeNotificacion.EntregaDeshecha, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.ComentarioNuevo, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.CanjeNuevo, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.CanjeRespondido, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.PagoInformado, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.PedidoWeb, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.PlazoVencido, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.StockBajo, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.PedidoTienda, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.ReservaVencida, TiposDeNotificacion.Todos);
        Assert.Contains(TiposDeNotificacion.RepuestoFaltante, TiposDeNotificacion.Todos);
        foreach (var tipo in TiposDeNotificacion.Todos)
        {
            Assert.Equal(tipo, Crear(tipo: tipo).Tipo);
        }
    }

    [Fact]
    public void MarcarLeida_es_idempotente_y_conserva_la_primera_hora()
    {
        var notificacion = Crear();

        notificacion.MarcarLeida(Ahora.AddMinutes(1));
        notificacion.MarcarLeida(Ahora.AddMinutes(5));

        Assert.Equal(Ahora.AddMinutes(1), notificacion.LeidaEn);
    }
}
