using System.Text;
using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.CrearPedido;
using PuntoIOS.Application.Features.Pedidos.MisPedidos;
using PuntoIOS.Application.Features.Pedidos.Panel;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Finanzas;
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
/// El cliente elige pagar por transferencia, ve los datos del local, sube el comprobante y lo vuelve a ver; el local lo
/// confirma o lo rechaza, registra pagos a mano y devoluciones, y entrega o cancela según el pago.
/// </summary>
public class PagosDePedidoHandlersTests
{
    private const string Uid = "uid-ana";
    private const string UidAjeno = "uid-beto";

    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\ncomprobante");
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 1, 2, 3, 4, 5, 6, 7];
    private static readonly byte[] Heic = [0, 0, 0, 0x18, .. "ftypheic"u8, 0, 0, 0, 0];

    private readonly PedidoRepoEnMemoria _pedidos = new() { Local = new Local(LocalId, "Punto iOS") };
    private readonly CuentaClienteRepositorioEnMemoria _cuentas = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly AlmacenEnMemoria _almacen = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly FinanzasRepoEnMemoria _finanzas = new(LocalId);
    private readonly DestinatariosEnMemoria _destinatarios = new DestinatariosEnMemoria()
        .Con(Gestor, true, Permisos.PedidosVer, Permisos.PedidosGestionar)
        .Con(Guid.NewGuid(), true, Permisos.PedidosVer);

    public PagosDePedidoHandlersTests()
    {
        NuevaCuenta(Uid);
        NuevaCuenta(UidAjeno);
        CargarDatosDelLocal();
    }

    private void NuevaCuenta(string uid)
    {
        var cuenta = CuentaCliente.Crear(uid, $"{uid}@x.com", true, "Firebase", Ahora.AddDays(-1));
        cuenta.ActualizarPerfil("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe", Ahora.AddDays(-1));
        _cuentas.Cuentas.Add(cuenta);
    }

    private void CargarDatosDelLocal() => _pedidos.Local!.CambiarDatosParaTransferir(
        DatosParaTransferir.Normalizar("punto.ios", "2850590940090418135201", "Punto iOS SRL", "Macro", null));

    private void QuitarDatosDelLocal() => _pedidos.Local!.CambiarDatosParaTransferir(null);

    private NotificadorDePedidos Notificador() => new(_notificaciones, _destinatarios);

    private CrearPedidoHandler Crear() =>
        new(_cuentas, _pedidos, _auditoria, Notificador(), new LocalFijo(LocalId), new TopeDiarioPorConexionEnMemoria(_reloj), new PedidosOptions(), _reloj);

    private InformarPagoHandler Informar() =>
        new(_cuentas, _pedidos, _almacen, _auditoria, Notificador(), new LocalFijo(LocalId), _reloj);

    private ObtenerMiPedidoHandler Obtener() => new(_cuentas, _pedidos, new LocalFijo(LocalId), _reloj);

    private ObtenerMiComprobanteHandler Comprobante() => new(_cuentas, _pedidos, _almacen);

    private CancelarMiPedidoHandler Cancelar() => new(_cuentas, _pedidos, _auditoria, new LocalFijo(LocalId), _reloj);

    private static UsuarioConPermisos DelLocal() => new(Gestor, Permisos.PedidosVer, Permisos.PedidosGestionar);

    private ConfirmarPagoHandler Confirmar() => new(_pedidos, _cuentas, _auditoria, DelLocal(), _reloj);

    private RechazarComprobanteHandler Rechazar() => new(_pedidos, _cuentas, _auditoria, DelLocal(), _reloj);

    /// <summary>El que ve el empleado en la ficha; uno cualquiera si el pedido no tiene.</summary>
    private Guid UltimoComprobante(Guid pedidoId) =>
        _pedidos.Pedidos.FirstOrDefault(p => p.Id == pedidoId)?.Comprobantes.LastOrDefault()?.Id ?? Guid.NewGuid();

    private Task<Resultado<PedidoPanelDto>> ConfirmarAsync(Guid pedidoId) =>
        Confirmar().HandleAsync(pedidoId, UltimoComprobante(pedidoId), Ct);

    private Task<Resultado<PedidoPanelDto>> RechazarAsync(Guid pedidoId, string? motivo) =>
        Rechazar().HandleAsync(pedidoId, UltimoComprobante(pedidoId), motivo, Ct);

    private RegistrarPagoHandler Registrar() => new(_pedidos, _cuentas, _auditoria, DelLocal(), _reloj);

    private RegistrarDevolucionHandler Devolver() => new(_pedidos, _cuentas, _auditoria, DelLocal(), _reloj);

    private ObtenerComprobanteDePedidoHandler ComprobanteDelPanel() => new(_pedidos, _almacen);

    private CambiarEstadoPedidoHandler CambiarEstado() =>
        new(
            _pedidos,
            _cuentas,
            _auditoria,
            new NotificadorDeStockBajo(_notificaciones, _destinatarios),
            DelLocal(),
            _reloj,
            new RegistradorDeMovimientosDeDinero(_finanzas, new LocalFijo(LocalId)),
            new CelularRepoEnMemoria());

    private Task<Resultado<PedidoPanelDto>> EntregarAsync(Guid pedidoId, string metodoPago) =>
        CambiarEstado().HandleAsync(
            new CambiarEstadoPedidoCommand(pedidoId, EstadosDePedido.Entregado, null, 25_000m, metodoPago), Ct);

    private Task<Resultado<PedidoPanelDto>> CancelarDesdeElPanelAsync(Guid pedidoId) =>
        CambiarEstado().HandleAsync(new CambiarEstadoPedidoCommand(pedidoId, EstadosDePedido.Cancelado, "No hay más stock"), Ct);

    private Task<Resultado<PedidoDto>> InformarAsync(Guid pedidoId, byte[] archivo, string uid = Uid) =>
        Informar().HandleAsync(uid, pedidoId, new MemoryStream(archivo), archivo.Length, Ct);

    /// <summary>Pone una unidad de $25.000 en el carrito y pide.</summary>
    private Task<Resultado<PedidoDto>> PedirAsync(string? formaDePago)
    {
        var producto = Producto.Registrar(
            LocalId, new DatosDeProducto(TiposDeAccesorio.Funda, "Funda", "Apple", null, []), null, Ahora);
        producto.CambiarEstado(EstadosDeProducto.Publicado, 1, 1);
        var variante = VarianteDeProducto.Crear(
            LocalId, producto.Id, "Negro", $"SKU-{Guid.NewGuid():N}"[..20], 25_000m, null, 0, Ahora);
        variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 5, null, null, null, Ahora);
        _pedidos.Productos.Add(producto);
        _pedidos.Variantes.Add(variante);
        _pedidos.Carrito.Add(ItemDeCarrito.Crear(_cuentas.Cuentas[0].Id, variante.Id, 1, Ahora));
        return Crear().HandleAsync(
            new CrearPedidoCommand(Uid, TiposDeEntrega.Retiro, null, null, 25_000m, formaDePago), Ct);
    }

    private async Task<PedidoDto> CrearPedidoAsync(string? formaDePago = FormasDePago.Transferencia)
    {
        var resultado = await PedirAsync(formaDePago);
        Assert.True(resultado.EsExitoso, resultado.Error?.Codigo);
        return resultado.Valor!;
    }

    /// <summary>Un pedido por transferencia con su comprobante sin revisar.</summary>
    private async Task<PedidoDeTienda> InformadoAsync()
    {
        var p = await CrearPedidoAsync();
        Assert.True((await InformarAsync(p.Id, Pdf)).EsExitoso);
        return Guardado(p.Id);
    }

    private PedidoDeTienda Guardado(Guid id) => _pedidos.Pedidos.Single(p => p.Id == id);

    private static void AssertError<T>(Resultado<T> resultado, TipoError tipo, string codigo)
    {
        Assert.False(resultado.EsExitoso);
        Assert.Equal((tipo, codigo), (resultado.Error!.Tipo, resultado.Error.Codigo));
    }

    [Fact]
    public async Task Informar_guarda_el_comprobante_avisa_y_el_pedido_ya_no_vence()
    {
        var p = await CrearPedidoAsync();

        var r = await InformarAsync(p.Id, Pdf);

        Assert.Equal(EstadosDePago.Informado, r.Valor!.EstadoDePago);
        var comprobante = Assert.Single(r.Valor.Comprobantes);
        Assert.Equal(
            ("application/pdf", EstadosDeComprobante.Pendiente, Ahora),
            (comprobante.TipoContenido, comprobante.Estado, comprobante.SubidoEn));
        Assert.Null(r.Valor.DatosParaTransferir); // ya no admite otro: no hay que volver a transferir
        var (ruta, bytes) = Assert.Single(_almacen.Archivos);
        Assert.Equal($"pedidos/{p.Id}/comprobantes/{comprobante.Id}.pdf", ruta);
        Assert.Equal(Pdf, bytes);

        var aviso = Assert.Single(_notificaciones.Notificaciones, n => n.Tipo == "pago_informado");
        Assert.Equal(
            (Gestor, "Pago informado del pedido PED-000001", $"/pedidos/{p.Id}"), (aviso.UsuarioId, aviso.Titulo, aviso.Enlace));
        Assert.StartsWith("Ana Pérez subió el comprobante de $", aviso.Texto, StringComparison.Ordinal);
        Assert.EndsWith(". Revisalo y confirmá el pago.", aviso.Texto, StringComparison.Ordinal);

        var registro = _auditoria.Registros.Last();
        Assert.Equal((AccionesAuditadas.PagoInformado, p.Id), (registro.Accion, registro.EntidadId));
        Assert.Equal([new CambioDeCampo("estado_de_pago", "sin_pagar", "informado")], registro.Cambios);
        Assert.Contains(p.Id, _pedidos.PedidosBloqueados);

        _reloj.Ahora = p.VenceEn.AddHours(1);
        Assert.Equal(0, await new VencerPedidosHandler(_pedidos, _auditoria, _reloj).HandleAsync(Ct));
        Assert.Equal(EstadosDePedido.Pendiente, Guardado(p.Id).Estado);
    }

    [Fact]
    public async Task Informar_un_pedido_por_whatsapp_lo_pasa_a_transferencia_y_lo_audita()
    {
        var p = await CrearPedidoAsync(null);
        Assert.Equal((FormasDePago.Whatsapp, EstadosDePago.SinPagar), (p.FormaDePago, p.EstadoDePago));

        var r = await InformarAsync(p.Id, Jpeg);

        Assert.Equal(FormasDePago.Transferencia, r.Valor!.FormaDePago);
        Assert.Contains(new CambioDeCampo("forma_de_pago", "whatsapp", "transferencia"), _auditoria.Registros.Last().Cambios);
    }

    [Fact]
    public async Task Informar_con_la_reserva_vencida_responde_pedido_vencido_y_no_guarda_el_archivo()
    {
        var p = await CrearPedidoAsync();
        _reloj.Ahora = p.VenceEn.AddMinutes(2);

        AssertError(await InformarAsync(p.Id, Jpeg), TipoError.Conflicto, "pedido_vencido");

        Assert.Empty(_almacen.Archivos);
        Assert.Equal(1, await new VencerPedidosHandler(_pedidos, _auditoria, _reloj).HandleAsync(Ct));
    }

    [Fact]
    public async Task Crear_con_transferencia_sin_datos_del_local_responde_transferencia_no_disponible()
    {
        QuitarDatosDelLocal();

        AssertError(await PedirAsync(FormasDePago.Transferencia), TipoError.Conflicto, "transferencia_no_disponible");

        Assert.Empty(_pedidos.Pedidos);
        Assert.Single(_pedidos.Carrito);
        Assert.Equal(0, _pedidos.Variantes.Single().StockReservado);
    }

    [Fact]
    public async Task Crear_con_forma_desconocida_responde_forma_de_pago_invalida()
    {
        AssertError(await PedirAsync("mercado_pago"), TipoError.Validacion, "forma_de_pago_invalida");
        Assert.Empty(_pedidos.Pedidos);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("whatsapp")]
    public async Task Crear_sin_forma_de_pago_es_por_whatsapp_aunque_el_local_no_tenga_datos(string? formaDePago)
    {
        QuitarDatosDelLocal();

        var p = await CrearPedidoAsync(formaDePago);

        Assert.Equal((FormasDePago.Whatsapp, (DatosParaTransferirDto?)null), (p.FormaDePago, p.DatosParaTransferir));
    }

    [Fact]
    public async Task El_pedido_por_transferencia_trae_los_datos_para_transferir_y_sin_datos_del_local_trae_null()
    {
        var p = await CrearPedidoAsync();
        var esperados = new DatosParaTransferirDto("punto.ios", "2850590940090418135201", "Punto iOS SRL", "Macro", null);
        Assert.Equal(esperados, p.DatosParaTransferir);
        Assert.Equal(esperados, (await Obtener().HandleAsync(Uid, p.Id, Ct)).Valor!.DatosParaTransferir);

        QuitarDatosDelLocal();
        Assert.Null((await Obtener().HandleAsync(Uid, p.Id, Ct)).Valor!.DatosParaTransferir);
        AssertError(await InformarAsync(p.Id, Pdf), TipoError.Conflicto, "transferencia_no_disponible");

        // Con la reserva vencida tampoco: transferir ya no sirve.
        CargarDatosDelLocal();
        _reloj.Ahora = p.VenceEn;
        Assert.Null((await Obtener().HandleAsync(Uid, p.Id, Ct)).Valor!.DatosParaTransferir);
    }

    [Fact]
    public async Task Un_archivo_heic_vacio_o_de_mas_de_10_MB_responde_su_codigo()
    {
        var p = await CrearPedidoAsync();
        var justo = new byte[PedidoDeTienda.TamanoMaximoComprobanteBytes];
        Pdf.CopyTo(justo, 0);
        var grande = new byte[PedidoDeTienda.TamanoMaximoComprobanteBytes + 1];
        Pdf.CopyTo(grande, 0);

        AssertError(await InformarAsync(p.Id, Heic), TipoError.Validacion, "comprobante_invalido");
        AssertError(await InformarAsync(p.Id, []), TipoError.Validacion, "comprobante_invalido");
        AssertError(await InformarAsync(p.Id, grande), TipoError.Validacion, "comprobante_muy_grande");
        // Aunque declare que es chico, cuenta lo que llega.
        AssertError(
            await Informar().HandleAsync(Uid, p.Id, new MemoryStream(grande), 10, Ct),
            TipoError.Validacion,
            "comprobante_muy_grande");
        Assert.Empty(_almacen.Archivos);
        Assert.Equal(EstadosDePago.SinPagar, Guardado(p.Id).EstadoDePago);

        Assert.True((await InformarAsync(p.Id, justo)).EsExitoso);
    }

    [Fact]
    public async Task Un_segundo_comprobante_con_el_pago_informado_responde_pago_no_admite_comprobante()
    {
        var p = await CrearPedidoAsync();
        await InformarAsync(p.Id, Pdf);

        AssertError(await InformarAsync(p.Id, Jpeg), TipoError.Conflicto, "pago_no_admite_comprobante");

        Assert.Single(_almacen.Archivos);
        Assert.Single(Guardado(p.Id).Comprobantes);
        Assert.Single(_notificaciones.Notificaciones, n => n.Tipo == "pago_informado");
    }

    [Fact]
    public async Task Tras_un_rechazo_se_sube_otro_y_el_cliente_ve_el_motivo_del_primero()
    {
        var p = await CrearPedidoAsync();
        await InformarAsync(p.Id, Pdf);
        Guardado(p.Id).RechazarComprobante("No se lee el monto", Gestor, Ahora);

        var r = await InformarAsync(p.Id, Jpeg);

        Assert.Equal(EstadosDePago.Informado, r.Valor!.EstadoDePago);
        Assert.Equal(
            [("rechazado", "No se lee el monto"), ("pendiente", null)],
            r.Valor.Comprobantes.Select(c => (c.Estado, c.MotivoRechazo)));
        Assert.Equal(2, _almacen.Archivos.Count);
        Assert.Equal(p.VenceEn, r.Valor.VenceEn);
    }

    [Fact]
    public async Task Con_10_comprobantes_responde_demasiados_comprobantes()
    {
        var p = await CrearPedidoAsync();
        for (var i = 0; i < PedidoDeTienda.MaximoComprobantes; i++)
        {
            Assert.True((await InformarAsync(p.Id, Pdf)).EsExitoso);
            Guardado(p.Id).RechazarComprobante("No se lee", Gestor, Ahora);
        }

        AssertError(await InformarAsync(p.Id, Pdf), TipoError.Conflicto, "demasiados_comprobantes");
        Assert.Equal(PedidoDeTienda.MaximoComprobantes, _almacen.Archivos.Count);
    }

    [Fact]
    public async Task El_cliente_no_cancela_con_pago_informado_ni_pagado()
    {
        var p = await CrearPedidoAsync();
        await InformarAsync(p.Id, Pdf);

        AssertError(await Cancelar().HandleAsync(Uid, p.Id, null, Ct), TipoError.Conflicto, "pago_en_curso");
        Guardado(p.Id).ConfirmarPago(Gestor, Ahora);
        AssertError(await Cancelar().HandleAsync(Uid, p.Id, null, Ct), TipoError.Conflicto, "pago_en_curso");

        Assert.Equal(EstadosDePedido.Pendiente, Guardado(p.Id).Estado);
        Assert.Equal(1, _pedidos.Variantes.Single().StockReservado);
    }

    [Fact]
    public async Task El_comprobante_de_un_pedido_ajeno_es_inexistente()
    {
        var p = await CrearPedidoAsync();
        var comprobanteId = (await InformarAsync(p.Id, Pdf)).Valor!.Comprobantes.Single().Id;

        var propio = await Comprobante().HandleAsync(Uid, p.Id, comprobanteId, Ct);
        Assert.Equal("application/pdf", propio.Valor!.TipoContenido);
        using var leido = new MemoryStream();
        await propio.Valor.Contenido.CopyToAsync(leido, Ct);
        Assert.Equal(Pdf, leido.ToArray());

        var ajeno = await Comprobante().HandleAsync(UidAjeno, p.Id, comprobanteId, Ct);
        var inexistente = await Comprobante().HandleAsync(Uid, p.Id, Guid.NewGuid(), Ct);
        AssertError(ajeno, TipoError.NoEncontrado, "comprobante_inexistente");
        Assert.Equal(inexistente.Error, ajeno.Error);
        AssertError(await InformarAsync(p.Id, Pdf, UidAjeno), TipoError.NoEncontrado, "pedido_inexistente");

        _almacen.Archivos.Clear();
        AssertError(await Comprobante().HandleAsync(Uid, p.Id, comprobanteId, Ct), TipoError.NoEncontrado, "comprobante_inexistente");
    }

    [Fact]
    public async Task Confirmar_deja_pagado_por_transferencia_y_audita()
    {
        var p = await InformadoAsync();
        _pedidos.PedidosBloqueados.Clear();
        _reloj.Ahora = Ahora.AddHours(1);

        var r = await ConfirmarAsync(p.Id);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal(
            (EstadosDePago.Pagado, MediosDePago.Transferencia, _reloj.Ahora),
            (r.Valor!.EstadoDePago, r.Valor.MedioDePago, r.Valor.PagadoEn));
        Assert.Equal(EstadosDeComprobante.Aceptado, r.Valor.Comprobantes.Single().Estado);
        Assert.Equal($"{Uid}@x.com", r.Valor.Cliente.Email);
        Assert.Equal(Gestor, p.PagoRegistradoPorUsuarioId);
        var registro = _auditoria.Registros.Last();
        Assert.Equal(
            (AccionesAuditadas.PagoConfirmado, p.Id, (Guid?)Gestor), (registro.Accion, registro.EntidadId, registro.UsuarioId));
        Assert.Equal([new CambioDeCampo("estado_de_pago", "informado", "pagado")], registro.Cambios);
        Assert.Equal([p.Id], _pedidos.PedidosBloqueados);
        Assert.Empty(_finanzas.Movimientos); // el libro de dinero no se toca hasta entregar
    }

    [Fact]
    public async Task Rechazar_exige_motivo_y_a_tiempo_deja_rechazado_con_el_plazo_original()
    {
        var p = await InformadoAsync();
        var venceEn = p.VenceEn;
        _reloj.Ahora = Ahora.AddHours(2);

        AssertError(await RechazarAsync(p.Id, "  "), TipoError.Validacion, "motivo_requerido");
        AssertError(await RechazarAsync(p.Id, null), TipoError.Validacion, "motivo_requerido");
        AssertError(await RechazarAsync(p.Id, "no"), TipoError.Validacion, "motivo_invalido");
        AssertError(await RechazarAsync(p.Id, new string('m', 201)), TipoError.Validacion, "motivo_invalido");
        Assert.Equal(EstadosDePago.Informado, p.EstadoDePago);

        var r = await RechazarAsync(p.Id, " No se lee  el monto ");

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal((EstadosDePago.Rechazado, venceEn), (r.Valor!.EstadoDePago, r.Valor.VenceEn));
        var comprobante = Assert.Single(r.Valor.Comprobantes);
        Assert.Equal(
            (EstadosDeComprobante.Rechazado, "No se lee el monto", _reloj.Ahora),
            (comprobante.Estado, comprobante.MotivoRechazo, comprobante.RevisadoEn));
        var registro = _auditoria.Registros.Last();
        Assert.Equal((AccionesAuditadas.ComprobanteRechazado, (Guid?)Gestor), (registro.Accion, registro.UsuarioId));
        Assert.Equal(
            [new CambioDeCampo("estado_de_pago", "informado", "rechazado"), new CambioDeCampo("motivo", null, "No se lee el monto")],
            registro.Cambios);
    }

    [Fact]
    public async Task Confirmar_o_rechazar_sin_un_comprobante_por_revisar_responde_pago_no_informado()
    {
        var p = await CrearPedidoAsync();
        AssertError(await ConfirmarAsync(p.Id), TipoError.Conflicto, "pago_no_informado");
        AssertError(await RechazarAsync(p.Id, "No llegó"), TipoError.Conflicto, "pago_no_informado");

        await InformarAsync(p.Id, Pdf);
        Assert.True((await ConfirmarAsync(p.Id)).EsExitoso);
        var registros = _auditoria.Registros.Count;

        AssertError(await ConfirmarAsync(p.Id), TipoError.Conflicto, "pago_no_informado");
        AssertError(await RechazarAsync(p.Id, "No llegó"), TipoError.Conflicto, "pago_no_informado");
        Assert.Equal(EstadosDePago.Pagado, Guardado(p.Id).EstadoDePago);
        Assert.Equal(registros, _auditoria.Registros.Count);
    }

    /// <summary>
    /// Un empleado rechaza, el cliente sube otro y un segundo empleado, con la pantalla vieja, confirma o rechaza el primero:
    /// nadie decide sobre un comprobante que no vio.
    /// </summary>
    [Fact]
    public async Task Confirmar_o_rechazar_un_comprobante_viejo_responde_comprobante_desactualizado_y_no_cambia_nada()
    {
        var p = await InformadoAsync();
        var viejo = UltimoComprobante(p.Id);
        Assert.True((await RechazarAsync(p.Id, "No se lee")).EsExitoso);
        Assert.True((await InformarAsync(p.Id, Jpeg)).EsExitoso);
        var (guardados, registros) = (_pedidos.Guardados, _auditoria.Registros.Count);

        var confirmado = await Confirmar().HandleAsync(p.Id, viejo, Ct);
        AssertError(confirmado, TipoError.Conflicto, "comprobante_desactualizado");
        Assert.Equal("El cliente subió otro comprobante. Revisalo antes de seguir.", confirmado.Error!.Mensaje);
        AssertError(
            await Rechazar().HandleAsync(p.Id, viejo, "No se lee", Ct), TipoError.Conflicto, "comprobante_desactualizado");
        AssertError(await Confirmar().HandleAsync(p.Id, Guid.NewGuid(), Ct), TipoError.Conflicto, "comprobante_desactualizado");

        Assert.Equal((EstadosDePago.Informado, (string?)null), (p.EstadoDePago, p.MedioDePago));
        Assert.Equal(["rechazado", "pendiente"], p.Comprobantes.Select(c => c.Estado));
        Assert.Equal((guardados, registros), (_pedidos.Guardados, _auditoria.Registros.Count));
        Assert.True((await ConfirmarAsync(p.Id)).EsExitoso);
        Assert.Equal(["rechazado", "aceptado"], p.Comprobantes.Select(c => c.Estado));
    }

    [Fact]
    public async Task El_orden_es_404_despues_400_despues_pago_no_informado_y_al_final_el_desactualizado()
    {
        var inexistente = Guid.NewGuid();
        AssertError(await Confirmar().HandleAsync(inexistente, null, Ct), TipoError.NoEncontrado, "pedido_inexistente");
        AssertError(await Rechazar().HandleAsync(inexistente, null, null, Ct), TipoError.NoEncontrado, "pedido_inexistente");

        var p = await CrearPedidoAsync();
        var sinId = await Confirmar().HandleAsync(p.Id, null, Ct);
        AssertError(sinId, TipoError.Validacion, "comprobante_requerido");
        Assert.Equal("Falta indicar qué comprobante revisaste.", sinId.Error!.Mensaje);
        AssertError(await Rechazar().HandleAsync(p.Id, null, "No se lee", Ct), TipoError.Validacion, "comprobante_requerido");
        AssertError(await Rechazar().HandleAsync(p.Id, Guid.NewGuid(), " ", Ct), TipoError.Validacion, "motivo_requerido");
        AssertError(await Confirmar().HandleAsync(p.Id, Guid.NewGuid(), Ct), TipoError.Conflicto, "pago_no_informado");
        AssertError(await Rechazar().HandleAsync(p.Id, Guid.NewGuid(), "No se lee", Ct), TipoError.Conflicto, "pago_no_informado");
    }

    [Theory]
    [InlineData("transferencia")]
    [InlineData("efectivo")]
    [InlineData(" otro ")]
    public async Task Registrar_pago_a_mano_acepta_transferencia_efectivo_u_otro(string medio)
    {
        var p = await CrearPedidoAsync(null);

        var r = await Registrar().HandleAsync(p.Id, medio, Ct);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal((EstadosDePago.Pagado, medio.Trim()), (r.Valor!.EstadoDePago, r.Valor.MedioDePago));
        var registro = _auditoria.Registros.Last();
        Assert.Equal((AccionesAuditadas.PagoRegistrado, (Guid?)Gestor), (registro.Accion, registro.UsuarioId));
        Assert.Equal(
            [new CambioDeCampo("estado_de_pago", "sin_pagar", "pagado"), new CambioDeCampo("medio", null, medio.Trim())],
            registro.Cambios);
        Assert.Empty(_finanzas.Movimientos);
    }

    [Theory]
    [InlineData("cheque")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Registrar_con_un_medio_desconocido_responde_medio_invalido(string? medio)
    {
        var p = await CrearPedidoAsync();

        AssertError(await Registrar().HandleAsync(p.Id, medio, Ct), TipoError.Validacion, "medio_invalido");

        Assert.Equal(EstadosDePago.SinPagar, Guardado(p.Id).EstadoDePago);
    }

    [Fact]
    public async Task Registrar_sobre_un_pagado_responde_pago_ya_registrado()
    {
        var p = await InformadoAsync();
        AssertError(await Registrar().HandleAsync(p.Id, "efectivo", Ct), TipoError.Conflicto, "pago_por_revisar");
        await ConfirmarAsync(p.Id);

        AssertError(await Registrar().HandleAsync(p.Id, "efectivo", Ct), TipoError.Conflicto, "pago_ya_registrado");
        await CancelarDesdeElPanelAsync(p.Id);
        AssertError(await Registrar().HandleAsync(p.Id, "efectivo", Ct), TipoError.Conflicto, "pago_ya_registrado");
        await Devolver().HandleAsync(p.Id, Ct);
        AssertError(await Registrar().HandleAsync(p.Id, "efectivo", Ct), TipoError.Conflicto, "pago_ya_registrado");

        Assert.Equal(MediosDePago.Transferencia, p.MedioDePago);
    }

    [Fact]
    public async Task Registrar_sobre_un_rechazado_lo_paga_y_sobre_un_cancelado_responde_transicion_invalida()
    {
        var rechazado = await InformadoAsync();
        await RechazarAsync(rechazado.Id, "No se lee");
        Assert.True((await Registrar().HandleAsync(rechazado.Id, "efectivo", Ct)).EsExitoso);
        Assert.Equal(EstadosDePago.Pagado, rechazado.EstadoDePago);

        var cancelado = await CrearPedidoAsync();
        await CancelarDesdeElPanelAsync(cancelado.Id);
        AssertError(await Registrar().HandleAsync(cancelado.Id, "efectivo", Ct), TipoError.Conflicto, "transicion_invalida");
        Assert.Equal(EstadosDePago.SinPagar, Guardado(cancelado.Id).EstadoDePago);
    }

    [Fact]
    public async Task Entregar_o_cancelar_con_pago_informado_responde_pago_por_revisar_y_no_cambia_nada()
    {
        var p = await InformadoAsync();
        var guardados = _pedidos.Guardados;

        AssertError(await EntregarAsync(p.Id, "transferencia_bancaria"), TipoError.Conflicto, "pago_por_revisar");
        AssertError(await CancelarDesdeElPanelAsync(p.Id), TipoError.Conflicto, "pago_por_revisar");

        Assert.Equal((EstadosDePedido.Pendiente, EstadosDePago.Informado), (p.Estado, p.EstadoDePago));
        Assert.Equal((5, 1), (_pedidos.Variantes.Single().StockActual, _pedidos.Variantes.Single().StockReservado));
        Assert.Empty(_pedidos.Movimientos);
        Assert.Empty(_finanzas.Movimientos);
        Assert.Equal(guardados, _pedidos.Guardados);

        // Prepararlo sí se puede: el pago va aparte.
        Assert.True((await CambiarEstado().HandleAsync(
            new CambiarEstadoPedidoCommand(p.Id, EstadosDePedido.Preparado, null), Ct)).EsExitoso);
        Assert.Equal([new CambioDeCampo("estado", "pendiente", "preparado")], _auditoria.Registros.Last().Cambios);
    }

    [Fact]
    public async Task Cancelar_un_pagado_lo_deja_a_devolver_y_audita_el_estado_de_pago()
    {
        var p = await InformadoAsync();
        await ConfirmarAsync(p.Id);

        var r = await CancelarDesdeElPanelAsync(p.Id);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal((EstadosDePedido.Cancelado, EstadosDePago.ADevolver), (r.Valor!.Estado, r.Valor.EstadoDePago));
        var registro = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.Cancelado, registro.Accion);
        Assert.Contains(new CambioDeCampo("estado_de_pago", "pagado", "a_devolver"), registro.Cambios);
        Assert.Equal(0, _pedidos.Variantes.Single().StockReservado);
        Assert.Empty(_finanzas.Movimientos);
    }

    [Fact]
    public async Task La_devolucion_solo_desde_a_devolver()
    {
        var p = await InformadoAsync();
        AssertError(await Devolver().HandleAsync(p.Id, Ct), TipoError.Conflicto, "sin_devolucion_pendiente");
        await ConfirmarAsync(p.Id);
        AssertError(await Devolver().HandleAsync(p.Id, Ct), TipoError.Conflicto, "sin_devolucion_pendiente");
        await CancelarDesdeElPanelAsync(p.Id);
        _reloj.Ahora = Ahora.AddDays(1);

        var r = await Devolver().HandleAsync(p.Id, Ct);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal((EstadosDePago.Devuelto, _reloj.Ahora), (r.Valor!.EstadoDePago, r.Valor.DevueltoEn));
        Assert.Equal(Gestor, p.DevueltoPorUsuarioId);
        var registro = _auditoria.Registros.Last();
        Assert.Equal((AccionesAuditadas.DevolucionRegistrada, (Guid?)Gestor), (registro.Accion, registro.UsuarioId));
        Assert.Equal([new CambioDeCampo("estado_de_pago", "a_devolver", "devuelto")], registro.Cambios);
        Assert.Empty(_finanzas.Movimientos);
        AssertError(await Devolver().HandleAsync(p.Id, Ct), TipoError.Conflicto, "sin_devolucion_pendiente");
    }

    [Fact]
    public async Task Entregar_sin_pagar_con_efectivo_queda_pagado_en_efectivo_y_anota_el_cobro_como_hoy()
    {
        var p = await CrearPedidoAsync(null);

        var r = await EntregarAsync(p.Id, "efectivo");

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal(
            (EstadosDePedido.Entregado, EstadosDePago.Pagado, MediosDePago.Efectivo),
            (r.Valor!.Estado, r.Valor.EstadoDePago, r.Valor.MedioDePago));
        var cobro = Assert.Single(_finanzas.Movimientos);
        Assert.Equal(
            (TiposDeMovimientoDeDinero.Ingreso, 25_000m, p.Id, _finanzas.Cuenta("efectivo").Id),
            (cobro.Tipo, cobro.Monto, cobro.OrigenId, cobro.CuentaId));
        var registro = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.Entregado, registro.Accion);
        Assert.Contains(new CambioDeCampo("estado_de_pago", "sin_pagar", "pagado"), registro.Cambios);
    }

    [Fact]
    public async Task Entregar_un_pagado_anota_el_cobro_una_sola_vez_con_el_metodo_y_conserva_el_medio()
    {
        var p = await InformadoAsync();
        await ConfirmarAsync(p.Id);
        var pagadoEn = p.PagadoEn;
        _reloj.Ahora = Ahora.AddHours(3);

        var r = await EntregarAsync(p.Id, "transferencia_bancaria");
        AssertError(await EntregarAsync(p.Id, "transferencia_bancaria"), TipoError.Conflicto, "transicion_invalida");

        Assert.Equal(
            (EstadosDePago.Pagado, MediosDePago.Transferencia, pagadoEn),
            (r.Valor!.EstadoDePago, r.Valor.MedioDePago, r.Valor.PagadoEn));
        var cobro = Assert.Single(_finanzas.Movimientos);
        var cuenta = await _finanzas.ObtenerCuentaPorMetodoPagoAsync("transferencia_bancaria", Ct);
        Assert.Equal((25_000m, cuenta!.Id), (cobro.Monto, cobro.CuentaId));
        Assert.DoesNotContain(_auditoria.Registros.Last().Cambios, c => c.Campo == "estado_de_pago"); // no cambió
    }

    [Fact]
    public async Task Las_acciones_de_pago_sobre_un_pedido_inexistente_responden_404()
    {
        var id = Guid.NewGuid();

        AssertError(await ConfirmarAsync(id), TipoError.NoEncontrado, "pedido_inexistente");
        AssertError(await RechazarAsync(id, "No se lee"), TipoError.NoEncontrado, "pedido_inexistente");
        AssertError(await Registrar().HandleAsync(id, "efectivo", Ct), TipoError.NoEncontrado, "pedido_inexistente");
        AssertError(await Devolver().HandleAsync(id, Ct), TipoError.NoEncontrado, "pedido_inexistente");
    }

    [Fact]
    public async Task El_panel_abre_el_comprobante_de_ese_pedido_y_otro_es_inexistente()
    {
        var p = await InformadoAsync();
        var comprobanteId = p.Comprobantes.Single().Id;

        var r = await ComprobanteDelPanel().HandleAsync(p.Id, comprobanteId, Ct);

        Assert.Equal("application/pdf", r.Valor!.TipoContenido);
        using var leido = new MemoryStream();
        await r.Valor.Contenido.CopyToAsync(leido, Ct);
        Assert.Equal(Pdf, leido.ToArray());
        var otro = await CrearPedidoAsync();
        AssertError(
            await ComprobanteDelPanel().HandleAsync(p.Id, Guid.NewGuid(), Ct), TipoError.NoEncontrado, "comprobante_inexistente");
        AssertError(
            await ComprobanteDelPanel().HandleAsync(otro.Id, comprobanteId, Ct), TipoError.NoEncontrado, "comprobante_inexistente");
        _almacen.Archivos.Clear();
        AssertError(
            await ComprobanteDelPanel().HandleAsync(p.Id, comprobanteId, Ct), TipoError.NoEncontrado, "comprobante_inexistente");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" ", null)]
    [InlineData("sin_pagar", "sin_pagar")]
    [InlineData("informado", "informado")]
    [InlineData(" pagado ", "pagado")]
    [InlineData("rechazado", "rechazado")]
    [InlineData("a_devolver", "a_devolver")]
    [InlineData("devuelto", "devuelto")]
    public async Task Listar_filtra_por_pago(string? pago, string? esperado)
    {
        var r = await new ListarPedidosHandler(_pedidos).HandleAsync(
            new ListarPedidosQuery(null, null, new PageRequest(), pago), Ct);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal(esperado is null ? null : [esperado], _pedidos.UltimoFiltro!.EstadosDePago);
    }

    [Fact]
    public async Task Listar_con_un_pago_desconocido_responde_pago_invalido()
    {
        var r = await new ListarPedidosHandler(_pedidos).HandleAsync(
            new ListarPedidosQuery(null, null, new PageRequest(), "x"), Ct);

        AssertError(r, TipoError.Validacion, "pago_invalido");
        Assert.Null(_pedidos.UltimoFiltro);
    }

    /// <summary>
    /// Los entregados antes de esta función quedaron <c>sin_pagar</c> aunque se cobraron al entregar: el filtro lista solo lo
    /// que falta cobrar, también combinado con el estado.
    /// </summary>
    [Fact]
    public async Task Listar_sin_pagar_deja_afuera_los_entregados_y_los_cancelados()
    {
        var pendiente = await CrearPedidoAsync();
        var preparado = await CrearPedidoAsync();
        Guardado(preparado.Id).Preparar(Gestor, Ahora);
        var entregadoAntes = await CrearPedidoAsync();
        Guardado(entregadoAntes.Id).Entregar(Gestor, Ahora); // sin método de cobro: como los viejos
        var cancelado = await CrearPedidoAsync();
        Guardado(cancelado.Id).Cancelar(OrigenesDeCancelacion.Local, "No vino", Gestor, Ahora);
        Assert.Equal(4, _pedidos.Pedidos.Count(p => p.EstadoDePago == EstadosDePago.SinPagar));

        async Task<IEnumerable<Guid>> ListarAsync(string? estado, string? pago)
        {
            var r = await new ListarPedidosHandler(_pedidos).HandleAsync(
                new ListarPedidosQuery(estado, null, new PageRequest(), pago), Ct);
            Assert.True(r.EsExitoso, r.Error?.Codigo);
            return r.Valor!.Items.Select(p => p.Id);
        }

        Assert.Equal([pendiente.Id, preparado.Id], await ListarAsync(null, "sin_pagar"));
        Assert.Equal([pendiente.Id, preparado.Id], await ListarAsync("activos", "sin_pagar"));
        Assert.Equal([preparado.Id], await ListarAsync("preparado", "sin_pagar"));
        Assert.Empty(await ListarAsync("entregado", "sin_pagar"));
        Assert.Empty(await ListarAsync("cancelado", "sin_pagar"));
        Assert.Equal([entregadoAntes.Id], await ListarAsync("entregado", null));
        Assert.Equal(4, (await ListarAsync(null, null)).Count());
    }

    [Fact]
    public void El_formato_se_reconoce_por_el_contenido()
    {
        Assert.Equal(("application/pdf", "pdf"), FormatoDeComprobante.Detectar(Pdf));
        Assert.Equal(("image/jpeg", "jpg"), FormatoDeComprobante.Detectar(Jpeg));
        Assert.Null(FormatoDeComprobante.Detectar(Heic));
        Assert.Null(FormatoDeComprobante.Detectar("%PDF"u8));
        Assert.Null(FormatoDeComprobante.Detectar(" %PDF-1.7"u8));
        Assert.Null(FormatoDeComprobante.Detectar([]));
    }
}
