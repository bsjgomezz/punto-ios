using PuntoIOS.Domain.Canjes;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.UnitTests.Canjes;

/// <summary>Plan canje: la solicitud (datos del equipo, IMEI, imágenes), las ofertas con plazo y los cambios de estado.</summary>
public class SolicitudDeCanjeTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();

    private static readonly CuentaCliente Cuenta = CrearCuenta();

    private static CuentaCliente CrearCuenta(string? telefono = "3498 12-3456")
    {
        var cuenta = CuentaCliente.Crear("uid-ana", "ana@x.com", true, "Ana Firebase", Ahora);
        cuenta.ActualizarPerfil("Ana", "Pérez", telefono, "San Justo", "santa_fe", Ahora);
        return cuenta;
    }

    private static DatosDeCanje Datos(
        string modelo = "iphone_13",
        string almacenamiento = "128 GB",
        int bateria = 87,
        string imei = "35 693803-5643809",
        bool sinHistorial = false,
        string? comentario = null) =>
        new(modelo, almacenamiento, bateria, imei, sinHistorial, comentario);

    private static ImagenNuevaDeCanje Historial() => new(TiposDeImagenDeCanje.Historial, "jpg", "image/jpeg", 250_000);

    private static ImagenNuevaDeCanje Foto(string extension = "jpg", string tipo = "image/jpeg", long tamano = 900_000) =>
        new(TiposDeImagenDeCanje.Foto, extension, tipo, tamano);

    private static IReadOnlyList<ImagenNuevaDeCanje> Imagenes() => [Historial(), Foto()];

    private static SolicitudDeCanje Nueva(DatosDeCanje? datos = null, IReadOnlyList<ImagenNuevaDeCanje>? imagenes = null) =>
        SolicitudDeCanje.Crear(LocalId, 7, Cuenta, datos ?? Datos(), imagenes ?? Imagenes(), null, Ahora);

    private static SolicitudDeCanje Cotizada()
    {
        var s = Nueva();
        s.Ofertar(450_000m, "Con caja", new DateOnly(2026, 12, 22), Gestor, Ahora);
        return s;
    }

    [Fact]
    public void Crear_normaliza_el_imei_copia_el_perfil_y_arma_las_rutas()
    {
        var s = SolicitudDeCanje.Crear(LocalId, 7, Cuenta, Datos(), Imagenes(), null, Ahora);

        Assert.Equal("CAN-000007", s.Numero);
        Assert.Equal("356938035643809", s.Imei);
        Assert.Equal(EstadosDeCanje.Nueva, s.Estado);
        Assert.Equal("Ana Pérez", s.NombreCliente);
        Assert.Equal("3498 12-3456", s.TelefonoCliente);
        Assert.Equal(Cuenta.Id, s.CuentaClienteId);
        Assert.Equal(LocalId, s.LocalId);
        Assert.Equal("iPhone 13", s.ModeloNombre);
        Assert.Equal(("iphone_13", "128 GB", 87), (s.Modelo, s.Almacenamiento, s.PorcentajeBateria));
        Assert.Equal([TiposDeImagenDeCanje.Historial, TiposDeImagenDeCanje.Foto], s.Imagenes.Select(i => i.Tipo));
        Assert.All(s.Imagenes, i => Assert.StartsWith($"canjes/{s.Id}/", i.Ruta));
        Assert.All(s.Imagenes, i => Assert.Equal($"canjes/{s.Id}/{i.Id}.jpg", i.Ruta));
        Assert.Equal([0, 1], s.Imagenes.Select(i => i.Orden));
        Assert.Null(s.PlazoVigenteHasta);
        Assert.Null(s.OfertaVigente);
        Assert.Empty(s.Ofertas);
        Assert.Null(s.CelularInteresId);
        Assert.Equal(Ahora, s.CreadaEn);
        Assert.Equal(Ahora, s.ActualizadaEn);
        Assert.Equal("CAN-1234567", SolicitudDeCanje.NumeroGenerado(1_234_567));
    }

    [Fact]
    public void Crear_guarda_el_iphone_que_le_interesa_y_el_comentario_recortado()
    {
        var celularId = Guid.NewGuid();
        var s = SolicitudDeCanje.Crear(
            LocalId, 8, Cuenta, Datos(comentario: "  Tiene la pantalla cambiada  "), Imagenes(),
            (celularId, "iPhone 15 Pro 256 GB"), Ahora);

        Assert.Equal(celularId, s.CelularInteresId);
        Assert.Equal("iPhone 15 Pro 256 GB", s.CelularInteresNombre);
        Assert.Equal("Tiene la pantalla cambiada", s.Comentario);
        Assert.Null(Nueva(Datos(comentario: "   ")).Comentario);
    }

    [Theory]
    [InlineData("490154203237518", true)]
    [InlineData("356938035643809", true)]
    [InlineData("356938035643808", false)]
    [InlineData("35693803564380", false)]
    [InlineData("3569380356438090", false)]
    [InlineData("ABCDEFGHIJKLMNO", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Imei_de_15_digitos_con_luhn(string? imei, bool valido) => Assert.Equal(valido, SolicitudDeCanje.ImeiEsValido(imei));

    [Fact]
    public void El_imei_pegado_con_espacios_o_guiones_vale_pero_con_letras_no()
    {
        Assert.True(SolicitudDeCanje.ImeiEsValido("35 693803-5643809"));
        Assert.False(SolicitudDeCanje.ImeiEsValido("35693803564380A9"));
        Assert.Equal("356938035643809", SolicitudDeCanje.NormalizarImei(" 35-693803 5643809 "));
        Assert.Null(SolicitudDeCanje.NormalizarImei(" - "));
        Assert.Null(SolicitudDeCanje.NormalizarImei(null));
        Assert.Throws<ArgumentException>(() => Nueva(Datos(imei: "35693803564380")));
        Assert.Throws<ArgumentException>(() => Nueva(Datos(imei: "356938035643808")));
    }

    [Fact]
    public void Crear_rechaza_bateria_fuera_de_0_a_100()
    {
        Assert.Throws<ArgumentException>(() => Nueva(Datos(bateria: -1)));
        Assert.Throws<ArgumentException>(() => Nueva(Datos(bateria: 101)));
        Assert.Equal(0, Nueva(Datos(bateria: 0)).PorcentajeBateria);
        Assert.Equal(100, Nueva(Datos(bateria: 100)).PorcentajeBateria);
    }

    [Fact]
    public void Crear_rechaza_modelo_o_almacenamiento_que_no_existen()
    {
        Assert.Throws<ArgumentException>(() => Nueva(Datos(modelo: "iphone_7")));
        Assert.Throws<ArgumentException>(() => Nueva(Datos(modelo: "iphone_15", almacenamiento: "64 GB")));
    }

    [Fact]
    public void La_captura_es_obligatoria_salvo_que_no_aparezca_la_seccion()
    {
        Assert.Throws<ArgumentException>(() => Nueva(imagenes: [Foto()]));
        Assert.Throws<ArgumentException>(() => Nueva(imagenes: [Historial(), Historial()]));

        var s = Nueva(Datos(sinHistorial: true), [Foto()]);

        Assert.True(s.SinHistorialDePiezas);
        Assert.DoesNotContain(s.Imagenes, i => i.Tipo == TiposDeImagenDeCanje.Historial);
        Assert.Equal([1], s.Imagenes.Select(i => i.Orden));
        Assert.Empty(Nueva(Datos(sinHistorial: true), []).Imagenes);
    }

    [Fact]
    public void Admite_hasta_6_fotos_de_10_MB_en_jpg_png_o_webp()
    {
        var seis = new List<ImagenNuevaDeCanje> { Historial() };
        seis.AddRange(Enumerable.Range(0, 6).Select(_ => Foto()));
        var siete = new List<ImagenNuevaDeCanje>(seis) { Foto() };

        Assert.Equal([0, 1, 2, 3, 4, 5, 6], Nueva(imagenes: seis).Imagenes.Select(i => i.Orden));
        Assert.Throws<ArgumentException>(() => Nueva(imagenes: siete));
        Assert.Throws<ArgumentException>(() => Nueva(imagenes: [Historial(), Foto(tamano: 10 * 1024 * 1024 + 1)]));
        Assert.Throws<ArgumentException>(() => Nueva(imagenes: [Historial(), Foto(tamano: 0)]));
        Assert.Throws<ArgumentException>(() => Nueva(imagenes: [Historial(), Foto("heic", "image/heic")]));
        Assert.Throws<ArgumentException>(() => Nueva(imagenes: [Historial(), new ImagenNuevaDeCanje("otra", "jpg", "image/jpeg", 10)]));
        Assert.Single(Nueva(imagenes: [Historial(), Foto(tamano: 10 * 1024 * 1024)]).Imagenes, i => i.Tipo == TiposDeImagenDeCanje.Foto);

        var formatos = Nueva(imagenes: [Historial(), Foto("png", "image/png"), Foto("webp", "image/webp")]);
        Assert.Equal(["jpg", "png", "webp"], formatos.Imagenes.Select(i => i.Ruta[(i.Ruta.LastIndexOf('.') + 1)..]));
    }

    [Fact]
    public void Crear_exige_nombre_y_telefono_en_el_perfil()
    {
        var sinTelefono = CrearCuenta(telefono: null);

        Assert.Throws<ArgumentException>(() =>
            SolicitudDeCanje.Crear(LocalId, 7, sinTelefono, Datos(), Imagenes(), null, Ahora));
    }

    [Fact]
    public void Crear_rechaza_comentario_de_mas_de_500()
    {
        Assert.Throws<ArgumentException>(() => Nueva(Datos(comentario: new string('a', 501))));
        Assert.Equal(500, Nueva(Datos(comentario: new string('a', 500))).Comentario!.Length);
    }

    [Fact]
    public void Ofertar_desde_nueva_pasa_a_cotizada_y_guarda_el_plazo()
    {
        var s = Nueva();
        var despues = Ahora.AddMinutes(5);

        s.Ofertar(450_000m, "Con caja", new DateOnly(2026, 12, 22), Gestor, despues);

        Assert.Equal(EstadosDeCanje.Cotizada, s.Estado);
        Assert.Equal(1, s.OfertaVigente!.Numero);
        Assert.Equal(new DateOnly(2026, 12, 22), s.PlazoVigenteHasta);
        Assert.Equal((450_000m, "Con caja", Gestor, despues), (s.OfertaVigente.Monto, s.OfertaVigente.Nota, s.OfertaVigente.CreadaPorUsuarioId, s.OfertaVigente.CreadaEn));
        Assert.Null(s.OfertaVigente.Respuesta);
        Assert.Equal(despues, s.ActualizadaEn);
    }

    [Fact]
    public void Una_oferta_nueva_despues_de_rechazar_conserva_el_historial()
    {
        var s = Cotizada();
        s.Rechazar(1, Ahora);

        s.Ofertar(480_000m, null, new DateOnly(2026, 12, 23), Gestor, Ahora);

        Assert.Equal(2, s.Ofertas.Count);
        Assert.Equal(RespuestasDeOferta.Rechazada, s.Ofertas[0].Respuesta);
        Assert.Equal(EstadosDeCanje.Cotizada, s.Estado);
        Assert.Equal(2, s.OfertaVigente!.Numero);
        Assert.Null(s.OfertaVigente.Respuesta);
        Assert.Equal(new DateOnly(2026, 12, 23), s.PlazoVigenteHasta);
    }

    [Fact]
    public void Una_oferta_nueva_sobre_una_cotizada_reemplaza_a_la_vigente()
    {
        var s = Cotizada();

        s.Ofertar(470_000m, null, new DateOnly(2026, 12, 24), Gestor, Ahora);

        Assert.Equal(2, s.OfertaVigente!.Numero);
        Assert.Equal(EstadosDeCanje.Cotizada, s.Estado);
    }

    [Fact]
    public void Ofertar_valida_monto_y_plazo()
    {
        var plazo = new DateOnly(2026, 12, 22);

        Assert.Throws<ArgumentException>(() => Nueva().Ofertar(0m, null, plazo, Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => Nueva().Ofertar(-1m, null, plazo, Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => Nueva().Ofertar(10.555m, null, plazo, Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => Nueva().Ofertar(SolicitudDeCanje.MontoMaximo + 0.01m, null, plazo, Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => Nueva().Ofertar(100m, null, new DateOnly(2026, 12, 19), Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => Nueva().Ofertar(100m, null, new DateOnly(2027, 1, 20), Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => Nueva().Ofertar(100m, new string('a', 501), plazo, Gestor, Ahora));

        var hoy = Nueva();
        hoy.Ofertar(100m, null, new DateOnly(2026, 12, 20), Gestor, Ahora);
        var ultimoDia = Nueva();
        ultimoDia.Ofertar(SolicitudDeCanje.MontoMaximo, null, new DateOnly(2027, 1, 19), Gestor, Ahora);

        Assert.Equal(new DateOnly(2026, 12, 20), hoy.PlazoVigenteHasta);
        Assert.Equal(new DateOnly(2027, 1, 19), ultimoDia.PlazoVigenteHasta);
        Assert.True(SolicitudDeCanje.MontoEsValido(10.55m));
    }

    [Fact]
    public void No_se_oferta_una_solicitud_aceptada_cerrada_o_cancelada()
    {
        var plazo = new DateOnly(2026, 12, 22);
        var aceptada = Cotizada();
        aceptada.Aceptar(1, Ahora);
        var cerrada = Nueva();
        cerrada.Cerrar(MotivosDeCierre.SinAcuerdo, null, Gestor, Ahora);
        var cancelada = Nueva();
        cancelada.Cancelar(Ahora);

        Assert.Throws<InvalidOperationException>(() => aceptada.Ofertar(100m, null, plazo, Gestor, Ahora));
        Assert.Throws<InvalidOperationException>(() => cerrada.Ofertar(100m, null, plazo, Gestor, Ahora));
        Assert.Throws<InvalidOperationException>(() => cancelada.Ofertar(100m, null, plazo, Gestor, Ahora));
    }

    [Fact]
    public void El_plazo_se_cuenta_en_dias_de_Argentina()
    {
        var s = Nueva();
        s.Ofertar(100m, null, new DateOnly(2026, 12, 20), null, Ahora);

        Assert.False(s.PlazoFinalizado(DateTimeOffset.Parse("2026-12-21T02:59:59Z"))); // 23:59:59 del 20 en Argentina
        Assert.True(s.PlazoFinalizado(DateTimeOffset.Parse("2026-12-21T03:00:00Z")));
        Assert.Equal(new DateOnly(2026, 12, 20), SolicitudDeCanje.Hoy(DateTimeOffset.Parse("2026-12-21T02:59:59Z")));
        Assert.False(Nueva().PlazoFinalizado(Ahora.AddDays(60))); // sin oferta no hay plazo
    }

    [Fact]
    public void Plazo_finalizado_no_cambia_el_estado_y_solo_cuenta_con_la_oferta_pendiente()
    {
        var s = Cotizada();
        var tarde = DateTimeOffset.Parse("2026-12-23T03:00:00Z");

        Assert.True(s.PlazoFinalizado(tarde));
        Assert.Equal(EstadosDeCanje.Cotizada, s.Estado);

        s.Rechazar(1, tarde);
        Assert.False(s.PlazoFinalizado(tarde));
    }

    [Fact]
    public void Aceptar_exige_la_oferta_vigente_y_el_plazo()
    {
        var conDos = Cotizada();
        conDos.Ofertar(470_000m, null, new DateOnly(2026, 12, 24), Gestor, Ahora);
        Assert.Throws<InvalidOperationException>(() => conDos.Aceptar(1, Ahora));

        var vencida = Cotizada();
        Assert.Throws<InvalidOperationException>(() => vencida.Aceptar(1, DateTimeOffset.Parse("2026-12-23T03:00:00Z")));
        Assert.Equal(EstadosDeCanje.Cotizada, vencida.Estado);

        Assert.Throws<InvalidOperationException>(() => Nueva().Aceptar(1, Ahora));

        var s = Cotizada();
        var ahora = DateTimeOffset.Parse("2026-12-23T02:59:59Z");
        s.Aceptar(1, ahora);

        Assert.Equal(EstadosDeCanje.Aceptada, s.Estado);
        Assert.Equal(RespuestasDeOferta.Aceptada, s.OfertaVigente!.Respuesta);
        Assert.Equal(ahora, s.OfertaVigente.RespondidaEn);
        Assert.Equal(ahora, s.ActualizadaEn);
        Assert.Throws<InvalidOperationException>(() => s.Aceptar(1, ahora));
    }

    [Fact]
    public void Rechazar_exige_la_oferta_vigente_y_acepta_un_plazo_finalizado()
    {
        var conDos = Cotizada();
        conDos.Ofertar(470_000m, null, new DateOnly(2026, 12, 24), Gestor, Ahora);
        Assert.Throws<InvalidOperationException>(() => conDos.Rechazar(1, Ahora));
        Assert.Throws<InvalidOperationException>(() => Nueva().Rechazar(1, Ahora));

        var s = Cotizada();
        var tarde = DateTimeOffset.Parse("2026-12-25T12:00:00Z");
        s.Rechazar(1, tarde);

        Assert.Equal(EstadosDeCanje.Rechazada, s.Estado);
        Assert.Equal(RespuestasDeOferta.Rechazada, s.OfertaVigente!.Respuesta);
        Assert.Equal(tarde, s.OfertaVigente.RespondidaEn);
        Assert.Throws<InvalidOperationException>(() => s.Rechazar(1, tarde));
    }

    [Fact]
    public void Cancelar_solo_nueva_o_cotizada()
    {
        var aceptada = Cotizada();
        aceptada.Aceptar(1, Ahora);
        var rechazada = Cotizada();
        rechazada.Rechazar(1, Ahora);
        var cerrada = Nueva();
        cerrada.Cerrar(MotivosDeCierre.SinAcuerdo, null, Gestor, Ahora);

        Assert.Throws<InvalidOperationException>(() => aceptada.Cancelar(Ahora));
        Assert.Throws<InvalidOperationException>(() => rechazada.Cancelar(Ahora));
        Assert.Throws<InvalidOperationException>(() => cerrada.Cancelar(Ahora));

        var nueva = Nueva();
        var despues = Ahora.AddHours(1);
        nueva.Cancelar(despues);
        Assert.Equal(EstadosDeCanje.Cancelada, nueva.Estado);
        Assert.Equal(despues, nueva.CanceladaEn);
        Assert.Equal(despues, nueva.ActualizadaEn);
        Assert.Throws<InvalidOperationException>(() => nueva.Cancelar(despues));

        var cotizada = Cotizada();
        cotizada.Cancelar(Ahora);
        Assert.Equal(EstadosDeCanje.Cancelada, cotizada.Estado);
    }

    [Fact]
    public void Cerrar_desde_cualquier_estado_no_final_con_motivo()
    {
        var aceptada = Cotizada();
        aceptada.Aceptar(1, Ahora);
        aceptada.Cerrar(MotivosDeCierre.Concretada, "  Se llevó el 15 Pro  ", Gestor, Ahora);
        Assert.Equal(EstadosDeCanje.Cerrada, aceptada.Estado);
        Assert.Equal((MotivosDeCierre.Concretada, "Se llevó el 15 Pro", Gestor, Ahora),
            (aceptada.MotivoCierre, aceptada.NotaCierre, aceptada.CerradaPorUsuarioId, aceptada.CerradaEn));

        var cotizada = Cotizada();
        cotizada.Cerrar(MotivosDeCierre.SinAcuerdo, null, Gestor, Ahora);
        Assert.Equal(EstadosDeCanje.Cerrada, cotizada.Estado);
        Assert.Null(cotizada.NotaCierre);

        var nueva = Nueva();
        nueva.Cerrar("sin_acuerdo", null, Gestor, Ahora);
        Assert.Equal(EstadosDeCanje.Cerrada, nueva.Estado);

        var rechazada = Cotizada();
        rechazada.Rechazar(1, Ahora);
        rechazada.Cerrar(MotivosDeCierre.SinAcuerdo, null, Gestor, Ahora);
        Assert.Equal(EstadosDeCanje.Cerrada, rechazada.Estado);

        Assert.Throws<ArgumentException>(() => Nueva().Cerrar("otro", null, Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => Nueva().Cerrar(MotivosDeCierre.SinAcuerdo, new string('a', 501), Gestor, Ahora));
        Assert.Throws<InvalidOperationException>(() => nueva.Cerrar(MotivosDeCierre.SinAcuerdo, null, Gestor, Ahora));
        var cancelada = Nueva();
        cancelada.Cancelar(Ahora);
        Assert.Throws<InvalidOperationException>(() => cancelada.Cerrar(MotivosDeCierre.SinAcuerdo, null, Gestor, Ahora));
    }

    [Fact]
    public void El_texto_de_busqueda_lleva_numero_nombre_telefono_e_imei()
    {
        var s = Nueva();

        Assert.Contains("can-000007", s.TextoBusqueda);
        Assert.Contains("ana perez", s.TextoBusqueda);
        Assert.Contains("3498123456", s.TextoBusqueda);
        Assert.Contains("356938035643809", s.TextoBusqueda);
        Assert.True(s.TextoBusqueda.Length <= SolicitudDeCanje.LargoMaximoTextoBusqueda);
    }

    [Fact]
    public void Los_estados_abiertos_y_finales()
    {
        Assert.True(EstadosDeCanje.EsAbierta(EstadosDeCanje.Nueva));
        Assert.True(EstadosDeCanje.EsAbierta(EstadosDeCanje.Cotizada));
        Assert.True(EstadosDeCanje.EsAbierta(EstadosDeCanje.Aceptada));
        Assert.False(EstadosDeCanje.EsAbierta(EstadosDeCanje.Rechazada));
        Assert.True(EstadosDeCanje.EsFinal(EstadosDeCanje.Cerrada));
        Assert.True(EstadosDeCanje.EsFinal(EstadosDeCanje.Cancelada));
        Assert.False(EstadosDeCanje.EsFinal(EstadosDeCanje.Rechazada));
        Assert.Equal("Cotizada", EstadosDeCanje.Nombre(EstadosDeCanje.Cotizada));
        Assert.Equal("Se cayó la negociación", MotivosDeCierre.Catalogo[MotivosDeCierre.SinAcuerdo]);
    }
}
