using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.UnitTests.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>Reglas de un comprobante que nadie revisa: cuándo se recuerda, cuándo se liberan los iPhones y qué queda bloqueado.</summary>
public class ComprobantesSinRevisarTests
{
    private const int Recordar = 24;
    private const int Liberar = 48;
    private static readonly DateTimeOffset Ahora = new(2026, 12, 23, 18, 30, 0, TimeSpan.Zero);

    private static PedidoDeTienda Informado(int iphones = 1)
    {
        var cuenta = CuentaCliente.Crear("uid-ana", "ana@x.com", true, "Ana", Ahora);
        cuenta.ActualizarPerfil("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe", Ahora);
        ItemDePedido[] items = iphones > 0
            ? []
            : [ItemDePedido.Crear(Guid.NewGuid(), Guid.NewGuid(), "Funda", "Negro", 25_000m, 1)];
        var pedido = PedidoDeTienda.Crear(
            Guid.NewGuid(), 12, cuenta, TiposDeEntrega.Retiro, null, null, items, Ahora, 12, FormasDePago.Transferencia,
            [.. Enumerable.Range(0, iphones).Select(_ =>
                new CelularDePedido(Guid.NewGuid(), "Apple", "iPhone 13", "128 GB", "Azul", null, 850_000m))]);
        pedido.InformarPago(ComprobanteDePago.Registrar(pedido.Id, "pdf", "application/pdf", 10, Ahora), Ahora);
        return pedido;
    }

    private static PedidoDeTienda Liberado(int iphones = 1)
    {
        var pedido = Informado(iphones);
        pedido.AnotarRecordatorio(Ahora.AddHours(24));
        pedido.LiberarCelulares(Ahora.AddHours(72), Liberar);
        return pedido;
    }

    [Fact]
    public void Se_recuerda_a_las_24_horas_y_una_sola_vez()
    {
        var pedido = Informado(iphones: 0);

        Assert.False(pedido.TocaRecordar(Ahora.AddHours(24).AddSeconds(-1), Recordar));
        Assert.True(pedido.TocaRecordar(Ahora.AddHours(24), Recordar));
        pedido.AnotarRecordatorio(Ahora.AddHours(24));
        Assert.False(pedido.TocaRecordar(Ahora.AddHours(240), Recordar));
        Assert.Throws<InvalidOperationException>(() => pedido.AnotarRecordatorio(Ahora.AddHours(25)));
    }

    [Fact]
    public void Se_libera_48_horas_despues_del_recordatorio_y_nunca_sin_el()
    {
        var pedido = Informado();
        Assert.False(pedido.TocaLiberarCelulares(Ahora.AddDays(10), Liberar));
        pedido.AnotarRecordatorio(Ahora.AddDays(10));
        Assert.False(pedido.TocaLiberarCelulares(Ahora.AddDays(12).AddSeconds(-1), Liberar));
        Assert.Throws<InvalidOperationException>(() => pedido.LiberarCelulares(Ahora.AddDays(11), Liberar));

        pedido.LiberarCelulares(Ahora.AddDays(12), Liberar);

        Assert.Equal((EstadosDePedido.Pendiente, EstadosDePago.Informado), (pedido.Estado, pedido.EstadoDePago));
        Assert.Equal(pedido.Celulares.Select(c => c.CelularId), pedido.CelularesSinApartar);
        Assert.False(pedido.TocaLiberarCelulares(Ahora.AddDays(20), Liberar));
        Assert.False(pedido.Vencido(Ahora.AddDays(20)));
    }

    [Fact]
    public void Un_preparado_o_uno_solo_de_accesorios_no_libera_nada()
    {
        var preparado = Informado();
        preparado.Preparar(null, Ahora);
        var deAccesorios = Informado(iphones: 0);
        foreach (var pedido in new[] { preparado, deAccesorios })
        {
            Assert.True(pedido.TocaRecordar(Ahora.AddHours(24), Recordar));
            pedido.AnotarRecordatorio(Ahora.AddHours(24));
            Assert.False(pedido.TocaLiberarCelulares(Ahora.AddDays(30), Liberar));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Con_un_iphone_que_falta_no_se_prepara_ni_se_entrega_ni_admite_comprobante(bool confirmado)
    {
        var pedido = Liberado(iphones: 2);
        var cuando = Ahora.AddHours(80);
        if (confirmado)
        {
            pedido.ConfirmarPago(null, cuando);
        }
        else
        {
            pedido.RechazarComprobante("No se lee", null, cuando);
        }

        pedido.VolverAApartar([pedido.Celulares[0].CelularId]);

        Assert.Equal([pedido.Celulares[1].CelularId], pedido.CelularesSinApartar);
        Assert.Throws<InvalidOperationException>(() => pedido.Preparar(null, cuando));
        Assert.Throws<InvalidOperationException>(() => pedido.Entregar(null, cuando));
        Assert.False(pedido.AdmiteComprobante(cuando));

        pedido.VolverAApartar([pedido.Celulares[1].CelularId]);
        Assert.Null(pedido.CelularesLiberadosEn);
        Assert.Equal(!confirmado, pedido.AdmiteComprobante(cuando));
        pedido.Preparar(null, cuando);
    }

    [Fact]
    public async Task Si_no_hay_a_quien_avisar_no_lo_anota_y_entonces_nunca_se_libera()
    {
        var pedidos = new PedidoRepoEnMemoria();
        var pedido = Informado();
        pedidos.Pedidos.Add(pedido);
        var reloj = new RelojFijo(Ahora.AddDays(5));
        var destinatarios = new DestinatariosEnMemoria();
        var notificaciones = new NotificacionRepoEnMemoria();
        var notificador = new NotificadorDePedidos(notificaciones, destinatarios);
        var auditoria = new AuditoriaRepoEnMemoria();
        var recordar = new RecordarComprobantesHandler(pedidos, auditoria, notificador, new PedidosOptions(), reloj);
        var liberar = new LiberarCelularesSinRevisarHandler(pedidos, auditoria, notificador, new PedidosOptions(), reloj);

        Assert.Equal(0, await recordar.HandleAsync(default));
        Assert.Null(pedido.RecordatorioDeComprobanteEn);
        reloj.Ahora = Ahora.AddDays(30);
        Assert.Equal(0, await liberar.HandleAsync(default));

        destinatarios.Con(Guid.NewGuid(), true, Permisos.PedidosGestionar);
        Assert.Equal(1, await recordar.HandleAsync(default));
        Assert.EndsWith(
            "subió el comprobante de $ 850.000,00 el 23/12 a las 15:30 y todavía nadie lo revisó. Confirmá o rechazá el pago. "
            + "Si nadie lo revisa, el iPhone vuelve a la venta desde el 24/01 a las 15:30.",
            Assert.Single(notificaciones.Notificaciones).Texto,
            StringComparison.Ordinal);
    }
}
