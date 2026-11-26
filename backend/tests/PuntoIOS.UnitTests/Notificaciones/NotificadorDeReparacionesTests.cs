using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Clientes;

namespace PuntoIOS.UnitTests.Notificaciones;

public class NotificadorDeReparacionesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();

    // Personal: técnico, recepcionista, administrador (todos los permisos) y bajas de cada rol.
    private static readonly Guid Tecnico = Guid.NewGuid();
    private static readonly Guid Recepcion = Guid.NewGuid();
    private static readonly Guid Admin = Guid.NewGuid();
    private static readonly Guid TecnicoDeBaja = Guid.NewGuid();
    private static readonly Guid RecepcionDeBaja = Guid.NewGuid();

    private static readonly string[] PermisosTecnico = [Permisos.ReparacionesReparar, Permisos.ReparacionesCambiarEstado];
    private static readonly string[] PermisosRecepcion = [Permisos.ReparacionesEntregar, Permisos.ReparacionesCambiarEstado];

    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly DestinatariosEnMemoria _destinatarios = new();
    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly Cliente _ana;
    private readonly Dispositivo _iphone;

    public NotificadorDeReparacionesTests()
    {
        _destinatarios
            .Con(Tecnico, true, PermisosTecnico)
            .Con(Recepcion, true, PermisosRecepcion)
            .Con(Admin, true, [.. Permisos.Catalogo.Keys])
            .Con(TecnicoDeBaja, false, PermisosTecnico)
            .Con(RecepcionDeBaja, false, PermisosRecepcion);
        _ana = Cliente.Registrar(LocalId, "Ana", "Pérez", "3498 111111", null, null, null, null, Ahora);
        _clientes.Clientes.Add(_ana);
        _iphone = Dispositivo.Registrar(LocalId, _ana.Id, "Apple", "iPhone 13", null, null, null, null, null, Ahora);
        _dispositivos.Dispositivos.Add(_iphone);
    }

    private NotificadorDeReparaciones Notificador() => new(_notificaciones, _destinatarios, _clientes, _dispositivos);

    /// <summary>Orden 42 de Ana, con el técnico indicado, llevada por la máquina de estados por <paramref name="camino"/>.</summary>
    private OrdenReparacion Orden(Guid? tecnico, string problema = "Pantalla rota", params string[] camino)
    {
        var orden = OrdenReparacion.Recibir(
            LocalId, _ana.Id, _iphone.Id, problema, [TiposDeReparacion.Pantalla], null, tecnico, null, null, null, null, Ahora);
        typeof(OrdenReparacion).GetProperty(nameof(OrdenReparacion.Numero))!.SetValue(orden, 42L);
        foreach (var estado in camino)
        {
            orden.CambiarEstado(estado);
        }

        return orden;
    }

    private static VersionDePresupuesto Version(OrdenReparacion orden, int numero) =>
        VersionDePresupuesto.Crear(
            LocalId,
            orden.Id,
            numero,
            [
                new ItemDePresupuesto("Pantalla OLED", TiposDeItemPresupuesto.Repuesto, 15000m),
                new ItemDePresupuesto("Cambio de pantalla", TiposDeItemPresupuesto.ManoDeObra, 2500.50m),
            ],
            Recepcion,
            Ahora);

    private static readonly string[] HastaEsperandoPresupuesto =
        [EstadosDeReparacion.EnPruebas, EstadosDeReparacion.EnDiagnostico, EstadosDeReparacion.EsperandoPresupuesto];

    private static readonly string[] HastaEsperandoAprobacion =
        [.. HastaEsperandoPresupuesto, EstadosDeReparacion.PresupuestoEnviado, EstadosDeReparacion.EsperandoAprobacion];

    private static readonly string[] HastaReparacionCompletada =
    [
        .. HastaEsperandoAprobacion, EstadosDeReparacion.Aprobado, EstadosDeReparacion.EnReparacion,
        EstadosDeReparacion.ReparacionCompletada,
    ];

    // ---- Equipo recibido ----

    [Fact]
    public async Task Equipo_recibido_avisa_al_tecnico_asignado_con_equipo_cliente_y_problema()
    {
        var orden = Orden(Tecnico);

        var agrego = await Notificador().EquipoRecibidoAsync(orden, _ana, _iphone, Recepcion, Ahora, default);

        Assert.True(agrego);
        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal(Tecnico, aviso.UsuarioId);
        Assert.Equal(TiposDeNotificacion.EquipoRecibido, aviso.Tipo);
        Assert.Equal("Orden 42: te asignaron un equipo", aviso.Titulo);
        Assert.Equal("Apple iPhone 13 de Ana Pérez. Problema informado: \"Pantalla rota\"", aviso.Texto);
        Assert.Equal($"/reparaciones/{orden.Id}", aviso.Enlace);
        Assert.Equal(orden.Id, aviso.EntidadId);
        Assert.Equal(LocalId, aviso.LocalId);
        Assert.Equal(Ahora, aviso.CreadaEn);
        Assert.Null(aviso.LeidaEn);
    }

    [Fact]
    public async Task Equipo_recibido_recorta_un_problema_largo()
    {
        var orden = Orden(Tecnico, problema: new string('x', 1500));

        await Notificador().EquipoRecibidoAsync(orden, _ana, _iphone, Recepcion, Ahora, default);

        var texto = Assert.Single(_notificaciones.Notificaciones).Texto;
        var problema = texto[(texto.IndexOf('"') + 1)..^1];
        Assert.Equal(NotificadorDeReparaciones.LargoMaximoProblemaEnTexto, problema.Length);
        Assert.EndsWith(Notificacion.Puntos, problema);
    }

    [Fact]
    public async Task Equipo_recibido_no_avisa_si_no_hay_tecnico_si_lo_recibio_el_mismo_o_si_esta_de_baja()
    {
        var notificador = Notificador();

        Assert.False(await notificador.EquipoRecibidoAsync(Orden(null), _ana, _iphone, Recepcion, Ahora, default));
        Assert.False(await notificador.EquipoRecibidoAsync(Orden(Tecnico), _ana, _iphone, Tecnico, Ahora, default));
        Assert.False(await notificador.EquipoRecibidoAsync(Orden(TecnicoDeBaja), _ana, _iphone, Recepcion, Ahora, default));

        Assert.Empty(_notificaciones.Notificaciones);
    }

    // ---- Respuesta del cliente desde el portal ----

    [Theory]
    [InlineData(true, "Orden 42: el cliente aprobó el presupuesto")]
    [InlineData(false, "Orden 42: el cliente rechazó el presupuesto")]
    public async Task Respuesta_del_portal_avisa_al_tecnico_y_a_recepcion_activos(bool aprobado, string titulo)
    {
        var orden = Orden(Tecnico, camino: HastaEsperandoAprobacion);

        await Notificador().PresupuestoRespondidoPorPortalAsync(orden, Version(orden, 1), aprobado, Ahora, default);

        Assert.Equal([Tecnico, Recepcion, Admin], _notificaciones.Para(TiposDeNotificacion.PresupuestoRespondidoPortal));
        Assert.Equal(3, _notificaciones.Notificaciones.Count);
        Assert.All(_notificaciones.Notificaciones, n =>
        {
            Assert.Equal(titulo, n.Titulo);
            Assert.Equal("Apple iPhone 13 de Ana Pérez. Versión 1, total $ 17.500,50.", n.Texto);
            Assert.Equal($"/reparaciones/{orden.Id}", n.Enlace);
        });
    }

    [Fact]
    public async Task Respuesta_del_portal_sin_tecnico_avisa_solo_a_recepcion()
    {
        var orden = Orden(null, camino: HastaEsperandoAprobacion);

        await Notificador().PresupuestoRespondidoPorPortalAsync(orden, Version(orden, 2), true, Ahora, default);

        Assert.Equal([Recepcion, Admin], _notificaciones.Para(TiposDeNotificacion.PresupuestoRespondidoPortal));
        Assert.All(_notificaciones.Notificaciones, n => Assert.Contains("Versión 2,", n.Texto));
    }

    [Fact]
    public async Task Quien_es_tecnico_asignado_y_tambien_recepcion_recibe_un_solo_aviso()
    {
        var orden = Orden(Admin, camino: HastaEsperandoAprobacion);

        await Notificador().PresupuestoRespondidoPorPortalAsync(orden, Version(orden, 1), true, Ahora, default);

        Assert.Equal([Admin, Recepcion], _notificaciones.Para(TiposDeNotificacion.PresupuestoRespondidoPortal));
    }

    // ---- Presupuesto creado ----

    [Fact]
    public async Task Presupuesto_creado_avisa_a_recepcion_salvo_a_quien_lo_creo_y_al_tecnico_el_cambio_de_estado()
    {
        var orden = Orden(Tecnico, camino: HastaEsperandoPresupuesto);
        orden.CambiarEstado(EstadosDeReparacion.PresupuestoEnviado);

        await Notificador().PresupuestoCreadoAsync(
            orden, Version(orden, 1), EstadosDeReparacion.EsperandoPresupuesto, Recepcion, Ahora, default);

        var presupuesto = Assert.Single(_notificaciones.Notificaciones, n => n.Tipo == TiposDeNotificacion.PresupuestoCreado);
        Assert.Equal(Admin, presupuesto.UsuarioId);
        Assert.Equal("Orden 42: presupuesto listo para enviar", presupuesto.Titulo);
        Assert.Equal("Apple iPhone 13 de Ana Pérez. Versión 1, total $ 17.500,50.", presupuesto.Texto);

        var estado = Assert.Single(_notificaciones.Notificaciones, n => n.Tipo == TiposDeNotificacion.EstadoCambiado);
        Assert.Equal(Tecnico, estado.UsuarioId);
        Assert.Equal("Orden 42: Presupuesto enviado", estado.Titulo);
        Assert.Equal(
            "Apple iPhone 13 de Ana Pérez. Pasó de \"Esperando presupuesto\" a \"Presupuesto enviado\".", estado.Texto);
        Assert.Equal(2, _notificaciones.Notificaciones.Count);
    }

    [Fact]
    public async Task Presupuesto_creado_tras_un_rechazo_manda_un_solo_cambio_de_estado_con_el_estado_final()
    {
        var orden = Orden(Tecnico, camino: [.. HastaEsperandoAprobacion, EstadosDeReparacion.PresupuestoRechazado]);
        orden.CambiarEstado(EstadosDeReparacion.EsperandoPresupuesto);
        orden.CambiarEstado(EstadosDeReparacion.PresupuestoEnviado);

        await Notificador().PresupuestoCreadoAsync(
            orden, Version(orden, 2), EstadosDeReparacion.PresupuestoRechazado, Recepcion, Ahora, default);

        var estado = Assert.Single(_notificaciones.Notificaciones, n => n.Tipo == TiposDeNotificacion.EstadoCambiado);
        Assert.Equal(Tecnico, estado.UsuarioId);
        Assert.Equal(
            "Apple iPhone 13 de Ana Pérez. Pasó de \"Presupuesto rechazado\" a \"Presupuesto enviado\".", estado.Texto);
        var presupuesto = Assert.Single(_notificaciones.Notificaciones, n => n.Tipo == TiposDeNotificacion.PresupuestoCreado);
        Assert.Equal("Orden 42: nueva versión del presupuesto", presupuesto.Titulo);
    }

    [Fact]
    public async Task Presupuesto_creado_sin_cambio_de_estado_no_avisa_al_tecnico()
    {
        var orden = Orden(Tecnico, camino: [.. HastaEsperandoPresupuesto, EstadosDeReparacion.PresupuestoEnviado]);

        await Notificador().PresupuestoCreadoAsync(
            orden, Version(orden, 2), EstadosDeReparacion.PresupuestoEnviado, Admin, Ahora, default);

        Assert.Equal([Recepcion], _notificaciones.Para(TiposDeNotificacion.PresupuestoCreado));
        Assert.Single(_notificaciones.Notificaciones);
    }

    [Fact]
    public async Task Quien_recibe_el_aviso_del_presupuesto_no_recibe_ademas_el_del_cambio_de_estado()
    {
        // El administrador es el técnico asignado: tiene el permiso de Recepción, así que recibe solo el del presupuesto.
        var orden = Orden(Admin, camino: HastaEsperandoPresupuesto);
        orden.CambiarEstado(EstadosDeReparacion.PresupuestoEnviado);

        await Notificador().PresupuestoCreadoAsync(
            orden, Version(orden, 1), EstadosDeReparacion.EsperandoPresupuesto, Recepcion, Ahora, default);

        Assert.Equal([Admin], _notificaciones.Para(TiposDeNotificacion.PresupuestoCreado));
        Assert.Empty(_notificaciones.Para(TiposDeNotificacion.EstadoCambiado));
    }

    [Fact]
    public async Task Presupuesto_creado_por_el_tecnico_no_le_avisa_a_el()
    {
        var orden = Orden(Tecnico, camino: HastaEsperandoPresupuesto);
        orden.CambiarEstado(EstadosDeReparacion.PresupuestoEnviado);

        await Notificador().PresupuestoCreadoAsync(
            orden, Version(orden, 1), EstadosDeReparacion.EsperandoPresupuesto, Tecnico, Ahora, default);

        Assert.Equal([Recepcion, Admin], _notificaciones.Para(TiposDeNotificacion.PresupuestoCreado));
        Assert.DoesNotContain(_notificaciones.Notificaciones, n => n.UsuarioId == Tecnico);
    }

    // ---- Cambio de estado ----

    [Fact]
    public async Task Un_cambio_de_estado_comun_avisa_solo_al_tecnico()
    {
        var orden = Orden(Tecnico, camino: [EstadosDeReparacion.EnPruebas]);

        await Notificador().EstadoCambiadoAsync(orden, EstadosDeReparacion.Recibido, Recepcion, Ahora, default);

        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal(Tecnico, aviso.UsuarioId);
        Assert.Equal(TiposDeNotificacion.EstadoCambiado, aviso.Tipo);
        Assert.Equal("Orden 42: En pruebas", aviso.Titulo);
        Assert.Equal("Apple iPhone 13 de Ana Pérez. Pasó de \"Recibido\" a \"En pruebas\".", aviso.Texto);
    }

    [Fact]
    public async Task Listo_para_retirar_avisa_tambien_a_recepcion_menos_a_quien_lo_hizo()
    {
        var orden = Orden(Tecnico, camino: [.. HastaReparacionCompletada, EstadosDeReparacion.ListoParaRetirar]);

        await Notificador().EstadoCambiadoAsync(orden, EstadosDeReparacion.ReparacionCompletada, Recepcion, Ahora, default);

        Assert.Equal([Tecnico, Admin], _notificaciones.Para(TiposDeNotificacion.EstadoCambiado));
        Assert.All(_notificaciones.Notificaciones, n => Assert.Equal("Orden 42: Listo para retirar", n.Titulo));
    }

    [Fact]
    public async Task Irreparable_hecho_por_el_tecnico_avisa_solo_a_recepcion()
    {
        var orden = Orden(Tecnico, camino: [EstadosDeReparacion.EnPruebas, EstadosDeReparacion.EnDiagnostico, EstadosDeReparacion.Irreparable]);

        await Notificador().EstadoCambiadoAsync(orden, EstadosDeReparacion.EnDiagnostico, Tecnico, Ahora, default);

        Assert.Equal([Recepcion, Admin], _notificaciones.Para(TiposDeNotificacion.EstadoCambiado));
    }

    [Fact]
    public async Task Sin_cambio_real_sin_tecnico_o_hecho_por_el_tecnico_no_hay_aviso()
    {
        var notificador = Notificador();

        await notificador.EstadoCambiadoAsync(
            Orden(Tecnico, camino: [EstadosDeReparacion.EnPruebas]), EstadosDeReparacion.EnPruebas, Recepcion, Ahora, default);
        await notificador.EstadoCambiadoAsync(
            Orden(null, camino: [EstadosDeReparacion.EnPruebas]), EstadosDeReparacion.Recibido, Recepcion, Ahora, default);
        await notificador.EstadoCambiadoAsync(
            Orden(Tecnico, camino: [EstadosDeReparacion.EnPruebas]), EstadosDeReparacion.Recibido, Tecnico, Ahora, default);
        await notificador.EstadoCambiadoAsync(
            Orden(TecnicoDeBaja, camino: [EstadosDeReparacion.EnPruebas]), EstadosDeReparacion.Recibido, Recepcion, Ahora, default);

        Assert.Empty(_notificaciones.Notificaciones);
    }

    [Theory]
    [InlineData("0", "$ 0,00")]
    [InlineData("17500.5", "$ 17.500,50")]
    [InlineData("1234567.89", "$ 1.234.567,89")]
    [InlineData("999", "$ 999,00")]
    public void Los_montos_van_en_pesos_argentinos(string monto, string esperado)
    {
        Assert.Equal(esperado, NotificadorDeReparaciones.Pesos(decimal.Parse(monto, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
