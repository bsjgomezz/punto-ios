using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.ActualizarCelular;
using PuntoIOS.Application.Features.Celulares.CambiarEstado;
using PuntoIOS.Application.Features.Celulares.ConsultarCelulares;
using PuntoIOS.Application.Features.Celulares.Costos;
using PuntoIOS.Application.Features.Celulares.Fotos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Celulares.Ventas;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Finanzas;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Reparaciones;
using PuntoIOS.UnitTests.Operaciones;

namespace PuntoIOS.UnitTests.Celulares;

/// <summary>
/// Compra de iPhones (casos de uso a mano): lo que reservó un pedido de la tienda no se reserva, vende, publica, oculta ni
/// edita desde la ficha, y la ficha y las ventas dicen de qué pedido son.
/// </summary>
public class CelularReservadoPorPedidoHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Vendedor = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Pedido = Guid.NewGuid();

    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly AlmacenEnMemoria _almacen = new();
    private readonly FinanzasRepoEnMemoria _finanzas = new(LocalId);
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly LocalFijo _local = new(LocalId);

    private readonly UsuarioConPermisos _usuario = new(
        Vendedor, Permisos.CelularesVer, Permisos.CelularesGestionar, Permisos.CelularesVender, Permisos.CelularesVerCostos);

    public CelularReservadoPorPedidoHandlersTests()
    {
        _celulares.Locales.Add(new Local(LocalId, "Punto iOS"));
        _celulares.Clientes[Ana] = new ClienteDeCelular(Ana, "Ana Pérez", "3498 111111", false);
        _celulares.NumerosDePedido[Pedido] = "PED-000012";
    }

    private CelularEnVenta Disponible()
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        _celulares.Agregar(celular);
        _celulares.AgregarFoto(FotoCelular.Registrar(LocalId, celular.Id, "jpg", "image/jpeg", 10, null, Ahora, 0));
        return celular;
    }

    private CelularEnVenta ReservadoPorPedido(Guid? pedidoId = null)
    {
        var celular = Disponible();
        celular.ReservarParaPedido(pedidoId ?? Pedido);
        return celular;
    }

    /// <summary>Un celular vendido al entregar ese pedido.</summary>
    private CelularEnVenta VendidoPorPedido(Guid pedidoId)
    {
        var celular = ReservadoPorPedido(pedidoId);
        _celulares.AgregarVenta(VentaDeCelular.VenderPorPedido(
            celular, pedidoId, null, 450_000m, MetodosDePago.Efectivo, "30_dias", null, Vendedor, Ahora));
        return celular;
    }

    private RegistradorDeMovimientosDeDinero Movimientos() => new(_finanzas, _local);

    private Task<Resultado<CelularDto>> ReservarAsync(Guid id) =>
        new ReservarCelularHandler(_celulares, _auditoria, _local, _usuario, _reloj, Movimientos()).HandleAsync(
            new ReservarCelularCommand(id, Ana, 90_000m, MetodosDePago.Efectivo, null, null), default);

    private Task<Resultado<CelularDto>> VenderAsync(Guid id) =>
        new VenderCelularHandler(_celulares, _auditoria, _usuario, _reloj, Movimientos()).HandleAsync(
            new VenderCelularCommand(id, null, null, MetodosDePago.Efectivo, "30_dias"), default);

    private async Task<CelularDto> FichaAsync(Guid id) =>
        (await new ObtenerCelularHandler(_celulares, _usuario).HandleAsync(id, default)).Valor!;

    /// <summary>Intenta la acción a mano, siempre con datos válidos, y devuelve su error.</summary>
    private async Task<Error?> IntentarAsync(string accion, Guid id)
    {
        using var foto = new MemoryStream(ChecklistYFotosTests.Jpeg);
        var fotoId = _celulares.Fotos.Single(f => f.CelularId == id).Id;
        return accion switch
        {
            "reservar" => (await ReservarAsync(id)).Error,
            "vender" => (await VenderAsync(id)).Error,
            "editar" => (await new ActualizarCelularHandler(_celulares, _auditoria, _local, _usuario, _reloj).HandleAsync(
                new ActualizarCelularCommand(
                    id,
                    new DatosCelularPedido("Apple", "iPhone 15", "128 GB", "Negro", EstadosFisicos.MuyBueno, 86, null, null, null, 1m),
                    false,
                    null),
                default)).Error,
            "extender" => (await new ExtenderReservaHandler(_celulares, _auditoria, _usuario, _reloj).HandleAsync(
                new ExtenderReservaCommand(id, Ahora.AddDays(2)), default)).Error,
            "cancelar" => (await new CancelarReservaHandler(_celulares, _auditoria, _usuario, _reloj).HandleAsync(
                new CancelarReservaCommand(id, "Se arrepintió"), default)).Error,
            "agregar_foto" => (await new AgregarFotoCelularHandler(_celulares, _almacen, _auditoria, _local, _usuario, _reloj)
                .HandleAsync(id, foto, foto.Length, default)).Error,
            "quitar_foto" => (await new EliminarFotoCelularHandler(_celulares, _auditoria, _local, _usuario, _reloj)
                .HandleAsync(id, fotoId, default)).Error,
            "ordenar_fotos" => (await new ReordenarFotosCelularHandler(_celulares, _auditoria, _local, _usuario, _reloj)
                .HandleAsync(id, [fotoId], default)).Error,
            _ => (await new CambiarEstadoCelularHandler(_celulares, _auditoria, _local, _usuario, _reloj).HandleAsync(
                new CambiarEstadoCelularCommand(id, accion), default)).Error,
        };
    }

    /// <summary>El celular sigue reservado por el pedido, se miró bloqueado una vez y no se guardó nada.</summary>
    private void AssertNoSeToco(CelularEnVenta celular)
    {
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)Pedido, 0), (celular.Estado, celular.ReservadoPorPedidoId, _celulares.Guardados));
        Assert.Equal(1, _celulares.Bloqueos);
        Assert.Empty(_celulares.Reservas);
        Assert.Empty(_celulares.Ventas);
        Assert.Empty(_finanzas.Movimientos);
        Assert.Empty(_auditoria.Registros);
    }

    /// <summary>"disponible" es volver a publicarlo; un estado que no existe tampoco cambia lo que se responde.</summary>
    [Theory]
    [InlineData("reservar")]
    [InlineData("vender")]
    [InlineData("editar")]
    [InlineData(EstadosDeCelular.Disponible)]
    [InlineData(EstadosDeCelular.Oculto)]
    [InlineData(EstadosDeCelular.Borrador)]
    [InlineData(EstadosDeCelular.Archivado)]
    [InlineData(EstadosDeCelular.Reservado)]
    [InlineData(EstadosDeCelular.Vendido)]
    [InlineData("inventado")]
    public async Task Un_reservado_por_pedido_no_se_toca_a_mano(string accion)
    {
        var celular = ReservadoPorPedido();

        var error = await IntentarAsync(accion, celular.Id);

        Assert.Equal((TipoError.Conflicto, "reservado_por_pedido"), (error!.Tipo, error.Codigo));
        Assert.Equal("Está reservado por el pedido PED-000012: entregalo o cancelalo desde ese pedido.", error.Mensaje);
        Assert.Equal((Pedido, "PED-000012"), (error.Datos!["pedidoId"], error.Datos["pedidoNumero"]));
        AssertNoSeToco(celular);
    }

    /// <summary>No tiene reserva con seña, y con cualquier reserva las fotos no se tocan: ya lo rechazaban por eso.</summary>
    [Theory]
    [InlineData("extender", "reserva_no_activa")]
    [InlineData("cancelar", "reserva_no_activa")]
    [InlineData("agregar_foto", "celular_no_editable")]
    [InlineData("quitar_foto", "celular_no_editable")]
    [InlineData("ordenar_fotos", "celular_no_editable")]
    public async Task La_reserva_con_sena_y_las_fotos_tampoco_lo_tocan(string accion, string codigo)
    {
        var celular = ReservadoPorPedido();

        var error = await IntentarAsync(accion, celular.Id);

        Assert.Equal((TipoError.Conflicto, codigo), (error!.Tipo, error.Codigo));
        Assert.False(Assert.Single(_celulares.Fotos).EstaEliminada);
        AssertNoSeToco(celular);
    }

    [Fact]
    public async Task Se_le_puede_cargar_el_costo()
    {
        var celular = ReservadoPorPedido();

        var costo = await new CambiarCostoCompraHandler(_celulares, _auditoria, _local, _usuario, _reloj, OperacionesEnMemoria.Nuevas(), PagosDePrueba.Nuevos())
            .HandleAsync(new CambiarCostoCompraCommand(celular.Id, 300_000m), default);
        var gasto = await new AgregarGastoHandler(_celulares, _auditoria, _local, _usuario, _reloj, OperacionesEnMemoria.Nuevas(), PagosDePrueba.Nuevos())
            .HandleAsync(new AgregarGastoCommand(celular.Id, "Batería", 20_000m), default);

        Assert.True(costo.EsExitoso);
        Assert.Equal((320_000m, true), (gasto.Valor!.CostoTotal, gasto.Valor.Editables));
        var quitado = await new EliminarGastoHandler(_celulares, _auditoria, _local, _usuario, _reloj, PagosDePrueba.Nuevos())
            .HandleAsync(celular.Id, Assert.Single(_celulares.Gastos).Id, default);
        Assert.True(quitado.EsExitoso);
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)Pedido), (celular.Estado, celular.ReservadoPorPedidoId));
    }

    [Fact]
    public async Task La_ficha_dice_que_pedido_lo_reservo_y_la_venta_de_que_pedido_salio()
    {
        var reservado = ReservadoPorPedido();
        var vendido = VendidoPorPedido(Pedido);

        var fichaReservado = await FichaAsync(reservado.Id);
        Assert.Equal(1, _celulares.ConsultasDeNumeros);
        var fichaVendido = await FichaAsync(vendido.Id);

        var pedido = new PedidoDelCelularDto(Pedido, "PED-000012");
        Assert.Equal((pedido, (ReservaDto?)null, (VentaDto?)null), (fichaReservado.ReservadoPorPedido, fichaReservado.ReservaActiva, fichaReservado.Venta));
        Assert.Empty(fichaReservado.EstadosDisponibles);
        Assert.Equal(((PedidoDelCelularDto?)null, pedido), (fichaVendido.ReservadoPorPedido, fichaVendido.Venta!.Pedido));
        Assert.Equal(2, _celulares.ConsultasDeNumeros);
    }

    [Fact]
    public async Task Una_reserva_con_sena_no_trae_pedido_y_se_vende_como_siempre()
    {
        var celular = Disponible();

        var reservado = await ReservarAsync(celular.Id);
        var ficha = await FichaAsync(celular.Id);
        var vendido = await VenderAsync(celular.Id);

        Assert.NotNull(reservado.Valor!.ReservaActiva);
        Assert.Null(reservado.Valor.ReservadoPorPedido);
        Assert.Null(ficha.ReservadoPorPedido);
        Assert.Equal((EstadosDeCelular.Vendido, 90_000m, 360_000m), (vendido.Valor!.Estado, vendido.Valor.Venta!.SenaAplicada, vendido.Valor.Venta.Saldo));
        Assert.Null(vendido.Valor.Venta.Pedido);
    }

    [Fact]
    public async Task La_lista_de_ventas_pide_los_numeros_una_sola_vez_y_las_hechas_a_mano_van_sin_pedido()
    {
        var otroPedido = Guid.NewGuid();
        _celulares.NumerosDePedido[otroPedido] = "PED-000013";
        var (primero, segundo, tercero) = (VendidoPorPedido(Pedido), VendidoPorPedido(otroPedido), VendidoPorPedido(otroPedido));
        var aMano = Disponible();
        await VenderAsync(aMano.Id);
        var consultasAntes = _celulares.ConsultasDeNumeros;

        var lista = await new ListarVentasHandler(_celulares, _usuario).HandleAsync(
            new ListarVentasQuery(null, null, new PageRequest()), default);

        Assert.Equal(1, _celulares.ConsultasDeNumeros - consultasAntes);
        var pedidos = lista.Valor!.Items.ToDictionary(v => v.CelularId, v => v.Pedido);
        Assert.Equal(4, pedidos.Count);
        Assert.Equal(new PedidoDelCelularDto(Pedido, "PED-000012"), pedidos[primero.Id]);
        Assert.Equal(new PedidoDelCelularDto(otroPedido, "PED-000013"), pedidos[segundo.Id]);
        Assert.Equal(pedidos[segundo.Id], pedidos[tercero.Id]);
        Assert.Null(pedidos[aMano.Id]);
    }
}
