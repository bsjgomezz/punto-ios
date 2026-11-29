using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Reparaciones;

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

    private static readonly string[] PermisosTecnico = [Permisos.ReparacionesReparar, Permisos.ReparacionesTrabajoTecnico];
    private static readonly string[] PermisosRecepcion = [Permisos.ReparacionesRecepcion, Permisos.PresupuestosGestionar];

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

    /// <summary>Orden 42 de Ana, con el técnico indicado, llevada por la máquina de estados hasta <paramref name="estado"/>.</summary>
    private OrdenReparacion Orden(Guid? tecnico, string problema = "Pantalla rota", string estado = EstadosDeReparacion.Recibido)
    {
        var orden = OrdenReparacion.Recibir(
            LocalId, _ana.Id, _iphone.Id, problema, [TiposDeReparacion.Pantalla], null, tecnico, null, null, null, null, Ahora);
        typeof(OrdenReparacion).GetProperty(nameof(OrdenReparacion.Numero))!.SetValue(orden, 42L);
        return OrdenesDePrueba.En(orden, estado, Ahora);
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
        var orden = Orden(Tecnico, estado: EstadosDeReparacion.EsperandoAprobacion);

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
        var orden = Orden(null, estado: EstadosDeReparacion.EsperandoAprobacion);

        await Notificador().PresupuestoRespondidoPorPortalAsync(orden, Version(orden, 2), true, Ahora, default);

        Assert.Equal([Recepcion, Admin], _notificaciones.Para(TiposDeNotificacion.PresupuestoRespondidoPortal));
        Assert.All(_notificaciones.Notificaciones, n => Assert.Contains("Versión 2,", n.Texto));
    }

    [Fact]
    public async Task Quien_es_tecnico_asignado_y_tambien_recepcion_recibe_un_solo_aviso()
    {
        var orden = Orden(Admin, estado: EstadosDeReparacion.EsperandoAprobacion);

        await Notificador().PresupuestoRespondidoPorPortalAsync(orden, Version(orden, 1), true, Ahora, default);

        Assert.Equal([Admin, Recepcion], _notificaciones.Para(TiposDeNotificacion.PresupuestoRespondidoPortal));
    }

    // ---- Presupuesto enviado ----

    [Fact]
    public async Task Presupuesto_enviado_avisa_a_recepcion_salvo_a_quien_lo_envio_y_al_tecnico_el_cambio_de_estado()
    {
        var orden = Orden(Tecnico, estado: EstadosDeReparacion.EsperandoAprobacion);

        await Notificador().PresupuestoEnviadoAsync(
            orden, Version(orden, 1), EstadosDeReparacion.Diagnosticando, Recepcion, Ahora, default);

        var presupuesto = Assert.Single(_notificaciones.Notificaciones, n => n.Tipo == TiposDeNotificacion.PresupuestoCreado);
        Assert.Equal(Admin, presupuesto.UsuarioId);
        Assert.Equal("Orden 42: presupuesto enviado al cliente", presupuesto.Titulo);
        Assert.Equal("Apple iPhone 13 de Ana Pérez. Versión 1, total $ 17.500,50.", presupuesto.Texto);

        var estado = Assert.Single(_notificaciones.Notificaciones, n => n.Tipo == TiposDeNotificacion.EstadoCambiado);
        Assert.Equal(Tecnico, estado.UsuarioId);
        Assert.Equal("Orden 42: presupuesto enviado, esperando la respuesta del cliente", estado.Titulo);
        Assert.Equal(
            "Apple iPhone 13 de Ana Pérez. Pasó de \"Diagnosticando\" a \"Esperando aprobación\".", estado.Texto);
        Assert.Equal(2, _notificaciones.Notificaciones.Count);
    }

    [Fact]
    public async Task Presupuesto_enviado_sin_cambio_de_estado_no_avisa_al_tecnico()
    {
        var orden = Orden(Tecnico, estado: EstadosDeReparacion.EsperandoAprobacion);

        await Notificador().PresupuestoEnviadoAsync(
            orden, Version(orden, 2), EstadosDeReparacion.EsperandoAprobacion, Admin, Ahora, default);

        Assert.Equal([Recepcion], _notificaciones.Para(TiposDeNotificacion.PresupuestoCreado));
        Assert.Single(_notificaciones.Notificaciones);
    }

    [Fact]
    public async Task Quien_recibe_el_aviso_del_presupuesto_no_recibe_ademas_el_del_cambio_de_estado()
    {
        // El administrador es el técnico asignado: tiene el permiso de Recepción, así que recibe solo el del presupuesto.
        var orden = Orden(Admin, estado: EstadosDeReparacion.EsperandoAprobacion);

        await Notificador().PresupuestoEnviadoAsync(
            orden, Version(orden, 1), EstadosDeReparacion.Diagnosticando, Recepcion, Ahora, default);

        Assert.Equal([Admin], _notificaciones.Para(TiposDeNotificacion.PresupuestoCreado));
        Assert.Empty(_notificaciones.Para(TiposDeNotificacion.EstadoCambiado));
    }

    [Fact]
    public async Task Presupuesto_enviado_por_el_tecnico_no_le_avisa_a_el()
    {
        var orden = Orden(Tecnico, estado: EstadosDeReparacion.EsperandoAprobacion);

        await Notificador().PresupuestoEnviadoAsync(
            orden, Version(orden, 1), EstadosDeReparacion.Diagnosticando, Tecnico, Ahora, default);

        Assert.Equal([Recepcion, Admin], _notificaciones.Para(TiposDeNotificacion.PresupuestoCreado));
        Assert.DoesNotContain(_notificaciones.Notificaciones, n => n.UsuarioId == Tecnico);
    }

    // ---- Cambio de estado ----

    [Fact]
    public async Task Un_cambio_de_estado_comun_avisa_solo_al_tecnico()
    {
        var orden = Orden(Tecnico, estado: EstadosDeReparacion.Diagnosticando);

        await Notificador().EstadoCambiadoAsync(orden, EstadosDeReparacion.Recibido, Recepcion, Ahora, default);

        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal(Tecnico, aviso.UsuarioId);
        Assert.Equal(TiposDeNotificacion.EstadoCambiado, aviso.Tipo);
        Assert.Equal("Orden 42: empezó el diagnóstico", aviso.Titulo);
        Assert.Equal("Apple iPhone 13 de Ana Pérez. Pasó de \"Recibido\" a \"Diagnosticando\".", aviso.Texto);
    }

    [Fact]
    public async Task Listo_para_retirar_avisa_tambien_a_recepcion_menos_a_quien_lo_hizo()
    {
        var orden = Orden(Tecnico, estado: EstadosDeReparacion.ListoParaRetirar);

        await Notificador().EstadoCambiadoAsync(orden, EstadosDeReparacion.Aprobado, Recepcion, Ahora, default);

        Assert.Equal([Tecnico, Admin], _notificaciones.Para(TiposDeNotificacion.EstadoCambiado));
        Assert.All(
            _notificaciones.Notificaciones, n => Assert.Equal("Orden 42: reparación terminada, lista para retirar", n.Titulo));
    }

    [Fact]
    public async Task No_realizarlo_hecho_por_el_tecnico_avisa_solo_a_recepcion()
    {
        var orden = Orden(Tecnico, estado: EstadosDeReparacion.Diagnosticando);
        orden.NoRealizar("No tiene arreglo: la placa está quemada.", Ahora);

        await Notificador().EstadoCambiadoAsync(orden, EstadosDeReparacion.Diagnosticando, Tecnico, Ahora, default);

        Assert.Equal([Recepcion, Admin], _notificaciones.Para(TiposDeNotificacion.EstadoCambiado));
        Assert.All(
            _notificaciones.Notificaciones, n => Assert.Equal("Orden 42: devolución sin reparar, lista para retirar", n.Titulo));
    }

    [Theory]
    [InlineData(EstadosDeReparacion.Recibido, "el equipo llegó al local")]
    [InlineData(EstadosDeReparacion.Aprobado, "presupuesto aprobado, a reparar")]
    [InlineData(EstadosDeReparacion.Entregado, "equipo entregado")]
    [InlineData(EstadosDeReparacion.Cancelado, "orden cancelada")]
    [InlineData("en_reparacion", "En reparación")]
    public void Cada_estado_tiene_su_titulo(string estado, string titulo) =>
        Assert.Equal(titulo, NotificadorDeReparaciones.QuePaso(estado));

    [Fact]
    public async Task Sin_cambio_real_sin_tecnico_o_hecho_por_el_tecnico_no_hay_aviso()
    {
        var notificador = Notificador();

        await notificador.EstadoCambiadoAsync(
            Orden(Tecnico, estado: EstadosDeReparacion.Diagnosticando), EstadosDeReparacion.Diagnosticando, Recepcion, Ahora, default);
        await notificador.EstadoCambiadoAsync(
            Orden(null, estado: EstadosDeReparacion.Diagnosticando), EstadosDeReparacion.Recibido, Recepcion, Ahora, default);
        await notificador.EstadoCambiadoAsync(
            Orden(Tecnico, estado: EstadosDeReparacion.Diagnosticando), EstadosDeReparacion.Recibido, Tecnico, Ahora, default);
        await notificador.EstadoCambiadoAsync(
            Orden(TecnicoDeBaja, estado: EstadosDeReparacion.Diagnosticando), EstadosDeReparacion.Recibido, Recepcion, Ahora, default);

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
