using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Entregas;

/// <summary>Las vueltas atrás del dominio: a qué estado, qué se borra y qué no se puede.</summary>
public class DeshacerEntregaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 23, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();

    private static OrdenReparacion Entregada(string desde)
    {
        var orden = OrdenReparacion.Recibir(
            LocalId, Guid.NewGuid(), Guid.NewGuid(), "No carga", [TiposDeReparacion.Diagnostico], null, null, null, null, null, null, Ahora);
        string[] camino = desde == EstadosDeReparacion.ListoParaRetirar
            ? [EstadosDeReparacion.Diagnosticando, EstadosDeReparacion.EsperandoAprobacion, EstadosDeReparacion.Aprobado, desde]
            : [EstadosDeReparacion.Diagnosticando, desde];
        foreach (var estado in camino)
        {
            orden.CambiarEstado(estado, Ahora);
        }

        orden.RegistrarEntrega(desde == EstadosDeReparacion.ListoParaRetirar ? "30_dias" : null, 100m, MetodosDePago.Efectivo, Ahora);
        orden.Ejecutar(AccionDeEstado.Entregar, Ahora);
        return orden;
    }

    [Theory]
    [InlineData(EstadosDeReparacion.ListoParaRetirar, false)]
    [InlineData(EstadosDeReparacion.DevolucionSinReparar, true)]
    public void Una_reparacion_vuelve_a_esperar_el_retiro_con_un_plazo_nuevo(string estado, bool devolucion)
    {
        var orden = Entregada(estado);
        Assert.Equal(orden.Id, orden.OrigenDelCobro);
        var despues = Ahora.AddDays(40);

        orden.DeshacerEntrega(devolucion, despues);

        Assert.Equal((estado, (DateTimeOffset?)despues), (orden.Estado, orden.PlazoRetiroDesde));
        Assert.Equal((null, null, null), (orden.GarantiaCodigo, orden.GarantiaDias, orden.GarantiaVenceEn));
        Assert.Equal((null, null, null), (orden.MontoCobrado, orden.MetodoPago, orden.EntregadoEn));
        Assert.NotEqual(orden.Id, orden.OrigenDelCobro);
        Assert.Throws<InvalidOperationException>(() => orden.DeshacerEntrega(devolucion, despues));
    }

    private static PedidoDeTienda Pedido()
    {
        var cuenta = CuentaCliente.Crear("uid", "a@x.com", true, "Ana", Ahora);
        cuenta.ActualizarPerfil("Ana", "Pérez", "3498 123456", null, null, Ahora);
        return PedidoDeTienda.Crear(
            LocalId, 1, cuenta, TiposDeEntrega.Retiro, null, null,
            [ItemDePedido.Crear(Guid.NewGuid(), Guid.NewGuid(), "Funda", "Negro", 100m, 1)], Ahora, 12, FormasDePago.Transferencia);
    }

    private static ComprobanteDePago Comprobante(PedidoDeTienda pedido) =>
        ComprobanteDePago.Registrar(pedido.Id, "pdf", "application/pdf", 10, Ahora);

    /// <summary>Solo se borra el pago que registró la entrega.</summary>
    [Theory]
    [InlineData("sin_pagar", "sin_pagar", null)]
    [InlineData("rechazado", "rechazado", null)]
    [InlineData("confirmado", "pagado", "transferencia")]
    [InlineData("registrado", "pagado", "efectivo")]
    public void Un_pedido_vuelve_a_preparado_con_el_pago_como_estaba(string caso, string estadoDePago, string? medio)
    {
        var pedido = Pedido();
        switch (caso)
        {
            case "rechazado":
                pedido.InformarPago(Comprobante(pedido), Ahora);
                pedido.RechazarComprobante("No se lee", null, Ahora);
                break;
            case "confirmado":
                pedido.InformarPago(Comprobante(pedido), Ahora);
                pedido.ConfirmarPago(null, Ahora);
                break;
            case "registrado":
                pedido.RegistrarPago(MediosDePago.Efectivo, null, Ahora);
                break;
        }

        var entrega = Ahora.AddHours(1);
        pedido.Entregar(null, entrega, pedido.Items.ToDictionary(i => i.VarianteId, _ => (decimal?)40m), MetodosDePago.Efectivo);
        Assert.Equal(EstadosDePago.Pagado, pedido.EstadoDePago);

        pedido.DeshacerEntrega(entrega.AddDays(3));

        Assert.Equal((EstadosDePedido.Preparado, estadoDePago, medio), (pedido.Estado, pedido.EstadoDePago, pedido.MedioDePago));
        Assert.Equal(medio is null, pedido.PagadoEn is null);
        Assert.Equal((null, entrega.AddDays(3)), (pedido.EntregadoEn, pedido.PreparadoEn!.Value));
        Assert.Null(pedido.Items.Single().CostoUnitario);
        Assert.False(pedido.Vencido(entrega.AddYears(1)));
        Assert.NotEqual(pedido.Id, pedido.OrigenDelCobro);
        Assert.Throws<InvalidOperationException>(() => pedido.DeshacerEntrega(Ahora));
    }

    private static CelularEnVenta Celular()
    {
        var celular = CelularEnVenta.Registrar(
            LocalId, new DatosDeCelular("Apple", "iPhone 13", "128 GB", null, "bueno", 90, null, [], null, 1_000m), "355260181590838", null, Ahora);
        celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        return celular;
    }

    [Theory]
    [InlineData(1, 24)] // le quedaba menos de un día (o ya había vencido): 24 horas para resolverlo
    [InlineData(72, 72)]
    public void Con_reserva_la_sena_queda_como_antes_de_vender(int horasDeReserva, int horasQueQuedan)
    {
        var celular = Celular();
        var reserva = ReservaDeCelular.Crear(
            celular, Guid.NewGuid(), 200m, MetodosDePago.Efectivo, Ahora.AddHours(horasDeReserva), null, null, Ahora);
        var venta = VentaDeCelular.Vender(celular, reserva, null, 1_000m, MetodosDePago.Efectivo, "30_dias", null, null, Ahora);
        Assert.Throws<InvalidOperationException>(() => venta.DeshacerDeLaFicha(celular, null, Ahora));

        venta.DeshacerDeLaFicha(celular, reserva, Ahora);

        Assert.True(venta.EstaAnulada);
        Assert.Equal((EstadosDeReserva.Activa, DestinosDeSena.Pendiente), (reserva.Estado, reserva.DestinoSena));
        Assert.Equal((null, Ahora.AddHours(horasQueQuedan)), (reserva.ConvertidaEn, reserva.VenceEn));
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)null), (celular.Estado, celular.ReservadoPorPedidoId));

        // Y se vuelve a vender con la seña descontada.
        var otra = VentaDeCelular.Vender(celular, reserva, null, 1_000m, MetodosDePago.Efectivo, "30_dias", null, null, Ahora);
        Assert.Equal((200m, 800m), (otra.SenaAplicada, otra.Saldo));
    }

    [Fact]
    public void Una_venta_directa_queda_para_volver_a_publicar_y_cada_una_se_deshace_por_su_lado()
    {
        var celular = Celular();
        var directa = VentaDeCelular.Vender(celular, null, null, 1_000m, MetodosDePago.Efectivo, "30_dias", null, null, Ahora);
        Assert.Throws<InvalidOperationException>(() => directa.DeshacerDelPedido(celular, Ahora));
        directa.DeshacerDeLaFicha(celular, null, Ahora);
        Assert.Equal(EstadosDeCelular.Oculto, celular.Estado);
        Assert.Throws<InvalidOperationException>(() => directa.DeshacerDeLaFicha(celular, null, Ahora));

        var pedidoId = Guid.NewGuid();
        celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        celular.ReservarParaPedido(pedidoId);
        var delPedido = VentaDeCelular.VenderPorPedido(
            celular, pedidoId, null, 1_000m, MetodosDePago.Efectivo, "30_dias", null, null, Ahora);
        Assert.Throws<InvalidOperationException>(() => delPedido.DeshacerDeLaFicha(celular, null, Ahora));
        delPedido.DeshacerDelPedido(celular, Ahora);
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)pedidoId), (celular.Estado, celular.ReservadoPorPedidoId));
    }
}
