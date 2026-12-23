using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Panel;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.UnitTests.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Finanzas;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>
/// Compra de iPhones: al entregar, cada equipo se vende con su garantía, el precio del pedido y el costo copiado, y la plata
/// entra una sola vez, por el pedido. Si algo no se puede, no cambia nada.
/// </summary>
public class EntregarCelularesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly PedidoRepoEnMemoria _pedidos;
    private readonly CuentaClienteRepositorioEnMemoria _cuentas = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly FinanzasRepoEnMemoria _finanzas = new(LocalId);
    private readonly CuentaCliente _cuenta;

    public EntregarCelularesTests()
    {
        _pedidos = new PedidoRepoEnMemoria(_celulares);
        _cuenta = CuentaCliente.Crear("uid-ana", "ana@x.com", true, "Firebase", Ahora.AddDays(-1));
        _cuenta.ActualizarPerfil("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe", Ahora.AddDays(-1));
        _cuentas.Cuentas.Add(_cuenta);
    }

    /// <summary>iPhone a $ 850.000, con el costo de compra y un gasto si se indican.</summary>
    private CelularEnVenta Iphone(decimal? costo = 600_000m, decimal? gasto = 20_000m)
    {
        var celular = CelularEnVenta.Registrar(
            LocalId,
            new DatosDeCelular("Apple", "iPhone 13", "128 GB", "Azul", "muy_bueno", 90, null, [], null, 850_000m),
            "355260181590838",
            null,
            Ahora.AddDays(-2));
        celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        _celulares.Celulares.Add(celular);
        Costear(celular, costo, gasto);
        return celular;
    }

    private void Costear(CelularEnVenta celular, decimal? costo, decimal? gasto)
    {
        celular.CambiarCostoCompra(costo);
        if (gasto is { } monto)
        {
            _celulares.Gastos.Add(celular.RegistrarGasto("Batería", monto, null, Ahora.AddDays(-2)));
        }
    }

    /// <summary>Funda de $ 25.000 con esas unidades en stock.</summary>
    private VarianteDeProducto Funda(int stock = 5)
    {
        var producto = Producto.Registrar(
            LocalId, new DatosDeProducto(TiposDeAccesorio.Funda, "Funda", "Apple", null, []), null, Ahora);
        var variante = VarianteDeProducto.Crear(
            LocalId, producto.Id, "Negro", $"SKU-{Guid.NewGuid():N}"[..20], 25_000m, 9_000m, 0, Ahora);
        variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, stock, null, null, null, Ahora);
        _pedidos.Productos.Add(producto);
        _pedidos.Variantes.Add(variante);
        return variante;
    }

    /// <summary>Pedido con una unidad de la funda (si hay) y los iPhones, todo ya reservado a su nombre.</summary>
    private PedidoDeTienda Pedir(VarianteDeProducto? funda, params CelularEnVenta[] iphones)
    {
        ItemDePedido[] items = funda is null
            ? []
            : [ItemDePedido.Crear(funda.Id, funda.ProductoId, "Funda", "Negro", funda.Precio, 1)];
        var pedido = PedidoDeTienda.Crear(
            LocalId, 12, _cuenta, TiposDeEntrega.Retiro, null, null, items, Ahora.AddHours(-1), 12,
            celulares: iphones.Select(c => CelularDePedido.Desde(c, null)).ToList());
        funda?.Reservar(1);
        foreach (var iphone in iphones)
        {
            iphone.ReservarParaPedido(pedido.Id);
        }

        _pedidos.Pedidos.Add(pedido);
        return pedido;
    }

    private Task<Resultado<PedidoPanelDto>> EntregarAsync(
        PedidoDeTienda pedido, decimal monto, string metodo, IReadOnlyList<GarantiaDeCelular>? garantias) =>
        new CambiarEstadoPedidoHandler(
                _pedidos,
                _cuentas,
                _auditoria,
                new NotificadorDeStockBajo(_notificaciones, new DestinatariosEnMemoria()),
                new UsuarioConPermisos(Gestor, Permisos.PedidosVer, Permisos.PedidosGestionar, Permisos.PreciosDefinir),
                new RelojFijo(Ahora),
                new RegistradorDeMovimientosDeDinero(_finanzas, new LocalFijo(LocalId)),
                _celulares)
            .HandleAsync(
                new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Entregado, null, monto, metodo, garantias), Ct);

    private static Error AssertError<T>(Resultado<T> resultado, TipoError tipo, string codigo)
    {
        Assert.False(resultado.EsExitoso);
        Assert.Equal((tipo, codigo), (resultado.Error!.Tipo, resultado.Error.Codigo));
        return resultado.Error;
    }

    /// <summary>Ni venta, ni stock movido, ni plata, ni auditoría, ni nada guardado: el pedido sigue pendiente.</summary>
    private void AssertNoSeEntregoNada(PedidoDeTienda pedido)
    {
        Assert.Equal((EstadosDePedido.Pendiente, 0), (pedido.Estado, _pedidos.Guardados));
        Assert.Empty(_celulares.Ventas);
        Assert.Empty(_pedidos.Movimientos);
        Assert.Empty(_finanzas.Movimientos);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Entregar_crea_la_venta_con_costo_copiado_y_anota_un_solo_ingreso()
    {
        var iphone = Iphone();
        var funda = Funda();
        var pedido = Pedir(funda, iphone);

        var r = await EntregarAsync(pedido, 875_000m, " transferencia_bancaria ", [new(iphone.Id, "30_dias")]);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        var venta = Assert.Single(_celulares.Ventas);
        Assert.Equal((850_000m, 620_000m, 230_000m), (venta.PrecioFinal, venta.CostoTotalSnapshot, venta.GananciaSnapshot));
        Assert.Equal((0m, 850_000m, "transferencia_bancaria"), (venta.SenaAplicada, venta.Saldo, venta.MetodoPagoSaldo));
        Assert.Equal(("30_dias", new DateOnly(2027, 1, 21)), (venta.Garantia, venta.GarantiaVenceEn));
        Assert.Equal((Ahora, (Guid?)Gestor, (Guid?)null), (venta.VendidaEn, venta.VendidaPorUsuarioId, venta.ClienteId));
        Assert.Equal(
            (EstadosDeCelular.Vendido, (Guid?)null, (Guid?)r.Valor!.Id),
            (iphone.Estado, iphone.ReservadoPorPedidoId, venta.PedidoId));
        Assert.Equal((4, 0), (funda.StockActual, funda.StockReservado));
        var ingreso = Assert.Single(_finanzas.Movimientos);
        Assert.Equal(
            (OrigenesDeMovimientoDeDinero.PedidoWeb, pedido.Id, 875_000m), (ingreso.Origen, ingreso.OrigenId, ingreso.Monto));
        Assert.Equal((EstadosDePedido.Entregado, 1), (pedido.Estado, _pedidos.Guardados));
        Assert.Equal(["pedido", "celulares", "variantes"], _pedidos.Bloqueos);

        var registro = Assert.Single(_auditoria.Registros, x => x.Entidad == EntidadesAuditadas.Celular);
        Assert.Equal((iphone.Id, AccionesAuditadas.Vendido, (Guid?)Gestor), (registro.EntidadId, registro.Accion, registro.UsuarioId));
        Assert.Equal(
            [
                new CambioDeCampo("venta", null, venta.Id.ToString()),
                new CambioDeCampo("pedido", null, "PED-000012"),
                new CambioDeCampo("precio_final", null, "850000.00"),
                new CambioDeCampo("garantia", null, "30_dias"),
                new CambioDeCampo("estado", "reservado", "vendido"),
            ],
            registro.Cambios);
    }

    /// <summary>Lo que se cobró de menos (o de más) queda en el pedido; cada equipo se vende a su precio y con su garantía.</summary>
    [Fact]
    public async Task Cada_iphone_se_vende_a_su_precio_aunque_se_cobre_otro_monto()
    {
        var (uno, otro) = (Iphone(), Iphone(costo: 500_000m, gasto: null));
        var pedido = Pedir(null, uno, otro);

        var r = await EntregarAsync(pedido, 1_650_000m, "efectivo", [new(otro.Id, "sin_garantia"), new(uno.Id, "60_dias")]);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal(
            [(uno.Id, 850_000m, (decimal?)620_000m, "60_dias"), (otro.Id, 850_000m, 500_000m, "sin_garantia")],
            _celulares.Ventas.Select(v => (v.CelularId, v.PrecioFinal, v.CostoTotalSnapshot, v.Garantia)));
        Assert.Equal(1_650_000m, Assert.Single(_finanzas.Movimientos).Monto);
    }

    [Fact]
    public async Task Sin_la_garantia_de_cada_iphone_no_entrega_nada()
    {
        var (uno, otro) = (Iphone(), Iphone());
        var funda = Funda();
        var pedido = Pedir(funda, uno, otro);

        foreach (var (garantias, faltan) in new (GarantiaDeCelular[]?, Guid[])[]
        {
            (null, [uno.Id, otro.Id]),
            ([], [uno.Id, otro.Id]),
            ([new(Guid.NewGuid(), "30_dias")], [uno.Id, otro.Id]),
            ([new(uno.Id, "30_dias"), new(otro.Id, " ")], [otro.Id]),
            ([new(otro.Id, "no_existe")], [uno.Id]),
        })
        {
            var error = AssertError(
                await EntregarAsync(pedido, 1_725_000m, "efectivo", garantias), TipoError.Conflicto, "garantia_requerida");

            Assert.Equal(
                "Elegí la garantía de cada iPhone para entregar el pedido. Si no ves la opción, actualizá la página.", error.Mensaje);
            Assert.Equal(faltan, Assert.IsAssignableFrom<IEnumerable<Guid>>(error.Datos!["celulares"]));
        }

        Assert.All(_celulares.Celulares, c => Assert.Equal((EstadosDeCelular.Reservado, (Guid?)pedido.Id), (c.Estado, c.ReservadoPorPedidoId)));
        Assert.Equal((5, 1), (funda.StockActual, funda.StockReservado));
        AssertNoSeEntregoNada(pedido);
    }

    [Fact]
    public async Task Una_garantia_que_no_existe_responde_garantia_invalida()
    {
        var iphone = Iphone();
        var pedido = Pedir(null, iphone);

        var error = AssertError(
            await EntregarAsync(pedido, 850_000m, "efectivo", [new(iphone.Id, "90_dias")]), TipoError.Validacion, "garantia_invalida");

        Assert.Equal("Elegí la garantía: sin garantía, 15, 30, 45 o 60 días.", error.Mensaje);
        Assert.Equal(EstadosDeCelular.Reservado, iphone.Estado);
        AssertNoSeEntregoNada(pedido);
    }

    [Fact]
    public async Task Las_garantias_de_celulares_que_no_son_del_pedido_se_ignoran()
    {
        var (iphone, ajeno) = (Iphone(), Iphone());
        var pedido = Pedir(null, iphone);

        var r = await EntregarAsync(
            pedido, 850_000m, "efectivo", [new(ajeno.Id, "no_existe"), new(iphone.Id, "15_dias"), new(iphone.Id, "15_dias")]);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal((iphone.Id, "15_dias"), (Assert.Single(_celulares.Ventas).CelularId, _celulares.Ventas[0].Garantia));
        Assert.Equal(EstadosDeCelular.Disponible, ajeno.Estado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Un_iphone_que_ya_no_reserva_este_pedido_responde_celular_no_reservado(bool loTieneOtroPedido)
    {
        var iphone = Iphone();
        var funda = Funda();
        var pedido = Pedir(funda, iphone);
        iphone.LiberarDePedido(pedido.Id, volverALaTienda: true);
        if (loTieneOtroPedido)
        {
            iphone.ReservarParaPedido(Guid.NewGuid());
        }

        var (estado, reservadoPor) = (iphone.Estado, iphone.ReservadoPorPedidoId);
        var error = AssertError(
            await EntregarAsync(pedido, 875_000m, "efectivo", [new(iphone.Id, "30_dias")]), TipoError.Conflicto, "celular_no_reservado");

        Assert.Equal("El iPhone 13 128 GB Azul ya no está reservado para este pedido. Revisá su ficha.", error.Mensaje);
        Assert.Equal((estado, reservadoPor), (iphone.Estado, iphone.ReservadoPorPedidoId));
        Assert.Equal(5, funda.StockActual);
        AssertNoSeEntregoNada(pedido);
    }

    [Fact]
    public async Task Si_falta_stock_de_la_funda_el_iphone_no_se_vende()
    {
        var iphone = Iphone();
        var pedido = Pedir(Funda(), iphone);
        _pedidos.Variantes.Clear();

        AssertError(
            await EntregarAsync(pedido, 875_000m, "efectivo", [new(iphone.Id, "30_dias")]), TipoError.Conflicto, "stock_insuficiente");

        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)pedido.Id), (iphone.Estado, iphone.ReservadoPorPedidoId));
        AssertNoSeEntregoNada(pedido);
    }

    [Fact]
    public async Task Con_un_comprobante_sin_revisar_se_pide_eso_antes_que_la_garantia()
    {
        var pedido = Pedir(null, Iphone());
        pedido.InformarPago(ComprobanteDePago.Registrar(pedido.Id, "pdf", "application/pdf", 10, Ahora), Ahora);

        AssertError(await EntregarAsync(pedido, 850_000m, "efectivo", null), TipoError.Conflicto, "pago_por_revisar");
    }

    [Fact]
    public async Task Sin_costo_de_compra_la_venta_queda_sin_costo_ni_ganancia()
    {
        var iphone = Iphone(costo: null, gasto: 20_000m);

        var r = await EntregarAsync(Pedir(null, iphone), 850_000m, "efectivo", [new(iphone.Id, "sin_garantia")]);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        var venta = Assert.Single(_celulares.Ventas);
        Assert.Equal((850_000m, (decimal?)null, (decimal?)null), (venta.PrecioFinal, venta.CostoTotalSnapshot, venta.GananciaSnapshot));
    }

    [Fact]
    public async Task El_costo_cargado_mientras_estaba_reservado_entra_en_la_copia()
    {
        var iphone = Iphone(costo: null, gasto: null);
        var pedido = Pedir(null, iphone);
        Costear(iphone, 610_000m, 15_000m);

        var r = await EntregarAsync(pedido, 850_000m, "efectivo", [new(iphone.Id, "30_dias")]);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        var venta = Assert.Single(_celulares.Ventas);
        Assert.Equal((625_000m, 225_000m), (venta.CostoTotalSnapshot, venta.GananciaSnapshot));
    }

    /// <summary>Si la cuenta se vinculó después de pedir, vale esa ficha; si se desvinculó, la que tenía al pedir.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task La_venta_va_al_cliente_vinculado_ahora_o_al_del_pedido(bool vinculadaAlPedir, bool vinculadaAlEntregar)
    {
        var (alPedir, alEntregar) = (Guid.NewGuid(), Guid.NewGuid());
        if (vinculadaAlPedir)
        {
            _cuenta.Vincular(alPedir, Ahora);
        }

        var iphone = Iphone();
        var pedido = Pedir(null, iphone);
        _cuenta.Desvincular();
        if (vinculadaAlEntregar)
        {
            _cuenta.Vincular(alEntregar, Ahora);
        }

        var r = await EntregarAsync(pedido, 850_000m, "efectivo", [new(iphone.Id, "30_dias")]);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal(vinculadaAlEntregar ? alEntregar : alPedir, Assert.Single(_celulares.Ventas).ClienteId);
    }

    [Fact]
    public async Task Un_pedido_sin_iphones_se_entrega_sin_garantias()
    {
        var funda = Funda();

        var r = await EntregarAsync(Pedir(funda), 25_000m, "efectivo", garantias: null);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal((4, 25_000m), (funda.StockActual, Assert.Single(_finanzas.Movimientos).Monto));
        Assert.Empty(_celulares.Ventas);
    }
}
