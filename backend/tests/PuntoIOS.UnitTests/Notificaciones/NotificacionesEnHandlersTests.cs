using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.ResponderPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.CambiarEstado;
using PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.EntregarOrden;
using PuntoIOS.Application.Features.Reparaciones.RecibirEquipo;
using PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Portal;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Portal;
using PuntoIOS.UnitTests.Proveedores;

namespace PuntoIOS.UnitTests.Notificaciones;

/// <summary>
/// Los handlers que generan avisos: solo cuando la acción se aplica. Un rechazo o una validación fallida no deja ningún
/// aviso, y tampoco la repetición idempotente del portal.
/// </summary>
public class NotificacionesEnHandlersTests
{
    private const string Ip = "203.0.113.7";

    private static readonly DateTimeOffset Ahora = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Tecnico = Guid.NewGuid();
    private static readonly Guid Recepcion = Guid.NewGuid();
    private static readonly Guid Admin = Guid.NewGuid();

    private static readonly string[] HastaEsperandoPresupuesto =
        [EstadosDeReparacion.EnPruebas, EstadosDeReparacion.EnDiagnostico, EstadosDeReparacion.EsperandoPresupuesto];

    private static readonly string[] HastaEsperandoAprobacion =
        [.. HastaEsperandoPresupuesto, EstadosDeReparacion.PresupuestoEnviado, EstadosDeReparacion.EsperandoAprobacion];

    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly DestinatariosEnMemoria _destinatarios = new();
    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly Cliente _ana;
    private readonly Dispositivo _iphone;

    public NotificacionesEnHandlersTests()
    {
        _destinatarios
            .Con(Tecnico, true, Permisos.ReparacionesReparar)
            .Con(Recepcion, true, Permisos.ReparacionesEntregar)
            .Con(Admin, true, [.. Permisos.Catalogo.Keys]);
        _ana = Cliente.Registrar(LocalId, "Ana", "Pérez", "3498 111111", null, null, null, null, Ahora);
        _clientes.Clientes.Add(_ana);
        _iphone = Dispositivo.Registrar(LocalId, _ana.Id, "Apple", "iPhone 13", null, null, null, null, null, Ahora);
        _dispositivos.Dispositivos.Add(_iphone);
    }

    private NotificadorDeReparaciones Notificador() => new(_notificaciones, _destinatarios, _clientes, _dispositivos);

    /// <summary>Orden de Ana asignada al técnico, llevada directo en el dominio por <paramref name="camino"/>.</summary>
    private OrdenReparacion Orden(params string[] camino)
    {
        var orden = OrdenReparacion.Recibir(
            LocalId, _ana.Id, _iphone.Id, "Pantalla rota", [TiposDeReparacion.Pantalla], null, Tecnico, null, null, null, null,
            Ahora.AddDays(-1));
        foreach (var estado in camino)
        {
            orden.CambiarEstado(estado);
        }

        _ordenes.Ordenes.Add(orden);
        return orden;
    }

    private VersionDePresupuesto Version(OrdenReparacion orden, int numero)
    {
        var version = VersionDePresupuesto.Crear(
            LocalId, orden.Id, numero, [new ItemDePresupuesto("Pantalla OLED", TiposDeItemPresupuesto.Repuesto, 15000m)],
            Recepcion, Ahora.AddHours(-2));
        _ordenes.VersionesPresupuesto.Add(version);
        return version;
    }

    private CambiarEstadoOrdenHandler CambiarEstado(Guid actor) =>
        new(_ordenes, _clientes, _dispositivos, _auditoria, new DirectorioFijo([]), new LocalFijo(LocalId),
            new UsuarioFijo(actor), new RelojFijo(Ahora), Notificador());

    private EntregarOrdenHandler Entregar() =>
        new(_ordenes, _clientes, _dispositivos, _auditoria, new DirectorioFijo([]), new LocalFijo(LocalId),
            new UsuarioFijo(Recepcion), new RelojFijo(Ahora), Notificador());

    private ResponderPresupuestoHandler Responder() =>
        new(_ordenes, _clientes, _dispositivos, _auditoria, new DirectorioFijo([]), new LocalFijo(LocalId),
            new UsuarioFijo(Recepcion), new RelojFijo(Ahora), Notificador());

    private CrearVersionPresupuestoHandler CrearPresupuesto() =>
        new(_ordenes, _clientes, _dispositivos, new ProveedorRepoEnMemoria(), _auditoria, new DirectorioFijo([]), new LocalFijo(LocalId),
            new UsuarioFijo(Recepcion), new RelojFijo(Ahora), Notificador());

    private RecibirEquipoHandler Recibir(Guid actor) =>
        new(_ordenes, _clientes, _dispositivos, _auditoria,
            new DirectorioFijo([], [new UsuarioResumen(Tecnico, "Técnico 1")]), new CifradoDePrueba(),
            new LocalFijo(LocalId), new UsuarioFijo(actor), new RelojFijo(Ahora), Notificador());

    private RecibirEquipoCommand Recepcionar(string? problema = "No carga") =>
        new(_ana.Id, _iphone.Id, null, problema, [TiposDeReparacion.ConectorDeCarga], null, Tecnico, null, null, null);

    // ---- Cambio de estado ----

    [Fact]
    public async Task Cambiar_estado_avisa_al_tecnico_y_una_transicion_invalida_no_avisa_nada()
    {
        var orden = Orden();

        var invalida = await CambiarEstado(Recepcion).HandleAsync(
            new CambiarEstadoOrdenCommand(orden.Id, EstadosDeReparacion.ListoParaRetirar), default);
        var inexistente = await CambiarEstado(Recepcion).HandleAsync(
            new CambiarEstadoOrdenCommand(orden.Id, "teletransportado"), default);

        Assert.Equal("transicion_invalida", invalida.Error!.Codigo);
        Assert.Equal("estado_invalido", inexistente.Error!.Codigo);
        Assert.Empty(_notificaciones.Notificaciones);

        var valida = await CambiarEstado(Recepcion).HandleAsync(
            new CambiarEstadoOrdenCommand(orden.Id, EstadosDeReparacion.EnPruebas), default);

        Assert.True(valida.EsExitoso);
        Assert.Equal([Tecnico], _notificaciones.Para(TiposDeNotificacion.EstadoCambiado));
        Assert.Single(_notificaciones.Notificaciones);
    }

    [Fact]
    public async Task Cambiar_estado_hecho_por_el_propio_tecnico_no_le_avisa()
    {
        var orden = Orden();

        await CambiarEstado(Tecnico).HandleAsync(new CambiarEstadoOrdenCommand(orden.Id, EstadosDeReparacion.EnPruebas), default);

        Assert.Empty(_notificaciones.Notificaciones);
    }

    // ---- Entrega ----

    [Fact]
    public async Task Entregar_avisa_al_tecnico_y_una_entrega_rechazada_no_avisa_nada()
    {
        var noEntregable = Orden();
        var fuera = await Entregar().HandleAsync(
            new EntregarOrdenCommand(noEntregable.Id, OpcionesDeGarantia.Dias30, 1000m, MetodosDePago.Efectivo), default);
        var lista = Orden(
            [.. HastaEsperandoAprobacion, EstadosDeReparacion.Aprobado, EstadosDeReparacion.EnReparacion,
             EstadosDeReparacion.ReparacionCompletada, EstadosDeReparacion.ListoParaRetirar]);
        var invalida = await Entregar().HandleAsync(
            new EntregarOrdenCommand(lista.Id, "garantia_inventada", 1000m, MetodosDePago.Efectivo), default);

        Assert.Equal("fuera_de_estado_entregable", fuera.Error!.Codigo);
        Assert.Equal("entrega_invalida", invalida.Error!.Codigo);
        Assert.Empty(_notificaciones.Notificaciones);

        var entregada = await Entregar().HandleAsync(
            new EntregarOrdenCommand(lista.Id, OpcionesDeGarantia.Dias30, 1000m, MetodosDePago.Efectivo), default);

        Assert.True(entregada.EsExitoso);
        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal(Tecnico, aviso.UsuarioId);
        Assert.Equal(TiposDeNotificacion.EstadoCambiado, aviso.Tipo);
        Assert.EndsWith(": Entregado", aviso.Titulo);
    }

    // ---- Respuesta del personal ----

    [Fact]
    public async Task Responder_el_presupuesto_avisa_solo_al_tecnico_y_un_rechazo_no_avisa_nada()
    {
        var sinPresupuesto = Orden(HastaEsperandoPresupuesto);
        var fuera = await Responder().HandleAsync(new ResponderPresupuestoCommand(sinPresupuesto.Id, true), default);
        var orden = Orden(HastaEsperandoAprobacion);
        var vigente = Version(orden, 1);
        vigente.RegistrarRespuesta(true, Recepcion, Ahora);
        var yaRespondido = await Responder().HandleAsync(new ResponderPresupuestoCommand(orden.Id, true), default);

        Assert.Equal("fuera_de_esperando_aprobacion", fuera.Error!.Codigo);
        Assert.Equal("presupuesto_ya_respondido", yaRespondido.Error!.Codigo);
        Assert.Empty(_notificaciones.Notificaciones);

        var otra = Orden(HastaEsperandoAprobacion);
        Version(otra, 1);
        var aprobada = await Responder().HandleAsync(new ResponderPresupuestoCommand(otra.Id, true), default);

        Assert.True(aprobada.EsExitoso);
        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal(Tecnico, aviso.UsuarioId);
        Assert.EndsWith(": Aprobado", aviso.Titulo);
    }

    // ---- Presupuesto ----

    [Fact]
    public async Task Crear_presupuesto_avisa_a_recepcion_y_al_tecnico_y_uno_invalido_no_avisa_nada()
    {
        var orden = Orden(HastaEsperandoPresupuesto);

        var invalido = await CrearPresupuesto().HandleAsync(new CrearVersionPresupuestoCommand(orden.Id, []), default);
        var entregada = Orden(
            [.. HastaEsperandoAprobacion, EstadosDeReparacion.PresupuestoRechazado, EstadosDeReparacion.Entregado]);
        var finalizada = await CrearPresupuesto().HandleAsync(
            new CrearVersionPresupuestoCommand(entregada.Id, [new("Cambio de pantalla", TiposDeItemPresupuesto.ManoDeObra, 100m)]), default);

        Assert.Equal("presupuesto_invalido", invalido.Error!.Codigo);
        Assert.Equal("orden_finalizada", finalizada.Error!.Codigo);
        Assert.Empty(_notificaciones.Notificaciones);

        var creado = await CrearPresupuesto().HandleAsync(
            new CrearVersionPresupuestoCommand(orden.Id, [new("Cambio de pantalla", TiposDeItemPresupuesto.ManoDeObra, 100m)]), default);

        Assert.True(creado.EsExitoso);
        Assert.Equal([Admin], _notificaciones.Para(TiposDeNotificacion.PresupuestoCreado));
        Assert.Equal([Tecnico], _notificaciones.Para(TiposDeNotificacion.EstadoCambiado));
        Assert.Equal(2, _notificaciones.Notificaciones.Count);
    }

    [Fact]
    public async Task Un_presupuesto_tras_un_rechazo_manda_un_solo_aviso_de_estado_al_tecnico()
    {
        var orden = Orden([.. HastaEsperandoAprobacion, EstadosDeReparacion.PresupuestoRechazado]);
        Version(orden, 1);

        await CrearPresupuesto().HandleAsync(
            new CrearVersionPresupuestoCommand(orden.Id, [new("Cambio de pantalla", TiposDeItemPresupuesto.ManoDeObra, 100m)]), default);

        Assert.Equal(EstadosDeReparacion.PresupuestoEnviado, orden.Estado);
        var aviso = Assert.Single(_notificaciones.Notificaciones, n => n.Tipo == TiposDeNotificacion.EstadoCambiado);
        Assert.Equal(Tecnico, aviso.UsuarioId);
        Assert.Contains("Pasó de \"Presupuesto rechazado\" a \"Presupuesto enviado\"", aviso.Texto);
    }

    // ---- Recepción del equipo ----

    [Fact]
    public async Task Recibir_un_equipo_asignado_avisa_al_tecnico_dentro_de_una_transaccion()
    {
        var resultado = await Recibir(Recepcion).HandleAsync(Recepcionar(), default);

        Assert.True(resultado.EsExitoso);
        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal(Tecnico, aviso.UsuarioId);
        Assert.Equal(TiposDeNotificacion.EquipoRecibido, aviso.Tipo);
        Assert.Equal(resultado.Valor!.Id, aviso.EntidadId);
        Assert.Equal(1, _ordenes.EjecucionesEnTransaccion);
        Assert.Equal(2, _ordenes.Guardados); // la orden (para tener su número) y después el aviso
    }

    [Fact]
    public async Task Recibir_rechazado_o_hecho_por_el_propio_tecnico_no_avisa()
    {
        var invalido = await Recibir(Recepcion).HandleAsync(Recepcionar(problema: "  "), default);

        Assert.Equal("problema_obligatorio", invalido.Error!.Codigo);
        Assert.Equal(0, _ordenes.EjecucionesEnTransaccion);
        Assert.Equal(0, _ordenes.Guardados);

        var propio = await Recibir(Tecnico).HandleAsync(Recepcionar(), default);

        Assert.True(propio.EsExitoso);
        Assert.Empty(_notificaciones.Notificaciones);
        Assert.Equal(1, _ordenes.Guardados);
    }

    // ---- Portal ----

    [Fact]
    public async Task El_portal_avisa_solo_cuando_aplica_la_respuesta_no_en_la_repeticion_ni_en_los_rechazos()
    {
        var reloj = new RelojFijo(Ahora);
        var control = new ControlDeIntentosEnMemoria(
            new PortalOptions { ConsultasPorMinutoPorIp = 1000, ConsultasPorMinutoPorCodigo = 1000 }, reloj);
        var codigo = CodigoSeguimiento.Generar();
        _ana.AsignarCodigoSeguimiento(CodigoSeguimiento.Huella(codigo), "cifrado", Ahora);
        var orden = Orden(HastaEsperandoAprobacion);
        typeof(OrdenReparacion).GetProperty(nameof(OrdenReparacion.Numero))!.SetValue(orden, 7L);
        Version(orden, 1);
        var portal = new ResponderPresupuestoPortalHandler(
            control, new BitacoraEnMemoria(), _clientes, _dispositivos, _ordenes, _auditoria, reloj, Notificador());

        var desactualizada = await portal.HandleAsync(new ResponderPresupuestoPortalCommand(codigo, 7, 2, true, Ip), default);
        Assert.Equal(ResponderPresupuestoPortalHandler.PresupuestoDesactualizado, desactualizada.Error!.Codigo);
        Assert.Empty(_notificaciones.Notificaciones);

        var aplicada = await portal.HandleAsync(new ResponderPresupuestoPortalCommand(codigo, 7, 1, true, Ip), default);
        Assert.True(aplicada.EsExitoso);
        Assert.Equal([Tecnico, Recepcion, Admin], _notificaciones.Para(TiposDeNotificacion.PresupuestoRespondidoPortal));
        Assert.Equal(3, _notificaciones.Notificaciones.Count);
        Assert.All(_notificaciones.Notificaciones, n => Assert.Equal("Orden 7: el cliente aprobó el presupuesto", n.Titulo));

        var repetida = await portal.HandleAsync(new ResponderPresupuestoPortalCommand(codigo, 7, 1, true, Ip), default);
        var contraria = await portal.HandleAsync(new ResponderPresupuestoPortalCommand(codigo, 7, 1, false, Ip), default);

        Assert.True(repetida.EsExitoso);
        Assert.Equal(ResponderPresupuestoPortalHandler.PresupuestoYaRespondido, contraria.Error!.Codigo);
        Assert.Equal(3, _notificaciones.Notificaciones.Count);
    }
}
