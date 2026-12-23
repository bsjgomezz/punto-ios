using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Carrito;
using PuntoIOS.Application.Features.Pedidos.CrearPedido;
using PuntoIOS.Application.Features.Pedidos.MisPedidos;
using PuntoIOS.Application.Features.Pedidos.Panel;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Infrastructure.Pedidos;
using PuntoIOS.UnitTests.Accesorios;
using PuntoIOS.UnitTests.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Finanzas;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>
/// S23.10: casos de uso del carrito y de los pedidos (crear con cada 409, entregar registra las ventas y libera, cancelar
/// libera, fusionar con topes, el vigilante cancela solo los pendientes vencidos) y la regla <c>stock_reservado</c>.
/// </summary>
public class PedidosHandlersTests
{
    private const string Uid = "uid-ana";

    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();
    private static readonly Guid Tecnico = Guid.NewGuid();

    private readonly PedidoRepoEnMemoria _pedidos = new();
    private readonly CuentaClienteRepositorioEnMemoria _cuentas = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly FinanzasRepoEnMemoria _finanzas = new(LocalId);
    private readonly PedidosOptions _opciones = new();
    private readonly CuentaCliente _cuenta;

    private readonly DestinatariosEnMemoria _destinatarios = new DestinatariosEnMemoria()
        .Con(Gestor, true, Permisos.PedidosVer, Permisos.PedidosGestionar, Permisos.AccesoriosGestionar)
        .Con(Tecnico, true, Permisos.AccesoriosVer)
        .Con(Guid.NewGuid(), false, Permisos.PedidosGestionar);

    public PedidosHandlersTests()
    {
        _cuenta = NuevaCuenta(Uid, "3498 12-3456");
    }

    private CuentaCliente NuevaCuenta(string uid, string? telefono)
    {
        var cuenta = CuentaCliente.Crear(uid, $"{uid}@x.com", true, "Firebase", Ahora.AddDays(-1));
        cuenta.ActualizarPerfil("Ana", "PÃ©rez", telefono, "San Justo", "santa_fe", Ahora.AddDays(-1));
        _cuentas.Cuentas.Add(cuenta);
        return cuenta;
    }

    /// <summary>Variante de un accesorio (publicado salvo que se pida otra cosa) con el stock indicado.</summary>
    private VarianteDeProducto Variante(
        int stock, decimal precio = 25_000m, string nombre = "Negro", bool publicado = true, int stockMinimo = 0)
    {
        var producto = Producto.Registrar(
            LocalId, new DatosDeProducto(TiposDeAccesorio.Funda, $"Funda {nombre}", "Apple", null, []), null, Ahora);
        if (publicado)
        {
            producto.CambiarEstado(EstadosDeProducto.Publicado, 1, 1);
        }

        var variante = VarianteDeProducto.Crear(LocalId, producto.Id, nombre, $"SKU-{Guid.NewGuid():N}"[..20], precio, null, stockMinimo, Ahora);
        if (stock > 0)
        {
            variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, stock, null, null, null, Ahora);
        }

        _pedidos.Productos.Add(producto);
        _pedidos.Variantes.Add(variante);
        _pedidos.Portadas[producto.Id] = Guid.NewGuid();
        return variante;
    }

    // Cada lÃ­nea entra un segundo despuÃ©s de la anterior, como en un carrito real (el orden importa).
    private void AlCarrito(VarianteDeProducto variante, int cantidad, CuentaCliente? cuenta = null) =>
        _pedidos.Carrito.Add(ItemDeCarrito.Crear((cuenta ?? _cuenta).Id, variante.Id, cantidad, Ahora.AddSeconds(_pedidos.Carrito.Count)));

    private CrearPedidoHandler Crear() =>
        new(_cuentas, _pedidos, _auditoria, new NotificadorDePedidos(_notificaciones, _destinatarios), new LocalFijo(LocalId), new TopeDiarioPorConexionEnMemoria(_reloj), _opciones, _reloj);

    private CambiarEstadoPedidoHandler CambiarEstado() =>
        new(
            _pedidos,
            _cuentas,
            _auditoria,
            new NotificadorDeStockBajo(_notificaciones, _destinatarios),
            new UsuarioConPermisos(Gestor, Permisos.PedidosVer, Permisos.PedidosGestionar, Permisos.PreciosDefinir),
            _reloj,
            new RegistradorDeMovimientosDeDinero(_finanzas, new LocalFijo(LocalId)),
            new CelularRepoEnMemoria());

    private Task<Resultado<PedidoDto>> CrearAsync(
        decimal? totalVisto, string? entrega = TiposDeEntrega.Retiro, string? direccion = null, string uid = Uid) =>
        Crear().HandleAsync(new CrearPedidoCommand(uid, entrega, direccion, "Paso el lunes", totalVisto), default);

    private async Task<PedidoDto> PedidoAsync(VarianteDeProducto variante, int cantidad)
    {
        AlCarrito(variante, cantidad);
        var resultado = await CrearAsync(variante.Precio * cantidad);
        Assert.True(resultado.EsExitoso, resultado.Error?.Codigo);
        return resultado.Valor!;
    }

    private static void AssertError<T>(Resultado<T> resultado, TipoError tipo, string codigo)
    {
        Assert.False(resultado.EsExitoso);
        Assert.Equal((tipo, codigo), (resultado.Error!.Tipo, resultado.Error.Codigo));
    }

    [Fact]
    public async Task Crear_reserva_el_stock_vacia_el_carrito_audita_y_avisa_a_quienes_gestionan_pedidos()
    {
        var negra = Variante(5, 25_000m, "Negra");
        var lila = Variante(3, 10_000m, "Lila");
        AlCarrito(negra, 2);
        AlCarrito(lila, 1);

        var resultado = await CrearAsync(60_000m, TiposDeEntrega.Envio, "San MartÃ­n 1234, San Justo");

        Assert.True(resultado.EsExitoso, resultado.Error?.Codigo);
        var pedido = resultado.Valor!;
        Assert.Equal(("PED-000001", EstadosDePedido.Pendiente, 60_000m, 3), (pedido.Numero, pedido.Estado, pedido.Total, pedido.CantidadDeUnidades));
        Assert.Equal(Ahora.AddHours(12), pedido.VenceEn);
        Assert.Equal("San MartÃ­n 1234, San Justo", pedido.Direccion);
        Assert.Equal([("Negra", 2, 50_000m), ("Lila", 1, 10_000m)], pedido.Items.Select(i => (i.VarianteNombre, i.Cantidad, i.Subtotal)));
        Assert.Equal((5, 2, 3), (negra.StockActual, negra.StockReservado, negra.Disponible));
        Assert.Equal((3, 1, 2), (lila.StockActual, lila.StockReservado, lila.Disponible));
        Assert.Empty(_pedidos.Carrito);
        Assert.Equal(1, _pedidos.Guardados);
        Assert.Equal([_cuenta.Id], _pedidos.CuentasBloqueadas);
        Assert.Equal(new[] { negra.Id, lila.Id }.Order(), Assert.Single(_pedidos.BloqueosDeVariantes).Order());

        var guardado = Assert.Single(_pedidos.Pedidos);
        Assert.Equal(("Ana PÃ©rez", "3498 12-3456"), (guardado.NombreCliente, guardado.TelefonoCliente));
        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal((EntidadesAuditadas.Pedido, AccionesAuditadas.Creado, guardado.Id), (registro.Entidad, registro.Accion, registro.EntidadId));
        Assert.Equal([Gestor], _notificaciones.Para(TiposDeNotificacion.PedidoTienda));
        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal($"/pedidos/{guardado.Id}", aviso.Enlace);
        Assert.Contains("PED-000001", aviso.Titulo);
    }

    [Fact]
    public async Task Crear_valida_los_datos_y_la_cuenta()
    {
        var variante = Variante(5);
        AlCarrito(variante, 1);

        AssertError(await CrearAsync(25_000m, uid: "uid-otro"), TipoError.NoEncontrado, "cuenta_inexistente");
        AssertError(await CrearAsync(25_000m, entrega: "moto"), TipoError.Validacion, PedidosErrores.EntregaInvalida);
        AssertError(await CrearAsync(25_000m, entrega: null), TipoError.Validacion, PedidosErrores.EntregaInvalida);
        AssertError(await CrearAsync(25_000m, TiposDeEntrega.Envio, " "), TipoError.Validacion, PedidosErrores.DireccionInvalida);
        AssertError(await CrearAsync(null), TipoError.Validacion, PedidosErrores.TotalInvalido);
        var notaLarga = await Crear().HandleAsync(
            new CrearPedidoCommand(Uid, TiposDeEntrega.Retiro, null, new string('n', 501), 25_000m), default);
        AssertError(notaLarga, TipoError.Validacion, PedidosErrores.NotaInvalida);

        Assert.Empty(_pedidos.Pedidos);
        Assert.Equal(0, variante.StockReservado);
    }

    [Fact]
    public async Task Crear_con_perfil_incompleto_o_carrito_vacio_responde_409()
    {
        var sinTelefono = NuevaCuenta("uid-sin-telefono", null);
        var variante = Variante(5);
        AlCarrito(variante, 1, sinTelefono);

        var perfil = await CrearAsync(25_000m, uid: "uid-sin-telefono");
        AssertError(perfil, TipoError.Conflicto, PedidosErrores.PerfilIncompleto);
        Assert.Equal([CamposDelPerfil.Telefono], Assert.IsAssignableFrom<IReadOnlyList<string>>(perfil.Error!.Datos!["campos"]));

        AssertError(await CrearAsync(0m), TipoError.Conflicto, PedidosErrores.CarritoVacio);
        Assert.Empty(_pedidos.Pedidos);
        Assert.Equal(0, _pedidos.Guardados);
    }

    [Fact]
    public async Task Crear_con_tres_pedidos_activos_responde_demasiados_pedidos()
    {
        var variante = Variante(20);
        await PedidoAsync(variante, 1);
        await PedidoAsync(variante, 1);
        var tercero = await PedidoAsync(variante, 1);
        AlCarrito(variante, 1);

        AssertError(await CrearAsync(25_000m), TipoError.Conflicto, PedidosErrores.DemasiadosPedidos);
        Assert.Equal(3, variante.StockReservado);

        // Al cancelar uno vuelve a haber lugar.
        Assert.True((await new CancelarMiPedidoHandler(_cuentas, _pedidos, _auditoria, new LocalFijo(LocalId), _reloj)
            .HandleAsync(Uid, tercero.Id, null, default)).EsExitoso);
        Assert.True((await CrearAsync(25_000m)).EsExitoso);
    }

    [Fact]
    public async Task Crear_sin_stock_suficiente_informa_lo_disponible_de_cada_variante_y_no_reserva_nada()
    {
        var corta = Variante(3, nombre: "Corta");
        corta.Reservar(1); // otro pedido ya tiene 1
        var inactiva = Variante(5, nombre: "Inactiva");
        inactiva.Actualizar(inactiva.Nombre, inactiva.Sku, inactiva.Precio, false, null, 0, activa: false);
        var oculta = Variante(5, nombre: "Oculta", publicado: false);
        var sobra = Variante(5, nombre: "Sobra");
        AlCarrito(corta, 3);
        AlCarrito(inactiva, 1);
        AlCarrito(oculta, 1);
        AlCarrito(sobra, 1);

        var resultado = await CrearAsync(100_000m);

        AssertError(resultado, TipoError.Conflicto, PedidosErrores.SinStockSuficiente);
        var items = Assert.IsAssignableFrom<IReadOnlyList<ItemSinStockDto>>(resultado.Error!.Datos!["items"]);
        Assert.Equal(
            [new ItemSinStockDto(corta.Id, 2), new ItemSinStockDto(inactiva.Id, 0), new ItemSinStockDto(oculta.Id, 0)],
            items);
        Assert.Equal((1, 0), (corta.StockReservado, sobra.StockReservado));
        Assert.Equal(4, _pedidos.Carrito.Count);
        Assert.Empty(_pedidos.Pedidos);
    }

    [Fact]
    public async Task Crear_con_otro_total_responde_precios_cambiaron_con_el_total_actual()
    {
        var variante = Variante(5, 25_000m);
        AlCarrito(variante, 2);

        var resultado = await CrearAsync(40_000m);

        AssertError(resultado, TipoError.Conflicto, PedidosErrores.PreciosCambiaron);
        Assert.Equal(50_000m, resultado.Error!.Datos!["total"]);
        Assert.Equal(0, variante.StockReservado);
        Assert.Single(_pedidos.Carrito);
    }

    [Fact]
    public async Task Entregar_libera_la_reserva_y_despues_registra_las_ventas_con_el_aviso_de_stock_bajo()
    {
        var variante = Variante(5, stockMinimo: 3);
        var pedido = await PedidoAsync(variante, 2);
        _notificaciones.Notificaciones.Clear();

        var resultado = await CambiarEstado().HandleAsync(
            new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Entregado, null, 100m, "efectivo"), default);

        Assert.True(resultado.EsExitoso, resultado.Error?.Codigo);
        Assert.Equal(EstadosDePedido.Entregado, resultado.Valor!.Estado);
        Assert.Equal(("Ana PÃ©rez", $"{Uid}@x.com"), (resultado.Valor.Cliente.Nombre, resultado.Valor.Cliente.Email));
        Assert.Equal((3, 0, 3), (variante.StockActual, variante.StockReservado, variante.Disponible));
        var venta = Assert.Single(_pedidos.Movimientos);
        Assert.Equal(
            (TiposDeMovimientoDeStock.Venta, 2, 3, "Pedido PED-000001", (Guid?)Gestor),
            (venta.Tipo, venta.Cantidad, venta.StockResultante, venta.Motivo, venta.UsuarioId));
        Assert.Contains(_auditoria.Registros, r => r.Entidad == EntidadesAuditadas.Pedido && r.Accion == AccionesAuditadas.Entregado);
        Assert.Contains(_auditoria.Registros, r => r.Entidad == EntidadesAuditadas.Producto && r.Accion == AccionesAuditadas.StockMovido);
        Assert.Equal([Gestor], _notificaciones.Para(TiposDeNotificacion.StockBajo));
        Assert.Equal([pedido.Id], _pedidos.PedidosBloqueados);
    }

    [Theory]
    [InlineData(null, "efectivo", TipoError.Conflicto, PedidosErrores.CobroRequerido)]
    [InlineData(100.0, null, TipoError.Conflicto, PedidosErrores.CobroRequerido)]
    [InlineData(100.0, " ", TipoError.Conflicto, PedidosErrores.CobroRequerido)]
    [InlineData(0.0, "efectivo", TipoError.Validacion, "monto_invalido")]
    [InlineData(10.005, "efectivo", TipoError.Validacion, "monto_invalido")]
    [InlineData(100.0, "cheque", TipoError.Validacion, "metodo_pago_invalido")]
    public async Task Entregar_exige_el_cobro_y_sin_el_no_cambia_nada(double? monto, string? metodo, TipoError tipo, string codigo)
    {
        var variante = Variante(5);
        var pedido = await PedidoAsync(variante, 2);
        var guardados = _pedidos.Guardados;

        var resultado = await CambiarEstado().HandleAsync(
            new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Entregado, null, (decimal?)monto, metodo), default);

        AssertError(resultado, tipo, codigo);
        Assert.Equal(EstadosDePedido.Pendiente, _pedidos.Pedidos.Single().Estado);
        Assert.Empty(_pedidos.Movimientos);
        Assert.Empty(_finanzas.Movimientos);
        Assert.Equal(guardados, _pedidos.Guardados);
    }

    [Fact]
    public async Task Entregar_registra_el_cobro_en_la_cuenta_del_metodo()
    {
        var variante = Variante(5);
        var pedido = await PedidoAsync(variante, 2);

        var resultado = await CambiarEstado().HandleAsync(
            new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Entregado, null, 15500.50m, " mercado_pago "), default);

        Assert.True(resultado.EsExitoso, resultado.Error?.Codigo);
        var cobro = Assert.Single(_finanzas.Movimientos);
        Assert.Equal(
            (TiposDeMovimientoDeDinero.Ingreso, 15500.50m, OrigenesDeMovimientoDeDinero.PedidoWeb, pedido.Id, _finanzas.Cuenta("mercado_pago").Id),
            (cobro.Tipo, cobro.Monto, cobro.Origen, cobro.OrigenId, cobro.CuentaId));
        Assert.Equal(CategoriasDeMovimientoDeDinero.PedidoWeb, cobro.Categoria);
    }

    [Fact]
    public async Task Entregar_si_una_variante_ya_no_esta_responde_stock_insuficiente_y_no_cambia_nada()
    {
        var variante = Variante(5);
        var pedido = await PedidoAsync(variante, 2);
        _pedidos.Variantes.Remove(variante);
        var guardados = _pedidos.Guardados;

        var resultado = await CambiarEstado().HandleAsync(
            new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Entregado, null, 100m, "efectivo"), default);

        AssertError(resultado, TipoError.Conflicto, PedidosErrores.StockInsuficiente);
        Assert.Equal(EstadosDePedido.Pendiente, _pedidos.Pedidos.Single().Estado);
        Assert.Empty(_pedidos.Movimientos);
        Assert.Equal(guardados, _pedidos.Guardados);
    }

    [Fact]
    public async Task Preparar_y_cancelar_desde_el_panel_libera_la_reserva_con_motivo_obligatorio()
    {
        var variante = Variante(5);
        var pedido = await PedidoAsync(variante, 2);
        var handler = CambiarEstado();

        AssertError(
            await handler.HandleAsync(new CambiarEstadoPedidoCommand(pedido.Id, "vendido", null), default),
            TipoError.Validacion,
            PedidosErrores.EstadoInvalido);
        AssertError(
            await handler.HandleAsync(new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Cancelado, " "), default),
            TipoError.Validacion,
            PedidosErrores.MotivoRequerido);
        AssertError(
            await handler.HandleAsync(new CambiarEstadoPedidoCommand(Guid.NewGuid(), EstadosDePedido.Preparado, null), default),
            TipoError.NoEncontrado,
            PedidosErrores.PedidoInexistente);

        var preparado = await handler.HandleAsync(new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Preparado, null), default);
        Assert.Equal(EstadosDePedido.Preparado, preparado.Valor!.Estado);
        Assert.NotNull(preparado.Valor.PreparadoEn);
        AssertError(
            await handler.HandleAsync(new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Preparado, null), default),
            TipoError.Conflicto,
            PedidosErrores.TransicionInvalida);
        Assert.Equal(2, variante.StockReservado); // preparar no toca la reserva

        var cancelado = await handler.HandleAsync(
            new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Cancelado, "No vino a retirarlo"), default);

        Assert.Equal(
            (EstadosDePedido.Cancelado, OrigenesDeCancelacion.Local, "No vino a retirarlo"),
            (cancelado.Valor!.Estado, cancelado.Valor.CanceladoPor, cancelado.Valor.MotivoCancelacion));
        Assert.Equal((5, 0), (variante.StockActual, variante.StockReservado));
        Assert.Empty(_pedidos.Movimientos);
        var registro = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.Cancelado, registro.Accion);
        Assert.Contains(new CambioDeCampo("cancelado_por", null, OrigenesDeCancelacion.Local), registro.Cambios);
        AssertError(
            await handler.HandleAsync(new CambiarEstadoPedidoCommand(pedido.Id, EstadosDePedido.Entregado, null, 100m, "efectivo"), default),
            TipoError.Conflicto,
            PedidosErrores.TransicionInvalida);
    }

    [Fact]
    public async Task El_cliente_cancela_solo_su_pedido_pendiente_y_libera_la_reserva()
    {
        var variante = Variante(5);
        var pedido = await PedidoAsync(variante, 2);
        var otra = NuevaCuenta("uid-otra", "3498 99-9999");
        var cancelar = new CancelarMiPedidoHandler(_cuentas, _pedidos, _auditoria, new LocalFijo(LocalId), _reloj);

        AssertError(await cancelar.HandleAsync("uid-otra", pedido.Id, null, default), TipoError.NoEncontrado, PedidosErrores.PedidoInexistente);
        AssertError(
            await cancelar.HandleAsync(Uid, pedido.Id, new string('m', 201), default),
            TipoError.Validacion,
            PedidosErrores.MotivoInvalido);

        var cancelado = await cancelar.HandleAsync(Uid, pedido.Id, "Me equivoquÃ© de modelo", default);

        Assert.Equal((EstadosDePedido.Cancelado, OrigenesDeCancelacion.Cliente), (cancelado.Valor!.Estado, cancelado.Valor.CanceladoPor));
        Assert.Equal(0, variante.StockReservado);
        AssertError(await cancelar.HandleAsync(Uid, pedido.Id, null, default), TipoError.Conflicto, PedidosErrores.TransicionInvalida);

        var preparado = await PedidoAsync(variante, 1);
        await CambiarEstado().HandleAsync(new CambiarEstadoPedidoCommand(preparado.Id, EstadosDePedido.Preparado, null), default);
        AssertError(await cancelar.HandleAsync(Uid, preparado.Id, null, default), TipoError.Conflicto, PedidosErrores.TransicionInvalida);
        Assert.Equal(1, variante.StockReservado);
        Assert.NotEqual(otra.Id, _cuenta.Id);
    }

    [Fact]
    public async Task Fusionar_suma_con_el_tope_de_10_agrega_hasta_20_variantes_e_ignora_las_inexistentes()
    {
        var a = Variante(50, nombre: "A");
        var b = Variante(50, nombre: "B");
        AlCarrito(a, 8);
        var fusionar = new FusionarCarritoHandler(_cuentas, _pedidos, _reloj);

        var resultado = await fusionar.HandleAsync(
            Uid,
            [new(a.Id, 5), new(b.Id, 3), new(Guid.NewGuid(), 1), new(b.Id, 1), new(null, 2), new(a.Id, 0)],
            null,
            default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal([(a.Id, 10), (b.Id, 4)], _pedidos.Carrito.Select(i => (i.VarianteId, i.Cantidad)));
        Assert.Equal([(a.Id, 10), (b.Id, 4)], resultado.Valor!.Items.Select(i => (i.VarianteId, i.Cantidad)));
        Assert.Equal(350_000m, resultado.Valor.Total);
        Assert.Equal([_cuenta.Id], _pedidos.CuentasBloqueadas);

        // Con 19 variantes guardadas solo entra una mÃ¡s.
        _pedidos.Carrito.Clear();
        foreach (var variante in Enumerable.Range(0, 19).Select(i => Variante(5, nombre: $"V{i}")))
        {
            AlCarrito(variante, 1);
        }

        await fusionar.HandleAsync(Uid, [new(a.Id, 1), new(b.Id, 1)], null, default);
        Assert.Equal(20, _pedidos.Carrito.Count);
        Assert.Contains(_pedidos.Carrito, i => i.VarianteId == a.Id);
        Assert.DoesNotContain(_pedidos.Carrito, i => i.VarianteId == b.Id);
    }

    [Fact]
    public async Task Reemplazar_quita_con_cantidad_0_recorta_a_10_e_ignora_las_inexistentes()
    {
        var a = Variante(50, nombre: "A");
        var b = Variante(50, nombre: "B");
        var c = Variante(50, nombre: "C");
        AlCarrito(a, 2);
        AlCarrito(b, 2);

        var resultado = await new ReemplazarCarritoHandler(_cuentas, _pedidos, _reloj).HandleAsync(
            Uid, [new(a.Id, 0), new(b.Id, 15), new(c.Id, 1), new(Guid.NewGuid(), 3)], null, default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal([(b.Id, 10), (c.Id, 1)], _pedidos.Carrito.Select(i => (i.VarianteId, i.Cantidad)));
        Assert.Equal(2, resultado.Valor!.Items.Count);
        AssertError(
            await new ReemplazarCarritoHandler(_cuentas, _pedidos, _reloj).HandleAsync("uid-otro", [], null, default),
            TipoError.NoEncontrado,
            "cuenta_inexistente");
    }

    [Fact]
    public async Task El_carrito_muestra_los_problemas_y_cuenta_solo_lo_que_se_puede_pedir()
    {
        var normal = Variante(20, 1_000m, "Normal");
        var poca = Variante(5, 2_000m, "Poca");
        poca.Reservar(2); // quedan 3 disponibles
        var agotada = Variante(1, 3_000m, "Agotada");
        agotada.Reservar(1);
        var oculta = Variante(5, 4_000m, "Oculta", publicado: false);
        var inexistente = Guid.NewGuid();

        var carrito = await new ConsultarCarritoPublicoHandler(_pedidos).HandleAsync(
            [new(normal.Id, 2), new(poca.Id, 5), new(agotada.Id, 1), new(oculta.Id, 1), new(inexistente, 1)], null, default);

        Assert.True(carrito.HayProblemas);
        Assert.Equal(
            [
                (normal.Id, 2, 2_000m, 10, (string?)null),
                (poca.Id, 3, 6_000m, 3, ProblemasDeCarrito.CantidadReducida),
                (agotada.Id, 1, 0m, 0, ProblemasDeCarrito.SinStock),
                (oculta.Id, 1, 0m, 0, ProblemasDeCarrito.NoDisponible),
                (inexistente, 1, 0m, 0, ProblemasDeCarrito.NoDisponible),
            ],
            carrito.Items.Select(i => (i.VarianteId, i.Cantidad, i.Subtotal, i.CantidadMaxima, i.Problema)));
        Assert.Equal(8_000m, carrito.Total);
        Assert.Equal((string.Empty, Guid.Empty, 0m), (carrito.Items[4].ProductoNombre, carrito.Items[4].ProductoId, carrito.Items[4].Precio));
        Assert.Equal("Funda Oculta", carrito.Items[3].ProductoNombre);
        Assert.NotNull(carrito.Items[0].FotoId);

        var sinProblemas = await new ConsultarCarritoPublicoHandler(_pedidos).HandleAsync([new(normal.Id, 1)], null, default);
        Assert.False(sinProblemas.HayProblemas);
        Assert.Equal(1_000m, sinProblemas.Total);
    }

    [Fact]
    public async Task El_vigilante_cancela_solo_los_pendientes_vencidos_y_libera_su_reserva()
    {
        var variante = Variante(10);
        var vencido = await PedidoAsync(variante, 2);
        var preparado = await PedidoAsync(variante, 3);
        await CambiarEstado().HandleAsync(new CambiarEstadoPedidoCommand(preparado.Id, EstadosDePedido.Preparado, null), default);
        _reloj.Ahora = Ahora.AddHours(1);
        var reciente = await PedidoAsync(variante, 1);
        Assert.Equal(6, variante.StockReservado);

        _reloj.Ahora = Ahora.AddHours(12);
        var vencidos = await new VencerPedidosHandler(_pedidos, _auditoria, _reloj).HandleAsync(default);

        Assert.Equal(1, vencidos);
        var pedido = _pedidos.Pedidos.Single(p => p.Id == vencido.Id);
        Assert.Equal(
            (EstadosDePedido.Cancelado, OrigenesDeCancelacion.Vencimiento, PedidoDeTienda.MotivoVencimiento),
            (pedido.Estado, pedido.CanceladoPor, pedido.MotivoCancelacion));
        Assert.Equal(EstadosDePedido.Preparado, _pedidos.Pedidos.Single(p => p.Id == preparado.Id).Estado);
        Assert.Equal(EstadosDePedido.Pendiente, _pedidos.Pedidos.Single(p => p.Id == reciente.Id).Estado);
        Assert.Equal(4, variante.StockReservado);
        Assert.Contains(_auditoria.Registros, r => r.EntidadId == vencido.Id && r.Accion == AccionesAuditadas.Vencido);

        _reloj.Ahora = Ahora.AddHours(13);
        Assert.Equal(1, await new VencerPedidosHandler(_pedidos, _auditoria, _reloj).HandleAsync(default));
        Assert.Equal(3, variante.StockReservado);
    }

    [Fact]
    public async Task El_vigilante_no_vence_pedidos_con_pago_informado_o_pagado()
    {
        var variante = Variante(10);
        var informado = await PedidoAsync(variante, 1);
        var pagado = await PedidoAsync(variante, 1);
        var rechazado = await PedidoAsync(variante, 1);
        PedidoDeTienda Guardado(PedidoDto dto) => _pedidos.Pedidos.Single(p => p.Id == dto.Id);
        foreach (var pedido in new[] { informado, pagado, rechazado })
        {
            Guardado(pedido).InformarPago(
                ComprobanteDePago.Registrar(pedido.Id, "png", "image/png", 100, Ahora), Ahora);
        }

        Guardado(pagado).ConfirmarPago(Gestor, Ahora);
        Guardado(rechazado).RechazarComprobante("No se lee", Gestor, Ahora);
        _reloj.Ahora = Ahora.AddHours(12);

        Assert.Equal(1, await new VencerPedidosHandler(_pedidos, _auditoria, _reloj).HandleAsync(default));

        Assert.Equal(
            (EstadosDePedido.Pendiente, EstadosDePedido.Pendiente, EstadosDePedido.Cancelado),
            (Guardado(informado).Estado, Guardado(pagado).Estado, Guardado(rechazado).Estado));
        Assert.Equal(2, variante.StockReservado);
    }

    [Fact]
    public async Task El_listado_del_panel_filtra_activos_y_rechaza_un_estado_desconocido()
    {
        var variante = Variante(10);
        var primero = await PedidoAsync(variante, 1);
        var segundo = await PedidoAsync(variante, 1);
        await CambiarEstado().HandleAsync(new CambiarEstadoPedidoCommand(primero.Id, EstadosDePedido.Entregado, null, 100m, "efectivo"), default);
        var listar = new ListarPedidosHandler(_pedidos);

        var activos = await listar.HandleAsync(new ListarPedidosQuery("activos", null, new PageRequest()), default);
        Assert.Equal([segundo.Id], activos.Valor!.Items.Select(p => p.Id));
        Assert.Equal("Ana PÃ©rez", activos.Valor.Items[0].Cliente.Nombre);

        var todos = await listar.HandleAsync(new ListarPedidosQuery(null, "ped-000001", new PageRequest()), default);
        Assert.Equal([primero.Id], todos.Valor!.Items.Select(p => p.Id));

        AssertError(
            await listar.HandleAsync(new ListarPedidosQuery("vendido", null, new PageRequest()), default),
            TipoError.Validacion,
            PedidosErrores.EstadoInvalido);
    }

    [Fact]
    public async Task Un_ajuste_negativo_que_pisa_lo_reservado_responde_stock_reservado()
    {
        var productos = new ProductoRepoEnMemoria();
        var producto = Producto.Registrar(
            LocalId, new DatosDeProducto(TiposDeAccesorio.Funda, "Funda de silicona", "Apple", null, []), null, Ahora);
        var variante = VarianteDeProducto.Crear(LocalId, producto.Id, "Negro", "FUN-NEGRO", 15_000m, null, 0, Ahora);
        variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 5, null, null, null, Ahora);
        variante.Reservar(4);
        productos.Productos.Add(producto);
        productos.Variantes.Add(variante);
        var handler = new RegistrarMovimientoHandler(
            productos,
            _auditoria,
            new NotificadorDeStockBajo(_notificaciones, _destinatarios),
            new LocalFijo(LocalId),
            new UsuarioConPermisos(Gestor, Permisos.AccesoriosGestionar, Permisos.AccesoriosStock, Permisos.PreciosDefinir),
            _reloj);

        var reservado = await handler.HandleAsync(
            new RegistrarMovimientoCommand(producto.Id, variante.Id, TiposDeMovimientoDeStock.AjusteNegativo, 2, "Rotura", null), default);
        AssertError(reservado, TipoError.Conflicto, "stock_reservado");
        Assert.Equal(4, reservado.Error!.Datos!["stockReservado"]);

        var insuficiente = await handler.HandleAsync(
            new RegistrarMovimientoCommand(producto.Id, variante.Id, TiposDeMovimientoDeStock.AjusteNegativo, 6, "Rotura", null), default);
        AssertError(insuficiente, TipoError.Conflicto, "stock_insuficiente");

        var ok = await handler.HandleAsync(
            new RegistrarMovimientoCommand(producto.Id, variante.Id, TiposDeMovimientoDeStock.AjusteNegativo, 1, "Rotura", null), default);
        Assert.True(ok.EsExitoso, ok.Error?.Codigo);
        var dto = Assert.Single(ok.Valor!.Variantes);
        Assert.Equal((4, 4, 0), (dto.StockActual, dto.StockReservado, dto.Disponible));
    }
}


