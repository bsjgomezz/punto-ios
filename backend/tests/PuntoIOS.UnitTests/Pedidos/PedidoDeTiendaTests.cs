using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>
/// S23.10: el pedido de la tienda (copia del perfil y de los ítems, transiciones, cancelación y vencimiento) y su pago
/// (comprobantes de transferencia, pago a mano, devolución).
/// </summary>
public class PedidoDeTiendaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();

    private static CuentaCliente Cuenta(string? telefono = "3498 12-3456")
    {
        var cuenta = CuentaCliente.Crear("uid-ana", "ana@x.com", true, "Ana Firebase", Ahora);
        cuenta.ActualizarPerfil("Ana", "Pérez", telefono, "San Justo", "santa_fe", Ahora);
        return cuenta;
    }

    private static ItemDePedido Item(decimal precio = 25_000m, int cantidad = 2, Guid? varianteId = null) =>
        ItemDePedido.Crear(varianteId ?? Guid.NewGuid(), Guid.NewGuid(), "Funda de silicona MagSafe", "iPhone 15 · Lila", precio, cantidad);

    private static PedidoDeTienda Nuevo(
        string entrega = TiposDeEntrega.Retiro, string? direccion = null, IReadOnlyList<ItemDePedido>? items = null) =>
        PedidoDeTienda.Crear(LocalId, 12, Cuenta(), entrega, direccion, "  Lo paso a buscar el lunes  ", items ?? [Item()], Ahora, 12);

    private static PedidoDeTienda Pedido(int horas = 12, string forma = FormasDePago.Whatsapp) =>
        PedidoDeTienda.Crear(LocalId, 12, Cuenta(), TiposDeEntrega.Retiro, null, null, [Item()], Ahora, horas, forma);

    private static ComprobanteDePago Comprobante(PedidoDeTienda pedido, DateTimeOffset? subidoEn = null) =>
        ComprobanteDePago.Registrar(pedido.Id, "pdf", "application/pdf", 120_000, subidoEn ?? Ahora);

    private static PedidoDeTienda Informado()
    {
        var pedido = Pedido(forma: FormasDePago.Transferencia);
        pedido.InformarPago(Comprobante(pedido), Ahora.AddHours(1));
        return pedido;
    }

    private static PedidoDeTienda Pagado()
    {
        var pedido = Informado();
        pedido.ConfirmarPago(Gestor, Ahora.AddHours(2));
        return pedido;
    }

    [Fact]
    public void Nace_pendiente_con_la_copia_del_perfil_el_total_y_el_vencimiento()
    {
        var pedido = Nuevo(items: [Item(25_000m, 2), Item(1_500.50m, 1)]);

        Assert.Equal("PED-000012", pedido.Numero);
        Assert.Equal(EstadosDePedido.Pendiente, pedido.Estado);
        Assert.Equal(("Ana Pérez", "3498 12-3456", "San Justo", "santa_fe"),
            (pedido.NombreCliente, pedido.TelefonoCliente, pedido.LocalidadCliente, pedido.ProvinciaCliente));
        Assert.Equal(51_500.50m, pedido.Total);
        Assert.Equal(3, pedido.CantidadDeUnidades);
        Assert.Equal(Ahora.AddHours(12), pedido.VenceEn);
        Assert.Equal("Lo paso a buscar el lunes", pedido.Nota);
        Assert.Null(pedido.Direccion);
        Assert.True(pedido.EstaActivo);
        Assert.Contains("ped-000012", pedido.TextoBusqueda);
        Assert.Contains("ana perez", pedido.TextoBusqueda);
        Assert.Contains("3498123456", pedido.TextoBusqueda);
        Assert.Equal("PED-1234567", PedidoDeTienda.NumeroGenerado(1_234_567));
    }

    [Fact]
    public void Con_envio_exige_direccion_y_con_retiro_la_descarta()
    {
        Assert.Throws<ArgumentException>(() => Nuevo(TiposDeEntrega.Envio));
        Assert.Throws<ArgumentException>(() => Nuevo(TiposDeEntrega.Envio, "Av 1"));
        Assert.Equal("San Martín 1234", Nuevo(TiposDeEntrega.Envio, "  San  Martín 1234 ").Direccion);
        Assert.Null(Nuevo(TiposDeEntrega.Retiro, "San Martín 1234").Direccion);
        Assert.Throws<ArgumentException>(() => Nuevo("moto"));
    }

    [Fact]
    public void Los_items_van_de_1_a_20_sin_repetir_variante_y_con_cantidades_de_1_a_10()
    {
        var repetida = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => Nuevo(items: []));
        Assert.Throws<ArgumentException>(() => Nuevo(items: Enumerable.Range(0, 21).Select(_ => Item()).ToList()));
        Assert.Throws<ArgumentException>(() => Nuevo(items: [Item(varianteId: repetida), Item(varianteId: repetida)]));
        Assert.Throws<ArgumentException>(() => Nuevo(items: [Item(cantidad: 11)]));
        Assert.Throws<ArgumentException>(() => Nuevo(items: [Item(cantidad: 0)]));
        Assert.Throws<ArgumentException>(() => Nuevo(items: [Item(precio: 0m)]));
        Assert.Throws<ArgumentException>(() =>
            Nuevo(items: [new ItemDePedido(Guid.NewGuid(), Guid.NewGuid(), "Funda", "Negro", 100m, 2, 150m)]));
        Assert.Equal(20, Nuevo(items: Enumerable.Range(0, 20).Select(_ => Item()).ToList()).Items.Count);
    }

    [Fact]
    public void Sin_nombre_o_telefono_en_el_perfil_no_se_puede_pedir()
    {
        var sinTelefono = Cuenta(telefono: null);

        Assert.Equal([CamposDelPerfil.Telefono], PedidoDeTienda.CamposFaltantesDelPerfil(sinTelefono));
        Assert.Empty(PedidoDeTienda.CamposFaltantesDelPerfil(Cuenta()));
        Assert.Throws<ArgumentException>(() =>
            PedidoDeTienda.Crear(LocalId, 1, sinTelefono, TiposDeEntrega.Retiro, null, null, [Item()], Ahora, 12));
    }

    [Fact]
    public void Transiciones_pendiente_preparado_entregado_y_entregado_es_final()
    {
        var pedido = Nuevo();
        pedido.Preparar(UsuarioId, Ahora.AddHours(1));
        Assert.Equal((EstadosDePedido.Preparado, (Guid?)UsuarioId), (pedido.Estado, pedido.PreparadoPorUsuarioId));
        Assert.Throws<InvalidOperationException>(() => pedido.Preparar(UsuarioId, Ahora));

        pedido.Entregar(UsuarioId, Ahora.AddHours(2));
        Assert.Equal(EstadosDePedido.Entregado, pedido.Estado);
        Assert.Equal(Ahora.AddHours(2), pedido.EntregadoEn);
        Assert.False(pedido.EstaActivo);
        Assert.Throws<InvalidOperationException>(() => pedido.Cancelar(OrigenesDeCancelacion.Local, "Se arrepintió", UsuarioId, Ahora));
        Assert.Throws<InvalidOperationException>(() => pedido.Entregar(UsuarioId, Ahora));

        var directo = Nuevo();
        directo.Entregar(UsuarioId, Ahora);
        Assert.Equal(EstadosDePedido.Entregado, directo.Estado);
        Assert.Null(directo.PreparadoEn);
    }

    [Fact]
    public void Entregar_copia_el_costo_de_cada_variante_en_su_item_y_null_si_no_tiene()
    {
        var conCosto = Guid.NewGuid();
        var sinCosto = Guid.NewGuid();
        var pedido = Nuevo(items: [Item(25_000m, 2, conCosto), Item(1_500m, 1, sinCosto)]);
        Assert.All(pedido.Items, i => Assert.Null(i.CostoUnitario));

        pedido.Entregar(UsuarioId, Ahora, new Dictionary<Guid, decimal?> { [conCosto] = 9_000.25m, [sinCosto] = null });

        Assert.Equal([(decimal?)9_000.25m, null], pedido.Items.Select(i => i.CostoUnitario).ToList());
        Assert.Equal((50_000m, 2), (pedido.Items[0].Subtotal, pedido.Items[0].Cantidad));
    }

    [Fact]
    public void Entregar_con_un_costo_invalido_no_cambia_nada_y_una_transicion_invalida_no_copia_costos()
    {
        var varianteId = Guid.NewGuid();
        var pedido = Nuevo(items: [Item(varianteId: varianteId)]);
        Assert.Throws<ArgumentException>(() =>
            pedido.Entregar(UsuarioId, Ahora, new Dictionary<Guid, decimal?> { [varianteId] = -1m }));
        Assert.Equal((EstadosDePedido.Pendiente, (decimal?)null), (pedido.Estado, pedido.Items[0].CostoUnitario));

        pedido.Cancelar(OrigenesDeCancelacion.Local, "Sin stock", UsuarioId, Ahora);
        Assert.Throws<InvalidOperationException>(() =>
            pedido.Entregar(UsuarioId, Ahora, new Dictionary<Guid, decimal?> { [varianteId] = 10m }));
        Assert.Null(pedido.Items[0].CostoUnitario);
    }

    [Fact]
    public void El_local_cancela_con_motivo_y_el_cliente_solo_un_pendiente()
    {
        var pedido = Nuevo();
        pedido.Preparar(UsuarioId, Ahora);

        Assert.Throws<InvalidOperationException>(() => pedido.Cancelar(OrigenesDeCancelacion.Cliente, null, null, Ahora));
        Assert.Throws<ArgumentException>(() => pedido.Cancelar(OrigenesDeCancelacion.Local, "no", UsuarioId, Ahora));
        Assert.Throws<ArgumentException>(() => pedido.Cancelar(OrigenesDeCancelacion.Local, null, UsuarioId, Ahora));
        Assert.Throws<ArgumentException>(() => pedido.Cancelar("otro", "Motivo válido", UsuarioId, Ahora));

        pedido.Cancelar(OrigenesDeCancelacion.Local, " No retiró ", UsuarioId, Ahora);
        Assert.Equal(
            (EstadosDePedido.Cancelado, OrigenesDeCancelacion.Local, "No retiró", (Guid?)UsuarioId),
            (pedido.Estado, pedido.CanceladoPor, pedido.MotivoCancelacion, pedido.CanceladoPorUsuarioId));

        var delCliente = Nuevo();
        delCliente.Cancelar(OrigenesDeCancelacion.Cliente, null, null, Ahora);
        Assert.Equal((OrigenesDeCancelacion.Cliente, (string?)null), (delCliente.CanceladoPor, delCliente.MotivoCancelacion));
        Assert.False(PedidoDeTienda.MotivoEsValido(OrigenesDeCancelacion.Cliente, new string('m', 201)));
    }

    [Fact]
    public void Vence_solo_un_pendiente_y_despues_de_su_hora()
    {
        var pedido = Nuevo();

        Assert.False(pedido.Vencido(Ahora.AddHours(11)));
        Assert.Throws<InvalidOperationException>(() => pedido.Vencer(Ahora.AddHours(11)));
        Assert.True(pedido.Vencido(Ahora.AddHours(12)));

        pedido.Vencer(Ahora.AddHours(13));
        Assert.Equal(
            (EstadosDePedido.Cancelado, OrigenesDeCancelacion.Vencimiento, PedidoDeTienda.MotivoVencimiento),
            (pedido.Estado, pedido.CanceladoPor, pedido.MotivoCancelacion));

        var preparado = Nuevo();
        preparado.Preparar(UsuarioId, Ahora);
        Assert.False(preparado.Vencido(Ahora.AddDays(10)));
    }

    [Fact]
    public void Por_defecto_la_reserva_dura_12_horas()
    {
        Assert.Equal(12, PedidoDeTienda.HorasDeReservaPorDefecto);
        Assert.Equal(12, new PedidosOptions().HorasDeReserva);
        Assert.Equal(Ahora.AddHours(12), Pedido(horas: new PedidosOptions().HorasDeReserva).VenceEn);
    }

    [Fact]
    public void Nace_sin_pagar_por_whatsapp_salvo_que_elija_transferencia()
    {
        var pedido = Pedido();
        Assert.Equal((FormasDePago.Whatsapp, EstadosDePago.SinPagar), (pedido.FormaDePago, pedido.EstadoDePago));
        Assert.Null(pedido.MedioDePago);
        Assert.Empty(pedido.Comprobantes);
        Assert.False(pedido.PagoEnCurso);

        Assert.Equal(FormasDePago.Transferencia, Pedido(forma: FormasDePago.Transferencia).FormaDePago);
        Assert.Throws<ArgumentException>(() => Pedido(forma: "mercado_pago"));
    }

    [Fact]
    public void Con_pago_informado_o_pagado_no_vence_y_rechazado_a_tiempo_vence_con_el_plazo_original()
    {
        var p = Pedido(forma: FormasDePago.Transferencia);
        p.InformarPago(Comprobante(p), Ahora.AddHours(1));
        Assert.True(p.PagoEnCurso);
        Assert.True(p.ReservaVencida(p.VenceEn.AddHours(5)));
        Assert.False(p.Vencido(p.VenceEn.AddHours(5)));
        Assert.Throws<InvalidOperationException>(() => p.Vencer(p.VenceEn.AddHours(5)));

        p.RechazarComprobante("No se ve el monto", Gestor, Ahora.AddHours(2));
        Assert.Equal(Ahora.AddHours(12), p.VenceEn);
        Assert.False(p.Vencido(p.VenceEn.AddTicks(-1)));
        Assert.True(p.Vencido(p.VenceEn));
        p.Vencer(p.VenceEn);
        Assert.Equal((EstadosDePedido.Cancelado, EstadosDePago.Rechazado), (p.Estado, p.EstadoDePago));

        var pagado = Pagado();
        Assert.False(pagado.Vencido(pagado.VenceEn.AddHours(5)));
        Assert.Throws<InvalidOperationException>(() =>
            pagado.Cancelar(OrigenesDeCancelacion.Vencimiento, PedidoDeTienda.MotivoVencimiento, null, pagado.VenceEn));
    }

    [Fact]
    public void Informar_el_pago_con_la_reserva_vencida_falla()
    {
        var p = Pedido(forma: FormasDePago.Transferencia);
        Assert.True(p.AdmiteComprobante(p.VenceEn.AddTicks(-1)));
        Assert.False(p.AdmiteComprobante(p.VenceEn));
        Assert.Throws<InvalidOperationException>(() => p.InformarPago(Comprobante(p), p.VenceEn));
        Assert.Equal(EstadosDePago.SinPagar, p.EstadoDePago);
        Assert.Empty(p.Comprobantes);
    }

    [Fact]
    public void Informar_desde_whatsapp_pasa_a_transferencia_solo_si_esta_pendiente()
    {
        var pendiente = Pedido();
        pendiente.InformarPago(Comprobante(pendiente), Ahora);
        Assert.Equal((FormasDePago.Transferencia, EstadosDePago.Informado), (pendiente.FormaDePago, pendiente.EstadoDePago));

        var preparado = Pedido();
        preparado.Preparar(Gestor, Ahora);
        Assert.False(preparado.AdmiteComprobante(Ahora));
        Assert.Throws<InvalidOperationException>(() => preparado.InformarPago(Comprobante(preparado), Ahora));
        Assert.Equal(FormasDePago.Whatsapp, preparado.FormaDePago);

        // Un preparado no vence: por transferencia puede informar aunque haya pasado el plazo.
        var porTransferencia = Pedido(forma: FormasDePago.Transferencia);
        porTransferencia.Preparar(Gestor, Ahora);
        porTransferencia.InformarPago(Comprobante(porTransferencia), porTransferencia.VenceEn.AddHours(1));
        Assert.Equal(EstadosDePago.Informado, porTransferencia.EstadoDePago);
    }

    [Fact]
    public void Un_pedido_entregado_o_cancelado_o_con_el_pago_en_curso_no_admite_comprobantes()
    {
        var informado = Informado();
        Assert.Throws<InvalidOperationException>(() => informado.InformarPago(Comprobante(informado), Ahora));
        Assert.Single(informado.Comprobantes);
        Assert.False(Pagado().AdmiteComprobante(Ahora));

        var entregado = Pedido(forma: FormasDePago.Transferencia);
        entregado.Entregar(Gestor, Ahora);
        Assert.False(entregado.AdmiteComprobante(Ahora));

        var cancelado = Pedido(forma: FormasDePago.Transferencia);
        cancelado.Cancelar(OrigenesDeCancelacion.Cliente, null, null, Ahora);
        Assert.False(cancelado.AdmiteComprobante(Ahora));
    }

    [Fact]
    public void El_comprobante_nace_pendiente_con_su_ruta_y_rechaza_formatos_y_tamanos_invalidos()
    {
        var pedidoId = Guid.NewGuid();
        var comprobante = ComprobanteDePago.Registrar(
            pedidoId, "png", "image/png", PedidoDeTienda.TamanoMaximoComprobanteBytes, Ahora);

        Assert.Equal($"pedidos/{pedidoId}/comprobantes/{comprobante.Id}.png", comprobante.Ruta);
        Assert.Equal(
            (EstadosDeComprobante.Pendiente, Ahora, "image/png"),
            (comprobante.Estado, comprobante.SubidoEn, comprobante.TipoContenido));
        Assert.Equal(10 * 1024 * 1024, comprobante.Tamano);
        Assert.Throws<ArgumentException>(() =>
            ComprobanteDePago.Registrar(pedidoId, "png", "image/png", PedidoDeTienda.TamanoMaximoComprobanteBytes + 1, Ahora));
        Assert.Throws<ArgumentException>(() => ComprobanteDePago.Registrar(pedidoId, "png", "image/png", 0, Ahora));
        Assert.Throws<ArgumentException>(() => ComprobanteDePago.Registrar(pedidoId, "heic", "image/heic", 100, Ahora));
        Assert.Throws<ArgumentException>(() => ComprobanteDePago.Registrar(pedidoId, "pdf", "image/png", 100, Ahora));
    }

    [Fact]
    public void Rechazar_conserva_el_comprobante_y_otro_vuelve_a_informado()
    {
        var p = Informado();
        var primero = p.Comprobantes[0];
        Assert.Throws<ArgumentException>(() => p.RechazarComprobante("no", Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => p.RechazarComprobante(null, Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => p.RechazarComprobante(new string('m', 201), Gestor, Ahora));
        Assert.Equal((EstadosDePago.Informado, primero), (p.EstadoDePago, p.Comprobantes[0]));

        p.RechazarComprobante("  No se ve el monto ", Gestor, Ahora.AddHours(2));
        Assert.Equal(EstadosDePago.Rechazado, p.EstadoDePago);
        Assert.Throws<InvalidOperationException>(() => p.RechazarComprobante("Otra vez", Gestor, Ahora));

        p.InformarPago(Comprobante(p), Ahora.AddHours(3));
        Assert.Equal(EstadosDePago.Informado, p.EstadoDePago);
        Assert.Equal(2, p.Comprobantes.Count);
        Assert.Equal(
            primero with
            {
                Estado = EstadosDeComprobante.Rechazado,
                MotivoRechazo = "No se ve el monto",
                RevisadoEn = Ahora.AddHours(2),
                RevisadoPorUsuarioId = Gestor,
            },
            p.Comprobantes[0]);
        Assert.Equal("rechazado", p.Comprobantes[0].Estado);
        Assert.Equal(EstadosDeComprobante.Pendiente, p.Comprobantes[1].Estado);
    }

    [Theory]
    [InlineData(2, 12)] // sobra plazo: queda el original
    [InlineData(10, 12)] // justo 2 horas
    [InlineData(11, 13)] // quedaba 1 hora
    [InlineData(20, 22)] // el plazo ya había pasado
    public void Rechazar_deja_al_menos_2_horas_para_subir_otro(int rechazado, int vence)
    {
        var p = Informado();

        p.RechazarComprobante("No se ve el monto", Gestor, Ahora.AddHours(rechazado));

        Assert.Equal(Ahora.AddHours(vence), p.VenceEn);
        Assert.False(p.Vencido(p.VenceEn.AddTicks(-1)));
        Assert.True(p.Vencido(p.VenceEn));
    }

    [Fact]
    public void Rechazar_un_preparado_no_cambia_el_plazo()
    {
        var p = Informado();
        p.Preparar(Gestor, Ahora.AddHours(1));

        p.RechazarComprobante("No se ve el monto", Gestor, Ahora.AddHours(20));

        Assert.Equal(Ahora.AddHours(12), p.VenceEn);
        Assert.False(p.Vencido(Ahora.AddHours(50)));
    }

    [Fact]
    public void Confirmar_solo_con_pago_informado()
    {
        Assert.Throws<InvalidOperationException>(() => Pedido().ConfirmarPago(Gestor, Ahora));

        var p = Informado();
        p.RechazarComprobante("No se ve el monto", Gestor, Ahora);
        Assert.Throws<InvalidOperationException>(() => p.ConfirmarPago(Gestor, Ahora));
        p.InformarPago(Comprobante(p), Ahora.AddHours(1));

        p.ConfirmarPago(Gestor, Ahora.AddHours(2));
        Assert.Equal(("pagado", "transferencia"), (p.EstadoDePago, p.MedioDePago));
        Assert.Equal(((DateTimeOffset?)Ahora.AddHours(2), (Guid?)Gestor), (p.PagadoEn, p.PagoRegistradoPorUsuarioId));
        Assert.Equal(["rechazado", "aceptado"], p.Comprobantes.Select(c => c.Estado).ToList());
        Assert.Equal(
            ((Guid?)Gestor, (DateTimeOffset?)Ahora.AddHours(2)),
            (p.Comprobantes[1].RevisadoPorUsuarioId, p.Comprobantes[1].RevisadoEn));
        Assert.Equal(EstadosDePedido.Pendiente, p.Estado);
        Assert.Throws<InvalidOperationException>(() => p.ConfirmarPago(Gestor, Ahora));
    }

    [Fact]
    public void Registrar_pago_a_mano_con_transferencia_efectivo_u_otro()
    {
        foreach (var medio in new[] { MediosDePago.Transferencia, MediosDePago.Efectivo, MediosDePago.Otro })
        {
            var p = Pedido();
            p.RegistrarPago(medio, Gestor, Ahora.AddHours(1));
            Assert.Equal((EstadosDePago.Pagado, medio), (p.EstadoDePago, p.MedioDePago));
            Assert.Equal(((DateTimeOffset?)Ahora.AddHours(1), (Guid?)Gestor), (p.PagadoEn, p.PagoRegistradoPorUsuarioId));
            Assert.Throws<InvalidOperationException>(() => p.RegistrarPago(medio, Gestor, Ahora));
        }

        var sinPagar = Pedido();
        Assert.Throws<ArgumentException>(() => sinPagar.RegistrarPago("cheque", Gestor, Ahora));
        Assert.Equal(EstadosDePago.SinPagar, sinPagar.EstadoDePago);

        Assert.Throws<InvalidOperationException>(() => Informado().RegistrarPago(MediosDePago.Efectivo, Gestor, Ahora));

        var rechazado = Informado();
        rechazado.RechazarComprobante("No se ve el monto", Gestor, Ahora);
        rechazado.RegistrarPago(MediosDePago.Efectivo, Gestor, Ahora);
        Assert.Equal(EstadosDePago.Pagado, rechazado.EstadoDePago);

        var cancelado = Pedido();
        cancelado.Cancelar(OrigenesDeCancelacion.Local, "Sin stock", Gestor, Ahora);
        Assert.Throws<InvalidOperationException>(() => cancelado.RegistrarPago(MediosDePago.Efectivo, Gestor, Ahora));
    }

    [Fact]
    public void El_cliente_no_cancela_con_pago_informado_o_pagado()
    {
        foreach (var p in new[] { Informado(), Pagado() })
        {
            var pago = p.EstadoDePago;
            Assert.Throws<InvalidOperationException>(() => p.Cancelar("cliente", null, null, Ahora));
            Assert.Equal((EstadosDePedido.Pendiente, pago), (p.Estado, p.EstadoDePago));
        }

        var rechazado = Informado();
        rechazado.RechazarComprobante("No se ve el monto", Gestor, Ahora);
        rechazado.Cancelar("cliente", null, null, Ahora);
        Assert.Equal((EstadosDePedido.Cancelado, EstadosDePago.Rechazado), (rechazado.Estado, rechazado.EstadoDePago));
    }

    [Fact]
    public void El_local_no_cancela_con_pago_informado_y_cancelar_un_pagado_lo_deja_a_devolver()
    {
        var informado = Informado();
        Assert.Throws<InvalidOperationException>(() => informado.Cancelar("local", "Sin stock", Gestor, Ahora));
        Assert.Equal((EstadosDePedido.Pendiente, EstadosDePago.Informado), (informado.Estado, informado.EstadoDePago));

        var p = Pagado();
        Assert.Throws<InvalidOperationException>(() => p.RegistrarDevolucion(Gestor, Ahora));
        Assert.Throws<ArgumentException>(() => p.Cancelar("local", "no", Gestor, Ahora));
        Assert.Equal(EstadosDePago.Pagado, p.EstadoDePago);

        p.Cancelar("local", "Sin stock", Gestor, Ahora.AddHours(3));
        Assert.Equal((EstadosDePedido.Cancelado, "a_devolver"), (p.Estado, p.EstadoDePago));
        Assert.Null(p.DevueltoEn);

        p.RegistrarDevolucion(Gestor, Ahora.AddHours(4));
        Assert.Equal("devuelto", p.EstadoDePago);
        Assert.Equal(((DateTimeOffset?)Ahora.AddHours(4), (Guid?)Gestor), (p.DevueltoEn, p.DevueltoPorUsuarioId));
        Assert.Throws<InvalidOperationException>(() => p.RegistrarDevolucion(Gestor, Ahora));

        var sinPagar = Pedido();
        sinPagar.Cancelar("local", "Sin stock", Gestor, Ahora);
        Assert.Equal(EstadosDePago.SinPagar, sinPagar.EstadoDePago);
        Assert.Throws<InvalidOperationException>(() => sinPagar.RegistrarDevolucion(Gestor, Ahora));
    }

    [Theory]
    [InlineData(MetodosDePago.Efectivo, "efectivo")]
    [InlineData(MetodosDePago.TransferenciaBancaria, "transferencia")]
    [InlineData(MetodosDePago.TarjetaDebito, "otro")]
    public void Entregar_sin_pagar_queda_pagado_con_el_medio_del_cobro(string metodoDeCobro, string medio)
    {
        var p = Pedido();

        p.Entregar(Gestor, Ahora.AddHours(1), metodoDeCobro: metodoDeCobro);

        Assert.Equal((EstadosDePedido.Entregado, EstadosDePago.Pagado, medio), (p.Estado, p.EstadoDePago, p.MedioDePago));
        Assert.Equal(((DateTimeOffset?)Ahora.AddHours(1), (Guid?)Gestor), (p.PagadoEn, p.PagoRegistradoPorUsuarioId));
    }

    [Fact]
    public void Entregar_con_pago_informado_falla()
    {
        var p = Informado();

        Assert.Throws<InvalidOperationException>(() => p.Entregar(
            Gestor,
            Ahora,
            new Dictionary<Guid, decimal?> { [p.Items[0].VarianteId] = 10m },
            MetodosDePago.Efectivo));

        Assert.Equal((EstadosDePedido.Pendiente, EstadosDePago.Informado), (p.Estado, p.EstadoDePago));
        Assert.Null(p.Items[0].CostoUnitario);
    }

    [Fact]
    public void Entregar_un_pagado_conserva_su_medio_y_sin_metodo_de_cobro_no_cambia_el_pago()
    {
        var pagado = Pagado();
        pagado.Entregar(UsuarioId, Ahora.AddHours(5), metodoDeCobro: MetodosDePago.Efectivo);
        Assert.Equal((EstadosDePago.Pagado, MediosDePago.Transferencia), (pagado.EstadoDePago, pagado.MedioDePago));
        Assert.Equal(((DateTimeOffset?)Ahora.AddHours(2), (Guid?)Gestor), (pagado.PagadoEn, pagado.PagoRegistradoPorUsuarioId));

        var sinCobro = Pedido();
        sinCobro.Entregar(UsuarioId, Ahora);
        Assert.Equal((EstadosDePago.SinPagar, (string?)null), (sinCobro.EstadoDePago, sinCobro.MedioDePago));
    }

    [Fact]
    public void Ya_no_admite_comprobantes_despues_de_10()
    {
        var p = Pedido(forma: FormasDePago.Transferencia);
        for (var i = 0; i < PedidoDeTienda.MaximoComprobantes; i++)
        {
            Assert.True(p.AdmiteComprobante(Ahora));
            p.InformarPago(Comprobante(p), Ahora);
            p.RechazarComprobante("No se ve el monto", Gestor, Ahora);
        }

        Assert.Equal(10, p.Comprobantes.Count);
        Assert.False(p.AdmiteComprobante(Ahora));
        Assert.Throws<InvalidOperationException>(() => p.InformarPago(Comprobante(p), Ahora));
    }

    [Fact]
    public void Los_catalogos_de_pago_tienen_nombre_y_solo_vence_lo_que_no_esta_en_curso()
    {
        Assert.Equal(["Coordinar por WhatsApp", "Transferencia"], FormasDePago.Catalogo.Values);
        Assert.Equal(["Transferencia", "Efectivo", "Otro"], MediosDePago.Catalogo.Values);
        Assert.Equal(
            ["Sin pagar", "Pago informado", "Pagado", "Comprobante rechazado", "A devolver", "Devuelto"],
            EstadosDePago.Catalogo.Values);
        Assert.Equal("Pago informado", EstadosDePago.Nombre("informado"));
        Assert.Equal(["sin_pagar", "rechazado"], EstadosDePago.Catalogo.Keys.Where(EstadosDePago.PuedeVencer));
    }
}
