using System.Text;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Celulares.Fotos;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.CrearPedido;
using PuntoIOS.Application.Features.Pedidos.MisPedidos;
using PuntoIOS.Application.Features.Pedidos.Panel;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Infrastructure.Pedidos;
using PuntoIOS.UnitTests.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Finanzas;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>
/// Compra de iPhones: el pedido reserva el equipo con el precio congelado, avisa qué iPhone ya no está sin pedir el resto,
/// respeta el tope de reservados sin pagar y, si se cae, lo libera a donde corresponde.
/// </summary>
public class PedidosConCelularesHandlersTests
{
    private const string Uid = "uid-ana";
    private const string UidAjeno = "uid-beto";

    private static readonly DateTimeOffset Ahora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\ncomprobante");

    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly PedidoRepoEnMemoria _pedidos;
    private readonly CuentaClienteRepositorioEnMemoria _cuentas = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly AlmacenEnMemoria _almacen = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly DestinatariosEnMemoria _destinatarios =
        new DestinatariosEnMemoria().Con(Gestor, true, Permisos.PedidosVer, Permisos.PedidosGestionar);

    private readonly CuentaCliente _cuenta;

    public PedidosConCelularesHandlersTests()
    {
        _pedidos = new PedidoRepoEnMemoria(_celulares) { Local = new Local(LocalId, "Punto iOS") };
        _pedidos.Local!.CambiarDatosParaTransferir(
            DatosParaTransferir.Normalizar("punto.ios", "2850590940090418135201", "Punto iOS SRL", "Macro", null));
        _cuenta = NuevaCuenta(Uid);
        NuevaCuenta(UidAjeno);
    }

    private CuentaCliente NuevaCuenta(string uid)
    {
        var cuenta = CuentaCliente.Crear(uid, $"{uid}@x.com", true, "Firebase", Ahora.AddDays(-1));
        cuenta.ActualizarPerfil("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe", Ahora.AddDays(-1));
        _cuentas.Cuentas.Add(cuenta);
        return cuenta;
    }

    /// <summary>iPhone disponible con una foto, puesto en el carrito de Ana.</summary>
    private CelularEnVenta IphoneEnElCarrito(
        decimal precio = 850_000m, string modelo = "iPhone 13", string almacenamiento = "128 GB", string? color = "Azul")
    {
        var celular = CelularEnVenta.Registrar(
            LocalId,
            new DatosDeCelular("Apple", modelo, almacenamiento, color, "muy_bueno", 90, null, [], null, precio),
            "355260181590838",
            null,
            Ahora);
        celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        _celulares.Celulares.Add(celular);
        var foto = FotoCelular.Registrar(LocalId, celular.Id, "jpg", "image/jpeg", 10, null, Ahora, 0);
        _celulares.Fotos.Add(foto);
        _almacen.Archivos[foto.Ruta] = [1, 2, 3];
        AlCarrito(celular);
        return celular;
    }

    private void AlCarrito(CelularEnVenta celular) => _pedidos.CelularesDelCarrito.Add(
        CelularDeCarrito.Crear(_cuenta.Id, celular.Id, Ahora.AddSeconds(_pedidos.CelularesDelCarrito.Count)));

    /// <summary>Funda de $ 25.000 con 5 en stock, una en el carrito de Ana.</summary>
    private VarianteDeProducto FundaEnElCarrito()
    {
        var producto = Producto.Registrar(
            LocalId, new DatosDeProducto(TiposDeAccesorio.Funda, "Funda", "Apple", null, []), null, Ahora);
        producto.CambiarEstado(EstadosDeProducto.Publicado, 1, 1);
        var variante = VarianteDeProducto.Crear(
            LocalId, producto.Id, "Negro", $"SKU-{Guid.NewGuid():N}"[..20], 25_000m, null, 0, Ahora);
        variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 5, null, null, null, Ahora);
        _pedidos.Productos.Add(producto);
        _pedidos.Variantes.Add(variante);
        _pedidos.Carrito.Add(ItemDeCarrito.Crear(_cuenta.Id, variante.Id, 1, Ahora));
        return variante;
    }

    private NotificadorDePedidos Notificador() => new(_notificaciones, _destinatarios);

    private static UsuarioConPermisos DelLocal() => new(Gestor, Permisos.PedidosVer, Permisos.PedidosGestionar);

    private Task<Resultado<PedidoDto>> CrearAsync(decimal totalVisto, IReadOnlyList<Guid>? vistos) =>
        new CrearPedidoHandler(
                _cuentas, _pedidos, _auditoria, Notificador(), new LocalFijo(LocalId), new TopeDiarioPorConexionEnMemoria(_reloj), new PedidosOptions(), _reloj)
            .HandleAsync(
                new CrearPedidoCommand(
                    Uid, TiposDeEntrega.Retiro, null, null, totalVisto, FormasDePago.Transferencia, vistos,
                    EmailConfirmado: true),
                Ct);

    /// <summary>Pone un iPhone nuevo en el carrito y lo pide solo.</summary>
    private async Task<(CelularEnVenta Iphone, PedidoDeTienda Pedido)> PedirIphoneAsync()
    {
        var iphone = IphoneEnElCarrito();
        var r = await CrearAsync(850_000m, [iphone.Id]);
        Assert.True(r.EsExitoso, r.Error?.Codigo);
        return (iphone, _pedidos.Pedidos.Single(p => p.Id == r.Valor!.Id));
    }

    private Task<Resultado<PedidoDto>> InformarAsync(Guid pedidoId) =>
        new InformarPagoHandler(
                _cuentas, _pedidos, _almacen, _auditoria, Notificador(), new LocalFijo(LocalId), _reloj)
            .HandleAsync(Uid, pedidoId, new MemoryStream(Pdf), Pdf.Length, Ct);

    private Task<int> VencerAsync() => new VencerPedidosHandler(_pedidos, _auditoria, _reloj).HandleAsync(Ct);

    /// <summary>El pedido se cae: lo cancela el cliente, el local o el vigilante (con el plazo ya cumplido).</summary>
    private async Task CancelarAsync(PedidoDeTienda pedido, string origen)
    {
        switch (origen)
        {
            case OrigenesDeCancelacion.Cliente:
                Assert.True((await new CancelarMiPedidoHandler(
                        _cuentas, _pedidos, _auditoria, new LocalFijo(LocalId), _reloj)
                    .HandleAsync(Uid, pedido.Id, null, Ct)).EsExitoso);
                break;
            case OrigenesDeCancelacion.Vencimiento:
                _reloj.Ahora = pedido.VenceEn;
                Assert.Equal(1, await VencerAsync());
                break;
            default:
                Assert.True((await new CambiarEstadoPedidoHandler(
                        _pedidos,
                        _cuentas,
                        _auditoria,
                        new NotificadorDeStockBajo(_notificaciones, _destinatarios),
                        DelLocal(),
                        _reloj,
                        new RegistradorDeMovimientosDeDinero(new FinanzasRepoEnMemoria(LocalId), new LocalFijo(LocalId)),
                        _celulares)
                    .HandleAsync(
                        new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Cancelado, "Tenía una falla"), Ct)).EsExitoso);
                break;
        }

        Assert.Equal((EstadosDePedido.Cancelado, origen), (pedido.Estado, pedido.CanceladoPor));
    }

    private RegistroAuditoria UltimoRegistroDe(CelularEnVenta celular) =>
        _auditoria.Registros.Last(r => r.Entidad == EntidadesAuditadas.Celular && r.EntidadId == celular.Id);

    private static Error AssertError<T>(Resultado<T> resultado, TipoError tipo, string codigo)
    {
        Assert.False(resultado.EsExitoso);
        Assert.Equal((tipo, codigo), (resultado.Error!.Tipo, resultado.Error.Codigo));
        return resultado.Error;
    }

    [Fact]
    public async Task Crear_reserva_el_iphone_por_el_pedido_congela_el_precio_y_bloquea_en_orden()
    {
        var iphone = IphoneEnElCarrito();
        var funda = FundaEnElCarrito();

        var r = await CrearAsync(totalVisto: 875_000m, vistos: [iphone.Id]);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal((875_000m, 2, Ahora.AddHours(12)), (r.Valor!.Total, r.Valor.CantidadDeUnidades, r.Valor.VenceEn));
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)r.Valor.Id), (iphone.Estado, iphone.ReservadoPorPedidoId));
        Assert.Equal(1, funda.StockReservado);
        Assert.Equal(["cuenta", "celulares", "variantes"], _pedidos.Bloqueos);
        Assert.Empty(_pedidos.CelularesDelCarrito);
        Assert.Empty(_pedidos.Carrito);
        Assert.Empty(_celulares.Reservas); // no es una reserva con seña

        Assert.Equal(
            new CelularDePedidoDto(iphone.Id, "Apple", "iPhone 13", "128 GB", "Azul", true, 850_000m),
            Assert.Single(r.Valor.Celulares));
        var guardado = Assert.Single(_pedidos.Pedidos);
        Assert.Equal((850_000m, (Guid?)_celulares.Fotos[0].Id), (guardado.Celulares[0].Precio, guardado.Celulares[0].FotoId));

        var registro = UltimoRegistroDe(iphone);
        Assert.Equal((AccionesAuditadas.Reservado, (Guid?)null, Ahora), (registro.Accion, registro.UsuarioId, registro.Fecha));
        Assert.Equal(
            [
                new CambioDeCampo("pedido", null, "PED-000001"),
                new CambioDeCampo("precio_acordado", null, "850000.00"),
                new CambioDeCampo("estado", "disponible", "reservado"),
            ],
            registro.Cambios);
    }

    [Fact]
    public async Task Un_carrito_solo_con_un_iphone_no_esta_vacio()
    {
        AssertError(await CrearAsync(0m, []), TipoError.Conflicto, "carrito_vacio");

        var (iphone, pedido) = await PedirIphoneAsync();

        Assert.Empty(pedido.Items);
        Assert.Equal((850_000m, iphone.Id), (pedido.Total, Assert.Single(pedido.Celulares).CelularId));
    }

    [Fact]
    public async Task Un_cliente_viejo_con_un_iphone_en_la_cuenta_recibe_carrito_desactualizado()
    {
        var iphone = IphoneEnElCarrito();
        var funda = FundaEnElCarrito();

        // La página de antes no manda los vistos; otra vio un iPhone que ya no está, o no vio este.
        foreach (var vistos in new Guid[]?[] { null, [], [Guid.NewGuid()], [iphone.Id, Guid.NewGuid()] })
        {
            var r = await CrearAsync(totalVisto: 875_000m, vistos);

            var error = AssertError(r, TipoError.Conflicto, "carrito_desactualizado");
            Assert.Equal("Tu carrito cambió. Actualizá la página, revisalo y confirmá de nuevo.", error.Mensaje);
        }

        Assert.Equal((EstadosDeCelular.Disponible, 0, 0), (iphone.Estado, funda.StockReservado, _pedidos.Pedidos.Count));
        Assert.Equal((1, 1), (_pedidos.Carrito.Count, _pedidos.CelularesDelCarrito.Count));
    }

    /// <summary>La pantalla mostraba el iPhone, pero en otro dispositivo lo sacaron: no se piden solo los accesorios.</summary>
    [Fact]
    public async Task Si_el_iphone_que_mostraba_la_pantalla_ya_no_esta_en_el_carrito_no_pide_solo_los_accesorios()
    {
        var funda = FundaEnElCarrito();

        AssertError(await CrearAsync(25_000m, [Guid.NewGuid()]), TipoError.Conflicto, "carrito_desactualizado");

        Assert.Equal((0, 0), (funda.StockReservado, _pedidos.Pedidos.Count));
    }

    [Fact]
    public async Task Un_iphone_reservado_responde_celulares_no_disponibles_con_su_nombre_y_no_reserva_la_funda()
    {
        var iphone = IphoneEnElCarrito();
        var funda = FundaEnElCarrito();
        iphone.ReservarParaPedido(Guid.NewGuid());

        // Ni con el total de los dos ni con el de la funda sola.
        foreach (var total in new[] { 875_000m, 25_000m })
        {
            var error = AssertError(await CrearAsync(total, [iphone.Id]), TipoError.Conflicto, "celulares_no_disponibles");

            Assert.Equal("El iPhone 13 128 GB Azul ya no está disponible. Sacalo del carrito para seguir.", error.Mensaje);
            Assert.Equal(
                [new CelularNoDisponibleDto(iphone.Id, "iPhone 13 128 GB Azul")],
                Assert.IsAssignableFrom<IEnumerable<CelularNoDisponibleDto>>(error.Datos!["celulares"]));
        }

        Assert.Equal((0, 0, 0), (funda.StockReservado, _pedidos.Pedidos.Count, _pedidos.Guardados));
        Assert.Equal((1, 1), (_pedidos.Carrito.Count, _pedidos.CelularesDelCarrito.Count));
        Assert.DoesNotContain("variantes", _pedidos.Bloqueos);
    }

    [Fact]
    public async Task Con_varios_no_disponibles_los_nombra_a_todos_y_uno_que_no_se_puede_nombrar_no_revela_cual_es()
    {
        var azul = IphoneEnElCarrito();
        var catorce = IphoneEnElCarrito(modelo: "iPhone 14", almacenamiento: "256 GB", color: null);
        azul.CambiarEstado(EstadosDeCelular.Oculto, 1);
        catorce.CambiarEstado(EstadosDeCelular.Oculto, 1);

        var dos = AssertError(
            await CrearAsync(1_700_000m, [catorce.Id, azul.Id]), TipoError.Conflicto, "celulares_no_disponibles");
        Assert.Equal(
            "Ya no están disponibles: iPhone 13 128 GB Azul y iPhone 14 256 GB. Sacalos del carrito para seguir.", dos.Mensaje);

        catorce.CambiarEstado(EstadosDeCelular.Archivado, 1);
        var archivado = AssertError(
            await CrearAsync(1_700_000m, [catorce.Id, azul.Id]), TipoError.Conflicto, "celulares_no_disponibles");
        Assert.DoesNotContain("iPhone 14", archivado.Mensaje, StringComparison.Ordinal);
        Assert.Equal(
            [azul.Id, catorce.Id],
            ((IEnumerable<CelularNoDisponibleDto>)archivado.Datos!["celulares"]!).Select(c => c.CelularId));
    }

    [Fact]
    public async Task Un_cambio_de_precio_del_iphone_responde_precios_cambiaron()
    {
        var iphone = IphoneEnElCarrito(precio: 900_000m);
        var funda = FundaEnElCarrito();

        var error = AssertError(await CrearAsync(875_000m, [iphone.Id]), TipoError.Conflicto, "precios_cambiaron");

        Assert.Equal(925_000m, error.Datos!["total"]);
        Assert.Equal((EstadosDeCelular.Disponible, 0, 0), (iphone.Estado, funda.StockReservado, _pedidos.Pedidos.Count));
    }

    [Fact]
    public async Task Con_dos_iphones_sin_pagar_el_tercero_responde_demasiados_celulares()
    {
        await PedirIphoneAsync();
        await PedirIphoneAsync();
        var tercero = IphoneEnElCarrito();

        var error = AssertError(await CrearAsync(850_000m, [tercero.Id]), TipoError.Conflicto, "demasiados_celulares");

        Assert.Equal(2, error.Datos!["maximo"]);
        Assert.Equal(
            "Podés tener hasta 2 iPhones reservados sin pagar. Sacá uno del carrito, o esperá a que confirmemos el pago del que ya pediste.",
            error.Mensaje);
        Assert.Equal((EstadosDeCelular.Disponible, 2), (tercero.Estado, _pedidos.Pedidos.Count));

        // El tope es de iPhones: los accesorios se siguen pidiendo.
        _pedidos.CelularesDelCarrito.Clear();
        FundaEnElCarrito();
        Assert.True((await CrearAsync(25_000m, null)).EsExitoso);
    }

    [Fact]
    public async Task Tres_iphones_en_un_mismo_carrito_superan_el_tope()
    {
        var ids = Enumerable.Range(0, 3).Select(_ => IphoneEnElCarrito().Id).ToList();

        AssertError(await CrearAsync(2_550_000m, ids), TipoError.Conflicto, "demasiados_celulares");

        Assert.All(_celulares.Celulares, c => Assert.Equal(EstadosDeCelular.Disponible, c.Estado));
    }

    [Fact]
    public async Task Un_pago_informado_todavia_cuenta_para_el_tope_y_uno_pagado_no()
    {
        var (_, primero) = await PedirIphoneAsync();
        await PedirIphoneAsync();
        var tercero = IphoneEnElCarrito();
        Assert.True((await InformarAsync(primero.Id)).EsExitoso);

        AssertError(await CrearAsync(850_000m, [tercero.Id]), TipoError.Conflicto, "demasiados_celulares");

        var confirmado = await new ConfirmarPagoHandler(_pedidos, _cuentas, _auditoria, DelLocal(), _reloj)
            .HandleAsync(primero.Id, primero.Comprobantes[^1].Id, Ct);
        Assert.True(confirmado.EsExitoso, confirmado.Error?.Codigo);
        Assert.True((await CrearAsync(850_000m, [tercero.Id])).EsExitoso);
    }

    [Theory]
    [InlineData("cliente", "disponible", "reserva_cancelada")]
    [InlineData("vencimiento", "disponible", "reserva_vencida")]
    [InlineData("local", "oculto", "reserva_cancelada")]
    public async Task Al_caerse_el_pedido_el_iphone_va_a_donde_corresponde(string origen, string estado, string accion)
    {
        var funda = FundaEnElCarrito();
        var iphone = IphoneEnElCarrito();
        Assert.True((await CrearAsync(875_000m, [iphone.Id])).EsExitoso);
        _pedidos.Bloqueos.Clear();

        await CancelarAsync(_pedidos.Pedidos[0], origen);

        Assert.Equal((estado, (Guid?)null), (iphone.Estado, iphone.ReservadoPorPedidoId));
        Assert.Equal(0, funda.StockReservado);
        Assert.Equal(["pedido", "celulares", "variantes"], _pedidos.Bloqueos);
        var registro = UltimoRegistroDe(iphone);
        Assert.Equal((accion, origen == "local" ? Gestor : (Guid?)null), (registro.Accion, registro.UsuarioId));
        Assert.Equal(
            [new CambioDeCampo("pedido", null, "PED-000001"), new CambioDeCampo("estado", "reservado", estado)],
            registro.Cambios);
    }

    [Theory]
    [InlineData("cliente")]
    [InlineData("vencimiento")]
    [InlineData("local")]
    public async Task Cancelar_no_libera_un_iphone_que_ya_es_de_otro_pedido(string origen)
    {
        var (iphone, pedido) = await PedirIphoneAsync();
        var otroPedido = Guid.NewGuid();
        Assert.True(iphone.LiberarDePedido(pedido.Id, volverALaTienda: true));
        iphone.ReservarParaPedido(otroPedido);
        var registros = _auditoria.Registros.Count(r => r.Entidad == EntidadesAuditadas.Celular);

        await CancelarAsync(pedido, origen);

        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)otroPedido), (iphone.Estado, iphone.ReservadoPorPedidoId));
        Assert.Equal(registros, _auditoria.Registros.Count(r => r.Entidad == EntidadesAuditadas.Celular));
    }

    [Fact]
    public async Task Rechazar_un_comprobante_cerca_del_vencimiento_mantiene_el_iphone_reservado_2_horas()
    {
        var (iphone, pedido) = await PedirIphoneAsync();
        Assert.True((await InformarAsync(pedido.Id)).EsExitoso);
        var rechazo = pedido.VenceEn.AddMinutes(-10);
        _reloj.Ahora = rechazo;

        var r = await new RechazarComprobanteHandler(_pedidos, _cuentas, _auditoria, DelLocal(), _reloj)
            .HandleAsync(pedido.Id, pedido.Comprobantes[^1].Id, "No se lee", Ct);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        _reloj.Ahora = rechazo.AddHours(2).AddSeconds(-1);
        Assert.Equal(0, await VencerAsync());
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)pedido.Id), (iphone.Estado, iphone.ReservadoPorPedidoId));
        _reloj.Ahora = rechazo.AddHours(2);
        Assert.Equal(1, await VencerAsync());
        Assert.Equal(EstadosDeCelular.Disponible, iphone.Estado);
    }

    [Fact]
    public async Task Un_pedido_solo_de_accesorios_sin_celulares_vistos_se_crea_como_siempre()
    {
        var funda = FundaEnElCarrito();

        var r = await CrearAsync(25_000m, vistos: null);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal((25_000m, 1, 1), (r.Valor!.Total, r.Valor.CantidadDeUnidades, funda.StockReservado));
        Assert.Empty(r.Valor.Celulares);
        Assert.DoesNotContain(_auditoria.Registros, x => x.Entidad == EntidadesAuditadas.Celular);
    }

    [Fact]
    public async Task Los_listados_y_la_ficha_del_panel_llevan_los_iphones()
    {
        var (iphone, pedido) = await PedirIphoneAsync();
        pedido.Celulares[0] = pedido.Celulares[0] with { FotoId = null };
        var esperado = new CelularDePedidoDto(iphone.Id, "Apple", "iPhone 13", "128 GB", "Azul", false, 850_000m);

        Assert.Equal([esperado], PedidoResumenDto.Desde(pedido).Celulares);
        Assert.Equal([esperado], PedidoPanelResumenDto.Desde(pedido).Celulares);
        Assert.Equal([esperado], PedidoPanelDto.Desde(pedido, _cuenta).Celulares);
    }

    [Fact]
    public async Task La_foto_la_abren_el_dueno_y_el_panel_aunque_la_ficha_cambie_y_nadie_mas()
    {
        var (iphone, pedido) = await PedirIphoneAsync();
        var mia = new ObtenerFotoDeMiCelularHandler(_cuentas, _pedidos, _almacen);
        var panel = new ObtenerFotoDeCelularDePedidoHandler(_pedidos, _almacen);
        await CancelarAsync(pedido, OrigenesDeCancelacion.Local);
        _celulares.Fotos[0].Eliminar(Gestor, Ahora);

        foreach (var r in new[]
        {
            await mia.HandleAsync(Uid, pedido.Id, iphone.Id, Ct), await panel.HandleAsync(pedido.Id, iphone.Id, Ct),
        })
        {
            Assert.True(r.EsExitoso, r.Error?.Codigo);
            Assert.Equal(("image/jpeg", 3L), (r.Valor!.TipoContenido, r.Valor.Contenido.Length));
        }

        async Task SinFotoAsync(Task<Resultado<ArchivoDeFotoCelular>> pedida) =>
            AssertError(await pedida, TipoError.NoEncontrado, "foto_inexistente");

        await SinFotoAsync(mia.HandleAsync(UidAjeno, pedido.Id, iphone.Id, Ct));
        await SinFotoAsync(mia.HandleAsync(Uid, Guid.NewGuid(), iphone.Id, Ct));
        await SinFotoAsync(mia.HandleAsync(Uid, pedido.Id, Guid.NewGuid(), Ct));
        await SinFotoAsync(panel.HandleAsync(Guid.NewGuid(), iphone.Id, Ct));
        await SinFotoAsync(panel.HandleAsync(pedido.Id, Guid.NewGuid(), Ct));
        _almacen.Archivos.Clear();
        await SinFotoAsync(panel.HandleAsync(pedido.Id, iphone.Id, Ct));
        pedido.Celulares[0] = pedido.Celulares[0] with { FotoId = null };
        await SinFotoAsync(mia.HandleAsync(Uid, pedido.Id, iphone.Id, Ct));
    }
}
