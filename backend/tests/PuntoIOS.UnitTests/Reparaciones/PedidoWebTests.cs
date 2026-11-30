using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.SolicitarReparacionWeb;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Reparaciones;

public class PedidoWebTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Recepcion = Guid.NewGuid();
    private static readonly Guid Administrador = Guid.NewGuid();

    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly BitacoraEnMemoria _bitacora = new();
    private readonly DestinatariosEnMemoria _destinatarios = new DestinatariosEnMemoria()
        .Con(Recepcion, true, Permisos.ReparacionesRecepcion)
        .Con(Administrador, true, Permisos.ReparacionesCancelar);

    private SolicitarReparacionWebHandler Handler(TimeProvider? reloj = null) =>
        new(
            _ordenes,
            _clientes,
            _dispositivos,
            _auditoria,
            new NotificadorDeReparaciones(_notificaciones, _destinatarios, _clientes, _dispositivos),
            _bitacora,
            new LocalFijo(LocalId),
            reloj ?? new RelojFijo(Ahora));

    private static SolicitarReparacionWebCommand Valido(
        string? nombre = "Ana", string? apellido = "Pérez", string? telefono = "3498 111111",
        string? marca = null, string? modelo = "iPhone 13 Pro", string? problema = "No enciende desde ayer",
        string? sitioWeb = null, long? abiertoHaceMs = 5000, string? ip = "1.2.3.4") =>
        new(nombre, apellido, telefono, marca, modelo, problema, sitioWeb, abiertoHaceMs, ip);

    private sealed class BitacoraEnMemoria : IBitacoraDePedidosWeb
    {
        public List<(string Ip, MotivoDeDescarteWeb Motivo)> Descartados { get; } = [];

        public void PedidoDescartado(string ip, MotivoDeDescarteWeb motivo) => Descartados.Add((ip, motivo));
    }

    [Theory]
    [InlineData("", "Pérez", "3498 111111", "iPhone 13", "No enciende desde ayer", "nombre_invalido")]
    [InlineData("Ana", "", "3498 111111", "iPhone 13", "No enciende desde ayer", "apellido_invalido")]
    [InlineData("Ana", "Pérez", "12345", "iPhone 13", "No enciende desde ayer", "telefono_invalido")]
    [InlineData("Ana", "Pérez", "3498 111111", "x", "No enciende desde ayer", "modelo_invalido")]
    [InlineData("Ana", "Pérez", "3498 111111", "iPhone 13", "corto", "problema_invalido")]
    public async Task Valida_campos(string nombre, string apellido, string telefono, string modelo, string problema, string codigo)
    {
        var resultado = await Handler().HandleAsync(Valido(nombre, apellido, telefono, modelo: modelo, problema: problema), default);

        Assert.False(resultado.EsExitoso);
        Assert.Equal(TipoError.Validacion, resultado.Error!.Tipo);
        Assert.Equal(codigo, resultado.Error.Codigo);
        Assert.Empty(_clientes.Clientes);
        Assert.Empty(_ordenes.Ordenes);
    }

    [Fact]
    public async Task Campo_trampa_responde_202_con_numero_reservado_y_no_guarda_nada()
    {
        var resultado = await Handler().HandleAsync(Valido(sitioWeb: "http://spam.test"), default);

        Assert.True(resultado.EsExitoso);
        Assert.True(resultado.Valor!.NumeroOrden > 0);
        Assert.Empty(_clientes.Clientes);
        Assert.Empty(_dispositivos.Dispositivos);
        Assert.Empty(_ordenes.Ordenes);
        Assert.Empty(_notificaciones.Notificaciones);
        Assert.Equal([("1.2.3.4", MotivoDeDescarteWeb.SitioWeb)], _bitacora.Descartados);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(2999L)]
    public async Task Formulario_muy_rapido_o_sin_tiempo_se_descarta_igual(long? abiertoHaceMs)
    {
        var resultado = await Handler().HandleAsync(Valido(abiertoHaceMs: abiertoHaceMs), default);

        Assert.True(resultado.EsExitoso);
        Assert.True(resultado.Valor!.NumeroOrden > 0);
        Assert.Empty(_ordenes.Ordenes);
        Assert.Equal([("1.2.3.4", MotivoDeDescarteWeb.MuyRapido)], _bitacora.Descartados);
    }

    [Fact]
    public async Task En_el_limite_de_3_segundos_el_pedido_se_acepta()
    {
        var resultado = await Handler().HandleAsync(Valido(abiertoHaceMs: PedidoWebHandlerTiempoMinimo), default);

        Assert.True(resultado.EsExitoso);
        Assert.Single(_ordenes.Ordenes);
        Assert.Empty(_bitacora.Descartados);
    }

    private const long PedidoWebHandlerTiempoMinimo = SolicitarReparacionWebHandler.TiempoMinimoMs;

    [Fact]
    public async Task Cliente_nuevo_crea_equipo_orden_y_guarda_lo_que_escribio_la_persona()
    {
        var resultado = await Handler().HandleAsync(Valido(marca: null), default);

        Assert.True(resultado.EsExitoso);
        var cliente = Assert.Single(_clientes.Clientes);
        Assert.Equal("Ana", cliente.Nombre);
        Assert.Equal(Cliente.NormalizarTelefono("3498 111111"), cliente.TelefonoNormalizado);
        var equipo = Assert.Single(_dispositivos.Dispositivos);
        Assert.Equal(SolicitarReparacionWebHandler.MarcaPorDefecto, equipo.Marca);
        Assert.Equal("iPhone 13 Pro", equipo.Modelo);
        Assert.Null(equipo.ImeiSerie);
        var orden = Assert.Single(_ordenes.Ordenes);
        Assert.Equal(EstadosDeReparacion.EsperandoRecepcion, orden.Estado);
        Assert.Equal(cliente.Id, orden.ClienteId);
        Assert.Equal(equipo.Id, orden.DispositivoId);
        Assert.NotNull(orden.SolicitudWeb);
        Assert.Equal("Ana", orden.SolicitudWeb!.Nombre);
        Assert.Equal("Pérez", orden.SolicitudWeb.Apellido);
        Assert.Equal("Apple", orden.SolicitudWeb.Marca);
        Assert.Equal(Ahora, orden.SolicitudWeb.CreadaEn);
        Assert.Equal(orden.Numero, resultado.Valor!.NumeroOrden);
        Assert.Equal(1, _ordenes.EjecucionesEnTransaccion);
        Assert.Equal(2, _ordenes.Guardados);

        var auditoria = Assert.Single(_auditoria.Registros.Where(r => r.Entidad == EntidadesAuditadas.Reparacion));
        Assert.Contains(auditoria.Cambios, c => c.Campo == "canal" && c.Nuevo == "web");
        Assert.Equal(3, _auditoria.Registros.Count);
    }

    [Fact]
    public async Task Cliente_existente_se_reutiliza_sin_modificar_sus_datos()
    {
        var existente = Cliente.Registrar(LocalId, "María", "Gómez", "3498 111111", null, null, null, null, Ahora.AddDays(-1));
        _clientes.Clientes.Add(existente);

        var resultado = await Handler().HandleAsync(Valido(nombre: "Ana", apellido: "Pérez"), default);

        Assert.True(resultado.EsExitoso);
        Assert.Single(_clientes.Clientes);
        Assert.Equal("María", existente.Nombre);
        Assert.Equal("Gómez", existente.Apellido);
        var orden = Assert.Single(_ordenes.Ordenes);
        Assert.Equal(existente.Id, orden.ClienteId);
        Assert.Equal("Ana", orden.SolicitudWeb!.Nombre);
        Assert.DoesNotContain(_auditoria.Registros, r => r.Entidad == EntidadesAuditadas.Cliente);

        var avisos = _notificaciones.Notificaciones;
        Assert.Equal(2, avisos.Count);
        Assert.All(avisos, aviso =>
        {
            Assert.Equal(TiposDeNotificacion.PedidoWeb, aviso.Tipo);
            Assert.Contains("iPhone 13 Pro de Ana Pérez", aviso.Texto);
            Assert.Equal($"/reparaciones/{orden.Id}", aviso.Enlace);
        });
        Assert.Equal([Recepcion, Administrador], _notificaciones.Para(TiposDeNotificacion.PedidoWeb));
    }

    [Fact]
    public async Task Con_dos_pedidos_pendientes_del_mismo_telefono_devuelve_409()
    {
        const string telefono = "3498 111111";
        var cliente = Cliente.Registrar(LocalId, "Ana", "Pérez", telefono, null, null, null, null, Ahora.AddDays(-1));
        _clientes.Clientes.Add(cliente);
        foreach (var _ in Enumerable.Range(0, SolicitarReparacionWebHandler.MaximoPendientesPorTelefono))
        {
            _ordenes.Ordenes.Add(OrdenReparacion.PendienteDeRecepcion(
                LocalId, cliente.Id, Guid.NewGuid(), "No carga", Ahora.AddDays(-1), null));
        }

        var resultado = await Handler().HandleAsync(Valido(telefono: telefono), default);

        Assert.False(resultado.EsExitoso);
        Assert.Equal(TipoError.Conflicto, resultado.Error!.Tipo);
        Assert.Equal("pedido_pendiente", resultado.Error.Codigo);
        Assert.Equal("Ya tenemos pedidos tuyos pendientes. Escribinos por WhatsApp.", resultado.Error.Mensaje);
        Assert.Equal(2, _ordenes.Ordenes.Count);
    }

    [Fact]
    public async Task La_respuesta_publica_solo_expone_el_numero_de_orden()
    {
        var propiedades = typeof(PedidoWebDto).GetProperties().Select(p => p.Name).ToArray();

        Assert.Equal(["NumeroOrden"], propiedades);
    }

    [Fact]
    public async Task El_dto_publico_del_portal_no_expone_el_pedido_web()
    {
        var propiedades = typeof(ReparacionPortalDto).GetProperties().Select(p => p.Name).ToArray();

        Assert.DoesNotContain("SolicitudWeb", propiedades);
        Assert.DoesNotContain("esPedidoWeb", propiedades, StringComparer.OrdinalIgnoreCase);
    }
}
