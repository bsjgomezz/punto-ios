using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>S23.10: el pedido de la tienda (copia del perfil y de los ítems, transiciones, cancelación y vencimiento).</summary>
public class PedidoDeTiendaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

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
        PedidoDeTienda.Crear(LocalId, 12, Cuenta(), entrega, direccion, "  Lo paso a buscar el lunes  ", items ?? [Item()], Ahora, 48);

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
        Assert.Equal(Ahora.AddHours(48), pedido.VenceEn);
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
            PedidoDeTienda.Crear(LocalId, 1, sinTelefono, TiposDeEntrega.Retiro, null, null, [Item()], Ahora, 48));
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

        Assert.False(pedido.Vencido(Ahora.AddHours(47)));
        Assert.Throws<InvalidOperationException>(() => pedido.Vencer(Ahora.AddHours(47)));
        Assert.True(pedido.Vencido(Ahora.AddHours(48)));

        pedido.Vencer(Ahora.AddHours(49));
        Assert.Equal(
            (EstadosDePedido.Cancelado, OrigenesDeCancelacion.Vencimiento, PedidoDeTienda.MotivoVencimiento),
            (pedido.Estado, pedido.CanceladoPor, pedido.MotivoCancelacion));

        var preparado = Nuevo();
        preparado.Preparar(UsuarioId, Ahora);
        Assert.False(preparado.Vencido(Ahora.AddDays(10)));
    }
}
