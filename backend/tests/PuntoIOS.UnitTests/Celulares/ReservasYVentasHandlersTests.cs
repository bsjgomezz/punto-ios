using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.CambiarEstado;
using PuntoIOS.Application.Features.Celulares.ConsultarCelulares;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Celulares.Ventas;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Finanzas;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Celulares;

/// <summary>
/// Fase 9 (casos de uso): ajustes, reservar, extender, cancelar, decidir la seña, vender, el vigilante de vencidas, los
/// listados y la ficha con la reserva y la venta.
/// </summary>
public class ReservasYVentasHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Vendedor = Guid.NewGuid();
    private static readonly Guid Tecnico = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Anulada = Guid.NewGuid();

    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly FinanzasRepoEnMemoria _finanzas = new(LocalId);
    private readonly DestinatariosEnMemoria _destinatarios = new DestinatariosEnMemoria()
        .Con(Vendedor, true, Permisos.CelularesVer, Permisos.CelularesVender)
        .Con(Tecnico, true, Permisos.CelularesVer)
        .Con(Guid.NewGuid(), false, Permisos.CelularesVender);

    private UsuarioConPermisos _usuario = new(
        Vendedor, Permisos.CelularesVer, Permisos.CelularesVender, Permisos.PreciosDefinir);

    public ReservasYVentasHandlersTests()
    {
        _celulares.Locales.Add(new Local(LocalId, "Punto iOS"));
        _celulares.Clientes[Ana] = new ClienteDeCelular(Ana, "Ana Pérez", "3498 111111", false);
        _celulares.Clientes[Anulada] = new ClienteDeCelular(Anulada, "Ana Vieja", "3498 111111", true);
    }

    private CelularEnVenta NuevoDisponible(decimal? costo = null)
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        if (costo is not null)
        {
            celular.CambiarCostoCompra(costo);
        }

        _celulares.Agregar(celular);
        return celular;
    }

    private void ConCostos() => _usuario = new(
        Vendedor, Permisos.CelularesVer, Permisos.CelularesVender, Permisos.CelularesVerCostos, Permisos.PreciosDefinir);

    private RegistradorDeMovimientosDeDinero Movimientos() => new(_finanzas, new LocalFijo(LocalId));

    private ReservarCelularHandler Reservar() =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), _usuario, _reloj, Movimientos());

    private VenderCelularHandler Vender() => new(_celulares, _auditoria, _usuario, _reloj, Movimientos());

    private CancelarReservaHandler Cancelar() => new(_celulares, _auditoria, _usuario, _reloj);

    private DecidirSenaHandler Decidir() => new(_celulares, _auditoria, _usuario, _reloj, Movimientos());

    private VencerReservasHandler Vencer() =>
        new(_celulares, _auditoria, new NotificadorDeReservas(_notificaciones, _destinatarios), _reloj);

    private async Task<CelularDto> ReservarAsync(
        Guid celularId, decimal sena = 90_000m, DateTimeOffset? venceEn = null, Guid? clienteId = null) =>
        (await Reservar().HandleAsync(
            new ReservarCelularCommand(celularId, clienteId ?? Ana, sena, MetodosDePago.Efectivo, venceEn, "Pasa el sábado"),
            default)).Valor!;

    [Fact]
    public async Task Reservar_usa_las_horas_de_los_ajustes_audita_y_devuelve_la_ficha_con_la_reserva()
    {
        var celular = NuevoDisponible();
        _celulares.Locales[0].CambiarAjustesDeReservas(20, 48);

        var resultado = await Reservar().HandleAsync(
            new ReservarCelularCommand(celular.Id, Ana, 90_000m, MetodosDePago.Efectivo, null, null), default);

        Assert.True(resultado.EsExitoso);
        var dto = resultado.Valor!;
        Assert.Equal(EstadosDeCelular.Reservado, dto.Estado);
        Assert.Empty(dto.EstadosDisponibles);
        var activa = dto.ReservaActiva!;
        Assert.Equal((Ahora.AddHours(48), 450_000m, 90_000m), (activa.VenceEn, activa.PrecioAcordado, activa.MontoSena));
        Assert.Equal(new ClienteDeCelularDto(Ana, "Ana Pérez", "3498 111111"), activa.Cliente);
        Assert.Equal(activa, Assert.Single(dto.Reservas));
        Assert.Null(dto.Venta);
        Assert.Equal(1, _celulares.Bloqueos);
        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal((EntidadesAuditadas.Celular, AccionesAuditadas.Reservado, Vendedor), (registro.Entidad, registro.Accion, registro.UsuarioId!.Value));
        Assert.Contains(new CambioDeCampo("monto_sena", null, "90000.00"), registro.Cambios);
        Assert.Contains(new CambioDeCampo("estado", EstadosDeCelular.Disponible, EstadosDeCelular.Reservado), registro.Cambios);
    }

    [Fact]
    public async Task Un_celular_ya_reservado_responde_celular_no_disponible()
    {
        var celular = NuevoDisponible();
        await ReservarAsync(celular.Id);

        var segunda = await Reservar().HandleAsync(
            new ReservarCelularCommand(celular.Id, Ana, 10_000m, MetodosDePago.Efectivo, null, null), default);

        Assert.Equal(ReservasYVentasErrores.CelularNoDisponible, segunda.Error!.Codigo);
        Assert.Single(_celulares.Reservas);
    }

    [Theory]
    [InlineData(null, 1000, "efectivo", 1, ReservasYVentasErrores.ClienteRequerido)]
    [InlineData("ana", 0, "efectivo", 1, ReservasYVentasErrores.SenaInvalida)]
    [InlineData("ana", 1000, "cheque", 1, ReservasYVentasErrores.SenaInvalida)]
    [InlineData("ana", 450001, "efectivo", 1, ReservasYVentasErrores.SenaInvalida)]
    [InlineData("ana", 1000, "efectivo", -1, ReservasYVentasErrores.VencimientoInvalido)]
    [InlineData("ana", 1000, "efectivo", 24 * 31, ReservasYVentasErrores.VencimientoInvalido)]
    [InlineData("anulada", 1000, "efectivo", 1, "ficha_anulada")]
    [InlineData("otra", 1000, "efectivo", 1, "cliente_inexistente")]
    public async Task Reservar_valida_cliente_sena_y_vencimiento(
        string? cliente, decimal sena, string metodo, int horas, string codigo)
    {
        var celular = NuevoDisponible();
        Guid? clienteId = cliente switch { "ana" => Ana, "anulada" => Anulada, "otra" => Guid.NewGuid(), _ => null };

        var resultado = await Reservar().HandleAsync(
            new ReservarCelularCommand(celular.Id, clienteId, sena, metodo, Ahora.AddHours(horas), null), default);

        Assert.Equal(codigo, resultado.Error!.Codigo);
        Assert.Equal(EstadosDeCelular.Disponible, celular.Estado);
        Assert.Empty(_celulares.Reservas);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Reservar_un_borrador_o_un_inexistente_falla()
    {
        var borrador = CelularEnVentaTests.Nuevo();
        _celulares.Agregar(borrador);

        var noDisponible = await Reservar().HandleAsync(
            new ReservarCelularCommand(borrador.Id, Ana, 1000m, MetodosDePago.Efectivo, null, null), default);
        var inexistente = await Reservar().HandleAsync(
            new ReservarCelularCommand(Guid.NewGuid(), Ana, 1000m, MetodosDePago.Efectivo, null, null), default);

        Assert.Equal(ReservasYVentasErrores.CelularNoDisponible, noDisponible.Error!.Codigo);
        Assert.Equal("celular_inexistente", inexistente.Error!.Codigo);
    }

    [Fact]
    public async Task Extender_cambia_el_vencimiento_y_queda_auditado()
    {
        var celular = NuevoDisponible();
        await ReservarAsync(celular.Id);
        var handler = new ExtenderReservaHandler(_celulares, _auditoria, _usuario, _reloj);

        var extendida = await handler.HandleAsync(new ExtenderReservaCommand(celular.Id, Ahora.AddDays(5)), default);
        var demasiado = await handler.HandleAsync(new ExtenderReservaCommand(celular.Id, Ahora.AddDays(31)), default);

        Assert.Equal(Ahora.AddDays(5), extendida.Valor!.ReservaActiva!.VenceEn);
        Assert.Equal(ReservasYVentasErrores.VencimientoInvalido, demasiado.Error!.Codigo);
        Assert.Equal(AccionesAuditadas.ReservaExtendida, _auditoria.Registros.Last().Accion);
        Assert.Contains(_celulares.Reservas[0].Id, _celulares.ReservasBloqueadas);
    }

    [Fact]
    public async Task Sin_reserva_activa_extender_y_cancelar_responden_reserva_no_activa()
    {
        var celular = NuevoDisponible();

        var extender = await new ExtenderReservaHandler(_celulares, _auditoria, _usuario, _reloj)
            .HandleAsync(new ExtenderReservaCommand(celular.Id, Ahora.AddDays(1)), default);
        var cancelar = await Cancelar().HandleAsync(new CancelarReservaCommand(celular.Id, "No viene"), default);

        Assert.Equal(ReservasYVentasErrores.ReservaNoActiva, extender.Error!.Codigo);
        Assert.Equal(ReservasYVentasErrores.ReservaNoActiva, cancelar.Error!.Codigo);
    }

    [Fact]
    public async Task Cancelar_deja_el_celular_oculto_y_la_sena_queda_por_decidir_una_sola_vez()
    {
        var celular = NuevoDisponible();
        await ReservarAsync(celular.Id);
        var reservaId = _celulares.Reservas[0].Id;

        var antesDeCancelar = await Decidir().HandleAsync(new DecidirSenaCommand(reservaId, DestinosDeSena.Retenida), default);
        var sinMotivo = await Cancelar().HandleAsync(new CancelarReservaCommand(celular.Id, " "), default);
        var corto = await Cancelar().HandleAsync(new CancelarReservaCommand(celular.Id, "no"), default);
        var cancelada = await Cancelar().HandleAsync(new CancelarReservaCommand(celular.Id, "Se arrepintió"), default);

        Assert.Equal(ReservasYVentasErrores.ReservaActiva, antesDeCancelar.Error!.Codigo);
        Assert.Equal(ReservasYVentasErrores.MotivoRequerido, sinMotivo.Error!.Codigo);
        Assert.Equal(ReservasYVentasErrores.MotivoInvalido, corto.Error!.Codigo);
        Assert.Equal(EstadosDeCelular.Oculto, cancelada.Valor!.Estado);
        Assert.Contains(EstadosDeCelular.Disponible, cancelada.Valor.EstadosDisponibles);
        Assert.Null(cancelada.Valor.ReservaActiva);
        var historial = Assert.Single(cancelada.Valor.Reservas);
        Assert.Equal((EstadosDeReserva.Cancelada, DestinosDeSena.PorDecidir, "Se arrepintió"), (historial.Estado, historial.DestinoSena, historial.MotivoCancelacion));
        Assert.Equal(AccionesAuditadas.ReservaCancelada, _auditoria.Registros.Last().Accion);
        Assert.Contains(
            new CambioDeCampo("estado", EstadosDeCelular.Reservado, EstadosDeCelular.Oculto), _auditoria.Registros.Last().Cambios);

        var invalido = await Decidir().HandleAsync(new DecidirSenaCommand(reservaId, "aplicada"), default);
        var devuelta = await Decidir().HandleAsync(new DecidirSenaCommand(reservaId, DestinosDeSena.Devuelta), default);
        var otraVez = await Decidir().HandleAsync(new DecidirSenaCommand(reservaId, DestinosDeSena.Retenida), default);
        var inexistente = await Decidir().HandleAsync(new DecidirSenaCommand(Guid.NewGuid(), DestinosDeSena.Retenida), default);

        Assert.Equal(ReservasYVentasErrores.DestinoInvalido, invalido.Error!.Codigo);
        Assert.Equal(DestinosDeSena.Devuelta, devuelta.Valor!.DestinoSena);
        Assert.Equal("Ana Pérez", devuelta.Valor.Cliente.Nombre);
        Assert.Equal(ReservasYVentasErrores.SenaYaDecidida, otraVez.Error!.Codigo);
        Assert.Equal(ReservasYVentasErrores.ReservaInexistente, inexistente.Error!.Codigo);
        var decision = _auditoria.Registros.Last();
        Assert.Equal((AccionesAuditadas.SenaDevuelta, celular.Id), (decision.Accion, decision.EntidadId));
        Assert.Contains(new CambioDeCampo("destino_sena", DestinosDeSena.PorDecidir, DestinosDeSena.Devuelta), decision.Cambios);
    }

    [Fact]
    public async Task Vender_con_reserva_convierte_la_reserva_aplica_la_sena_y_copia_el_costo()
    {
        var celular = NuevoDisponible(costo: 300_000m);
        _celulares.AgregarGasto(celular.RegistrarGasto("Batería", 20_000m, null, Ahora));
        await ReservarAsync(celular.Id);
        ConCostos();

        var resultado = await Vender().HandleAsync(
            new VenderCelularCommand(celular.Id, Guid.NewGuid(), null, MetodosDePago.TarjetaDebito, OpcionesDeGarantia.Dias60), default);

        Assert.True(resultado.EsExitoso);
        var venta = resultado.Valor!.Venta!;
        Assert.Equal(EstadosDeCelular.Vendido, resultado.Valor.Estado);
        Assert.Equal((450_000m, 90_000m, 360_000m), (venta.PrecioFinal, venta.SenaAplicada, venta.Saldo));
        Assert.Equal(Ana, venta.Cliente!.Id); // el de la reserva, aunque pidan otro
        Assert.Equal((320_000m, 130_000m), (venta.CostoTotal!.Value, venta.Ganancia!.Value));
        Assert.Equal(new DateOnly(2027, 2, 4), venta.GarantiaVenceEn);
        Assert.Null(resultado.Valor.ReservaActiva);
        Assert.Equal(EstadosDeReserva.Convertida, resultado.Valor.Reservas[0].Estado);
        Assert.Equal(DestinosDeSena.Aplicada, resultado.Valor.Reservas[0].DestinoSena);
        var registro = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.Vendido, registro.Accion);
        Assert.Contains(new CambioDeCampo("saldo", null, "360000.00"), registro.Cambios);
        Assert.DoesNotContain(registro.Cambios, c => c.Campo.Contains("costo", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sin_permiso_de_costos_la_venta_no_muestra_costo_ni_ganancia()
    {
        var celular = NuevoDisponible(costo: 300_000m);

        var resultado = await Vender().HandleAsync(
            new VenderCelularCommand(celular.Id, null, 400_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia), default);

        var venta = resultado.Valor!.Venta!;
        Assert.Null(venta.Cliente);
        Assert.Equal((400_000m, 0m, 400_000m), (venta.PrecioFinal, venta.SenaAplicada, venta.Saldo));
        Assert.Null(venta.CostoTotal);
        Assert.Null(venta.Ganancia);
        Assert.Null(venta.GarantiaVenceEn);
        Assert.Equal(100_000m, _celulares.Ventas[0].GananciaSnapshot); // guardada igual
    }

    [Fact]
    public async Task Vender_valida_precio_sena_metodo_garantia_y_cliente()
    {
        var celular = NuevoDisponible();
        await ReservarAsync(celular.Id);

        async Task<string?> CodigoAsync(decimal? precio, string? metodo, string? garantia, Guid? cliente = null) =>
            (await Vender().HandleAsync(new VenderCelularCommand(celular.Id, cliente, precio, metodo, garantia), default)).Error?.Codigo;

        Assert.Equal(ReservasYVentasErrores.GarantiaInvalida, await CodigoAsync(null, MetodosDePago.Efectivo, null));
        Assert.Equal(ReservasYVentasErrores.PrecioInvalido, await CodigoAsync(0m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia));
        Assert.Equal(ReservasYVentasErrores.PrecioMenorQueSena, await CodigoAsync(80_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia));
        Assert.Equal(ReservasYVentasErrores.MetodoPagoRequerido, await CodigoAsync(null, null, OpcionesDeGarantia.SinGarantia));
        Assert.Equal(ReservasYVentasErrores.MetodoPagoRequerido, await CodigoAsync(null, "cheque", OpcionesDeGarantia.SinGarantia));
        Assert.Equal(EstadosDeCelular.Reservado, celular.Estado);
        Assert.Empty(_celulares.Ventas);

        var directo = NuevoDisponible();
        var anulada = await Vender().HandleAsync(
            new VenderCelularCommand(directo.Id, Anulada, null, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia), default);
        var inexistente = await Vender().HandleAsync(
            new VenderCelularCommand(directo.Id, Guid.NewGuid(), null, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia), default);
        Assert.Equal("ficha_anulada", anulada.Error!.Codigo);
        Assert.Equal("cliente_inexistente", inexistente.Error!.Codigo);

        // Precio igual a la seña: saldo cero y no hace falta método.
        var sinSaldo = await Vender().HandleAsync(
            new VenderCelularCommand(celular.Id, null, 90_000m, null, OpcionesDeGarantia.Dias15), default);
        Assert.Equal(0m, sinSaldo.Valor!.Venta!.Saldo);
        Assert.Null(sinSaldo.Valor.Venta.MetodoPagoSaldo);
    }

    [Theory]
    [InlineData(EstadosDeCelular.Borrador)]
    [InlineData(EstadosDeCelular.Oculto)]
    [InlineData(EstadosDeCelular.Archivado)]
    public async Task Solo_se_vende_un_disponible_o_un_reservado(string estado)
    {
        var celular = CelularEnVentaTests.EnEstado(estado);
        _celulares.Agregar(celular);

        var resultado = await Vender().HandleAsync(
            new VenderCelularCommand(celular.Id, null, null, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia), default);

        Assert.Equal(ReservasYVentasErrores.CelularNoDisponible, resultado.Error!.Codigo);
    }

    [Fact]
    public async Task Un_vendido_no_se_vuelve_a_vender_ni_a_reservar()
    {
        var celular = NuevoDisponible();
        await Vender().HandleAsync(
            new VenderCelularCommand(celular.Id, null, null, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia), default);

        var otraVenta = await Vender().HandleAsync(
            new VenderCelularCommand(celular.Id, null, null, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia), default);
        var reserva = await Reservar().HandleAsync(
            new ReservarCelularCommand(celular.Id, Ana, 1000m, MetodosDePago.Efectivo, null, null), default);

        Assert.Equal(ReservasYVentasErrores.CelularNoDisponible, otraVenta.Error!.Codigo);
        Assert.Equal(ReservasYVentasErrores.CelularNoDisponible, reserva.Error!.Codigo);
        Assert.Single(_celulares.Ventas);
    }

    [Fact]
    public async Task El_vigilante_vence_solo_las_activas_vencidas_y_avisa_a_quienes_venden()
    {
        var vencida = NuevoDisponible();
        var vigente = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible, CelularEnVentaTests.OtroImei);
        _celulares.Agregar(vigente);
        var vendida = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible, "356938035643817");
        _celulares.Agregar(vendida);
        await ReservarAsync(vencida.Id, venceEn: Ahora.AddHours(1));
        await ReservarAsync(vigente.Id, venceEn: Ahora.AddHours(5));
        await ReservarAsync(vendida.Id, venceEn: Ahora.AddHours(1));
        await Vender().HandleAsync(
            new VenderCelularCommand(vendida.Id, null, null, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia), default);
        _reloj.Ahora = Ahora.AddHours(2);

        var cantidad = await Vencer().HandleAsync(default);

        Assert.Equal(1, cantidad);
        Assert.Equal(EstadosDeCelular.Oculto, vencida.Estado);
        Assert.Equal(EstadosDeCelular.Reservado, vigente.Estado);
        Assert.Equal(EstadosDeCelular.Vendido, vendida.Estado);
        var reserva = _celulares.Reservas.Single(r => r.CelularId == vencida.Id);
        Assert.Equal((EstadosDeReserva.Vencida, DestinosDeSena.PorDecidir), (reserva.Estado, reserva.DestinoSena));
        Assert.Contains(reserva.Id, _celulares.ReservasBloqueadas);
        var registro = _auditoria.Registros.Last();
        Assert.Equal((AccionesAuditadas.ReservaVencida, (Guid?)null), (registro.Accion, registro.UsuarioId));
        Assert.Contains(new CambioDeCampo("estado", EstadosDeCelular.Reservado, EstadosDeCelular.Oculto), registro.Cambios);
        Assert.Equal([Vendedor], _notificaciones.Para(TiposDeNotificacion.ReservaVencida));
        var aviso = _notificaciones.Notificaciones.Single();
        Assert.Equal(
            (
                "Reserva vencida",
                "Venció la reserva del iPhone 13 128 GB de Ana Pérez: decidí qué hacer con la seña. El celular quedó fuera de la tienda",
                $"/celulares/{vencida.Id}"),
            (aviso.Titulo, aviso.Texto, aviso.Enlace));
        Assert.Equal(vencida.Id, aviso.EntidadId);

        // Una segunda corrida no encuentra nada más.
        Assert.Equal(0, await Vencer().HandleAsync(default));
    }

    [Fact]
    public async Task La_ficha_y_la_lista_marcan_solo_los_ocultos_por_una_venta_caida()
    {
        var caido = CelularEnVentaTests.EnEstado(EstadosDeCelular.Oculto);
        var oculto = CelularEnVentaTests.EnEstado(EstadosDeCelular.Oculto, CelularEnVentaTests.OtroImei);
        _celulares.Agregar(caido);
        _celulares.Agregar(oculto);
        _celulares.ConVentaCaida.Add(caido.Id);

        var lista = (await new ListarCelularesHandler(_celulares, _usuario).HandleAsync(null, null, null, new PageRequest(), default)).Valor!;
        var ficha = new ObtenerCelularHandler(_celulares, _usuario);

        Assert.Equal([caido.Id], lista.Items.Where(c => c.VentaCaida).Select(c => c.Id));
        Assert.True((await ficha.HandleAsync(caido.Id, default)).Valor!.VentaCaida);
        Assert.False((await ficha.HandleAsync(oculto.Id, default)).Valor!.VentaCaida);
    }

    [Fact]
    public async Task Si_la_extendieron_antes_de_que_el_vigilante_la_bloquee_no_la_vence()
    {
        var celular = NuevoDisponible();
        await ReservarAsync(celular.Id, venceEn: Ahora.AddHours(1));
        var reserva = _celulares.Reservas[0];
        _reloj.Ahora = Ahora.AddHours(2);
        reserva.Extender(Ahora.AddHours(10), Ahora.AddHours(2)); // como si se hubiera extendido entre la lista y el bloqueo

        var cantidad = await Vencer().HandleAsync(default);

        Assert.Equal(0, cantidad);
        Assert.True(reserva.EstaActiva);
    }

    [Fact]
    public async Task El_cambio_de_estado_manual_pide_usar_la_reserva_o_la_venta()
    {
        var reservado = NuevoDisponible();
        await ReservarAsync(reservado.Id);
        var vendido = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible, CelularEnVentaTests.OtroImei);
        _celulares.Agregar(vendido);
        await Vender().HandleAsync(
            new VenderCelularCommand(vendido.Id, null, null, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia), default);
        var disponible = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible, "356938035643817");
        _celulares.Agregar(disponible);
        var handler = new CambiarEstadoCelularHandler(_celulares, _auditoria, new LocalFijo(LocalId), _usuario, _reloj);

        async Task<string?> CodigoAsync(Guid id, string estado) =>
            (await handler.HandleAsync(new CambiarEstadoCelularCommand(id, estado), default)).Error?.Codigo;

        Assert.Equal(ReservasYVentasErrores.UsarReserva, await CodigoAsync(reservado.Id, EstadosDeCelular.Disponible));
        Assert.Equal(ReservasYVentasErrores.UsarReserva, await CodigoAsync(reservado.Id, EstadosDeCelular.Oculto));
        Assert.Equal(ReservasYVentasErrores.UsarVenta, await CodigoAsync(reservado.Id, EstadosDeCelular.Vendido));
        Assert.Equal(ReservasYVentasErrores.UsarVenta, await CodigoAsync(vendido.Id, EstadosDeCelular.Archivado));
        Assert.Equal(ReservasYVentasErrores.UsarReserva, await CodigoAsync(disponible.Id, EstadosDeCelular.Reservado));
        Assert.Equal(ReservasYVentasErrores.UsarVenta, await CodigoAsync(disponible.Id, EstadosDeCelular.Vendido));
    }

    [Fact]
    public async Task Los_ajustes_se_leen_y_cambian_con_validacion_por_campo()
    {
        var obtener = new ObtenerAjustesDeReservasHandler(_celulares, new LocalFijo(LocalId));
        var cambiar = new CambiarAjustesDeReservasHandler(_celulares, _auditoria, new LocalFijo(LocalId), _usuario, _reloj);

        Assert.Equal(new AjustesDeReservasDto(20, 72), (await obtener.HandleAsync(default)).Valor);
        Assert.Equal(
            ReservasYVentasErrores.PorcentajeSenaInvalido,
            (await cambiar.HandleAsync(new CambiarAjustesDeReservasCommand(101, 72), default)).Error!.Codigo);
        Assert.Equal(
            ReservasYVentasErrores.PorcentajeSenaInvalido,
            (await cambiar.HandleAsync(new CambiarAjustesDeReservasCommand(null, 72), default)).Error!.Codigo);
        Assert.Equal(
            ReservasYVentasErrores.HorasDeReservaInvalidas,
            (await cambiar.HandleAsync(new CambiarAjustesDeReservasCommand(20, 721), default)).Error!.Codigo);
        var ambos = (await cambiar.HandleAsync(new CambiarAjustesDeReservasCommand(-1, 0), default)).Error!;
        Assert.Equal(ReservasYVentasErrores.PorcentajeSenaInvalido, ambos.Codigo);
        var errores = Assert.IsType<Dictionary<string, string[]>>(ambos.Datos!["errors"]);
        Assert.Equal(["porcentajeSena", "horasDeReserva"], errores.Keys);
        Assert.Empty(_auditoria.Registros);

        var cambiado = await cambiar.HandleAsync(new CambiarAjustesDeReservasCommand(25, 24), default);

        Assert.Equal(new AjustesDeReservasDto(25, 24), cambiado.Valor);
        Assert.Equal(new AjustesDeReservasDto(25, 24), (await obtener.HandleAsync(default)).Valor);
        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal((EntidadesAuditadas.Local, LocalId, AccionesAuditadas.Editado), (registro.Entidad, registro.EntidadId, registro.Accion));
    }

    [Fact]
    public async Task Listados_de_reservas_y_ventas()
    {
        var primero = NuevoDisponible(costo: 100_000m);
        var segundo = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible, CelularEnVentaTests.OtroImei);
        _celulares.Agregar(segundo);
        var tercero = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible, "356938035643817");
        _celulares.Agregar(tercero);
        await ReservarAsync(primero.Id, venceEn: Ahora.AddHours(10));
        await ReservarAsync(segundo.Id, venceEn: Ahora.AddHours(2));
        await ReservarAsync(tercero.Id);
        await Cancelar().HandleAsync(new CancelarReservaCommand(tercero.Id, "No viene"), default);
        await Vender().HandleAsync(
            new VenderCelularCommand(primero.Id, null, null, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia), default);
        var listar = new ListarReservasHandler(_celulares);

        var activas = (await listar.HandleAsync(null, new PageRequest(), default)).Valor!;
        var porDecidir = (await listar.HandleAsync(FiltrosDeReservas.PorDecidir, new PageRequest(), default)).Valor!;
        var todas = (await listar.HandleAsync(FiltrosDeReservas.Todas, new PageRequest(), default)).Valor!;
        var invalido = await listar.HandleAsync("vencidas", new PageRequest(), default);

        var fila = Assert.Single(activas.Items);
        Assert.Equal((segundo.Id, "iPhone 13", "128 GB", "Azul"), (fila.CelularId, fila.Modelo, fila.Almacenamiento, fila.Color));
        Assert.Equal("Ana Pérez", fila.Cliente.Nombre);
        Assert.Equal(tercero.Id, Assert.Single(porDecidir.Items).CelularId);
        Assert.Equal(3, todas.TotalCount);
        Assert.Equal(ReservasYVentasErrores.EstadoInvalido, invalido.Error!.Codigo);

        var ventas = new ListarVentasHandler(_celulares, _usuario);
        var sinCostos = Assert.Single((await ventas.HandleAsync(new ListarVentasQuery(null, null, new PageRequest()), default)).Valor!.Items);
        Assert.Equal((primero.Id, 90_000m, 360_000m), (sinCostos.CelularId, sinCostos.SenaAplicada, sinCostos.Saldo));
        Assert.Null(sinCostos.Ganancia);
        Assert.Equal("Ana Pérez", sinCostos.Cliente!.Nombre);
        ConCostos();
        var hoy = DateOnly.FromDateTime(Ahora.UtcDateTime);
        var conCostos = Assert.Single((await new ListarVentasHandler(_celulares, _usuario)
            .HandleAsync(new ListarVentasQuery(hoy, hoy, new PageRequest()), default)).Valor!.Items);
        Assert.Equal((100_000m, 350_000m), (conCostos.CostoTotal!.Value, conCostos.Ganancia!.Value));
        Assert.Empty((await ventas.HandleAsync(new ListarVentasQuery(hoy.AddDays(1), null, new PageRequest()), default)).Valor!.Items);
        Assert.Equal(
            ReservasYVentasErrores.RangoInvalido,
            (await ventas.HandleAsync(new ListarVentasQuery(hoy, hoy.AddDays(-1), new PageRequest()), default)).Error!.Codigo);
    }

    [Fact]
    public async Task La_ficha_lleva_las_ultimas_cinco_reservas_de_la_mas_nueva_a_la_mas_vieja()
    {
        var celular = NuevoDisponible();
        for (var i = 0; i < 6; i++)
        {
            _reloj.Ahora = Ahora.AddMinutes(i);
            await ReservarAsync(celular.Id);
            await Cancelar().HandleAsync(new CancelarReservaCommand(celular.Id, $"Motivo {i}"), default);
            celular.CambiarEstado(EstadosDeCelular.Disponible, 1); // volver a publicar
        }

        var ficha = (await new ObtenerCelularHandler(_celulares, _usuario).HandleAsync(celular.Id, default)).Valor!;

        Assert.Equal(5, ficha.Reservas.Count);
        Assert.Equal(["Motivo 5", "Motivo 4", "Motivo 3", "Motivo 2", "Motivo 1"], ficha.Reservas.Select(r => r.MotivoCancelacion));
        Assert.Null(ficha.ReservaActiva);
        Assert.Null(ficha.Venta);
    }
}
