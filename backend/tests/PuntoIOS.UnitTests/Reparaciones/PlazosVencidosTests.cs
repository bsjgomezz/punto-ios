using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Reparaciones.NotificarPlazosVencidos;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Reparaciones;

public class PlazosVencidosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset InicioDelPlazo = Ahora.AddDays(-31);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Recepcion = Guid.NewGuid();
    private static readonly Guid Administrador = Guid.NewGuid();

    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly DestinatariosEnMemoria _destinatarios = new DestinatariosEnMemoria()
        .Con(Recepcion, true, Permisos.ReparacionesRecepcion)
        // Un administrador con ambos permisos no debe recibir dos avisos por la misma orden.
        .Con(Administrador, true, Permisos.ReparacionesRecepcion, Permisos.ReparacionesCancelar);

    private NotificarPlazosVencidosHandler Handler(TimeProvider? reloj = null) =>
        new(
            _ordenes,
            _notificaciones,
            new NotificadorDeReparaciones(_notificaciones, _destinatarios, _clientes, _dispositivos),
            reloj ?? new RelojFijo(Ahora));

    private OrdenReparacion Vencida(string estado = EstadosDeReparacion.ListoParaRetirar)
    {
        var cliente = Cliente.Registrar(LocalId, "Ana", "Pérez", "3498 111111", null, null, null, null, Ahora.AddDays(-40));
        _clientes.Clientes.Add(cliente);
        var equipo = Dispositivo.Registrar(LocalId, cliente.Id, "Apple", "iPhone 13", null, null, null, null, null, Ahora.AddDays(-40));
        _dispositivos.Dispositivos.Add(equipo);
        var orden = OrdenReparacion.Recibir(
            LocalId, cliente.Id, equipo.Id, "No carga", [TiposDeReparacion.ConectorDeCarga], null, null, null,
            null, null, null, Ahora.AddDays(-40));
        _ordenes.Ordenes.Add(orden);
        return OrdenesDePrueba.En(orden, estado, InicioDelPlazo);
    }

    [Theory]
    [InlineData(29, 23, 59, false)]
    [InlineData(30, 0, 0, true)]
    public void El_plazo_vence_en_el_limite_exacto(int dias, int horas, int minutos, bool esperado)
    {
        var desde = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        var ahora = desde.AddDays(dias).AddHours(horas).AddMinutes(minutos);

        Assert.Equal(esperado, PlazoDeRetiro.Vencido(desde, ahora));
        Assert.Equal(desde.AddDays(PlazoDeRetiro.Dias), PlazoDeRetiro.Hasta(desde));
    }

    [Fact]
    public async Task Notifica_una_sola_vez_a_recepcion_y_administracion_sin_repetir_destinatarios()
    {
        var orden = Vencida();

        Assert.Equal(1, await Handler().HandleAsync(default));
        Assert.Equal(2, _notificaciones.Notificaciones.Count);
        Assert.All(_notificaciones.Notificaciones, n =>
        {
            Assert.Equal(TiposDeNotificacion.PlazoVencido, n.Tipo);
            Assert.Equal($"/reparaciones/{orden.Id}", n.Enlace);
            Assert.Contains($"N° {orden.Numero}", n.Titulo);
            Assert.Contains("iPhone 13 de Ana Pérez", n.Titulo);
        });
        Assert.Equal([Recepcion, Administrador], _notificaciones.Para(TiposDeNotificacion.PlazoVencido));
        Assert.Equal(1, _ordenes.EjecucionesEnTransaccion);

        Assert.Equal(0, await Handler().HandleAsync(default));
        Assert.Equal(2, _notificaciones.Notificaciones.Count);
    }

    [Fact]
    public async Task Una_segunda_corrida_no_avisa_aunque_ambas_partan_de_la_misma_lista()
    {
        Vencida();

        var primera = Handler();
        var segunda = Handler();
        var resultados = await Task.WhenAll(primera.HandleAsync(default), segunda.HandleAsync(default));

        Assert.Equal(1, resultados.Sum());
        Assert.Equal(2, _notificaciones.Notificaciones.Count);
    }

    [Fact]
    public async Task Ignora_ordenes_que_no_estan_en_estados_con_plazo()
    {
        Vencida(EstadosDeReparacion.Entregado);

        Assert.Equal(0, await Handler().HandleAsync(default));
        Assert.Empty(_notificaciones.Notificaciones);
    }

    [Fact]
    public async Task Solo_cuenta_las_vencidas_a_la_hora_del_reloj()
    {
        var orden = Vencida();

        // Un día antes del vencimiento no hay avisos.
        Assert.Equal(0, await Handler(new RelojFijo(InicioDelPlazo.AddDays(29).AddHours(23))).HandleAsync(default));
        Assert.Null(orden.PlazoVencidoNotificadoEn);
        Assert.Empty(_notificaciones.Notificaciones);

        // Al cumplirse los 30 días, sí.
        Assert.Equal(1, await Handler(new RelojFijo(InicioDelPlazo.AddDays(30))).HandleAsync(default));
        Assert.NotNull(orden.PlazoVencidoNotificadoEn);
    }

    [Fact]
    public async Task Al_entregar_se_borra_la_marca_de_aviso_y_el_plazo()
    {
        var orden = Vencida();
        Assert.Equal(1, await Handler().HandleAsync(default));
        Assert.NotNull(orden.PlazoVencidoNotificadoEn);

        OrdenesDePrueba.En(orden, EstadosDeReparacion.Entregado, Ahora);

        Assert.Null(orden.PlazoVencidoNotificadoEn);
        Assert.Null(orden.PlazoRetiroDesde);
    }
}
