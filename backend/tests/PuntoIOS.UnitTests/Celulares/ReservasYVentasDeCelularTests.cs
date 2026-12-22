using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.UnitTests.Celulares;

/// <summary>Fase 9 (dominio): reservar, extender, cancelar, vencer, decidir la seña y vender con y sin reserva.</summary>
public class ReservasYVentasDeCelularTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid ClienteId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private static CelularEnVenta Disponible() => CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);

    private static ReservaDeCelular Reservar(CelularEnVenta celular, decimal sena = 90_000m, int horas = 72) =>
        ReservaDeCelular.Crear(celular, ClienteId, sena, MetodosDePago.Efectivo, Ahora.AddHours(horas), " Pasa el sábado ", UsuarioId, Ahora);

    [Fact]
    public void Reservar_pasa_el_celular_a_reservado_y_copia_el_precio()
    {
        var celular = Disponible();

        var reserva = Reservar(celular);

        Assert.Equal(EstadosDeCelular.Reservado, celular.Estado);
        Assert.Equal((EstadosDeReserva.Activa, DestinosDeSena.Pendiente), (reserva.Estado, reserva.DestinoSena));
        Assert.Equal((450_000m, 90_000m, MetodosDePago.Efectivo), (reserva.PrecioAcordado, reserva.MontoSena, reserva.MetodoPagoSena));
        Assert.Equal((celular.Id, celular.LocalId, ClienteId), (reserva.CelularId, reserva.LocalId, reserva.ClienteId));
        Assert.Equal("Pasa el sábado", reserva.Nota);
        Assert.Equal(Ahora.AddHours(72), reserva.VenceEn);
        Assert.Equal(UsuarioId, reserva.CreadaPorUsuarioId);
        Assert.True(reserva.EstaActiva);
        Assert.False(celular.EsEditable);
    }

    [Theory]
    [InlineData(EstadosDeCelular.Borrador)]
    [InlineData(EstadosDeCelular.Oculto)]
    [InlineData(EstadosDeCelular.Archivado)]
    public void Solo_se_reserva_un_celular_disponible(string estado)
    {
        var celular = CelularEnVentaTests.EnEstado(estado);

        Assert.Throws<InvalidOperationException>(() => Reservar(celular));
        Assert.Equal(estado, celular.Estado);
    }

    [Fact]
    public void Un_celular_reservado_no_se_vuelve_a_reservar()
    {
        var celular = Disponible();
        Reservar(celular);

        Assert.Throws<InvalidOperationException>(() => Reservar(celular));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(450_000.01)]
    [InlineData(100.001)]
    public void La_sena_es_mayor_a_cero_y_no_supera_el_precio(decimal sena)
    {
        var celular = Disponible();

        Assert.Throws<ArgumentException>(() => Reservar(celular, sena));
        Assert.Equal(EstadosDeCelular.Disponible, celular.Estado);
    }

    [Fact]
    public void La_sena_puede_ser_el_precio_completo()
    {
        Assert.Equal(450_000m, Reservar(Disponible(), 450_000m).MontoSena);
    }

    [Fact]
    public void El_metodo_de_pago_tiene_que_existir()
    {
        Assert.Throws<ArgumentException>(() => ReservaDeCelular.Crear(
            Disponible(), ClienteId, 1000m, "cheque", Ahora.AddHours(1), null, null, Ahora));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(30 * 24 + 1)]
    public void El_vencimiento_es_futuro_y_como_mucho_a_30_dias(int horas)
    {
        Assert.Throws<ArgumentException>(() => Reservar(Disponible(), horas: horas));
    }

    [Fact]
    public void El_vencimiento_se_guarda_en_utc()
    {
        var reserva = ReservaDeCelular.Crear(
            Disponible(), ClienteId, 1000m, MetodosDePago.Efectivo, new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.FromHours(-3)), null, null, Ahora);

        Assert.Equal(TimeSpan.Zero, reserva.VenceEn.Offset);
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero), reserva.VenceEn);
        reserva.Extender(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.FromHours(-3)), Ahora);
        Assert.Equal(TimeSpan.Zero, reserva.VenceEn.Offset);
    }

    [Fact]
    public void Treinta_dias_justos_se_aceptan()
    {
        Assert.Equal(Ahora.AddDays(30), Reservar(Disponible(), horas: 30 * 24).VenceEn);
    }

    [Fact]
    public void La_nota_admite_hasta_500_caracteres()
    {
        Assert.Throws<ArgumentException>(() => ReservaDeCelular.Crear(
            Disponible(), ClienteId, 1000m, MetodosDePago.Efectivo, Ahora.AddHours(1), new string('x', 501), null, Ahora));
    }

    [Fact]
    public void Extender_cambia_el_vencimiento_dentro_de_los_30_dias_de_la_reserva()
    {
        var reserva = Reservar(Disponible());
        var luego = Ahora.AddDays(2);

        var anterior = reserva.Extender(Ahora.AddDays(10), luego);

        Assert.Equal(Ahora.AddHours(72), anterior);
        Assert.Equal(Ahora.AddDays(10), reserva.VenceEn);
        Assert.Throws<ArgumentException>(() => reserva.Extender(Ahora.AddDays(30).AddMinutes(1), luego));
        Assert.Throws<ArgumentException>(() => reserva.Extender(luego, luego));
    }

    [Fact]
    public void Cancelar_deja_el_celular_oculto_y_la_sena_por_decidir()
    {
        var celular = Disponible();
        var reserva = Reservar(celular);

        reserva.Cancelar(celular, "  Se arrepintió  ", UsuarioId, Ahora.AddHours(1));

        Assert.Equal(EstadosDeCelular.Oculto, celular.Estado);
        Assert.False(EstadosDeCelular.EsVisibleEnCatalogo(celular.Estado));
        Assert.Equal((EstadosDeReserva.Cancelada, DestinosDeSena.PorDecidir), (reserva.Estado, reserva.DestinoSena));
        Assert.Equal(("Se arrepintió", UsuarioId, Ahora.AddHours(1)), (reserva.MotivoCancelacion, reserva.CanceladaPorUsuarioId, reserva.CanceladaEn!.Value));
        Assert.Throws<InvalidOperationException>(() => reserva.Cancelar(celular, "Otra vez", null, Ahora));
        Assert.Throws<InvalidOperationException>(() => reserva.Extender(Ahora.AddDays(1), Ahora));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("no")]
    [InlineData("   ")]
    public void Cancelar_exige_un_motivo_de_3_a_200(string? motivo)
    {
        var celular = Disponible();
        var reserva = Reservar(celular);

        Assert.Throws<ArgumentException>(() => reserva.Cancelar(celular, motivo!, null, Ahora));
        Assert.True(reserva.EstaActiva);
        Assert.Equal(EstadosDeCelular.Reservado, celular.Estado);
    }

    [Fact]
    public void Vencer_solo_despues_del_vencimiento_y_deja_el_celular_oculto()
    {
        var celular = Disponible();
        var reserva = Reservar(celular, horas: 1);

        Assert.Throws<InvalidOperationException>(() => reserva.Vencer(celular, Ahora.AddHours(1)));
        Assert.False(reserva.Vencida(Ahora.AddHours(1)));
        reserva.Vencer(celular, Ahora.AddHours(1).AddSeconds(1));

        Assert.Equal(EstadosDeCelular.Oculto, celular.Estado);
        Assert.Equal((EstadosDeReserva.Vencida, DestinosDeSena.PorDecidir), (reserva.Estado, reserva.DestinoSena));
        Assert.NotNull(reserva.VencidaEn);
    }

    [Fact]
    public void Tras_una_venta_caida_conserva_los_datos_se_edita_y_se_vuelve_a_publicar()
    {
        var celular = Disponible();
        var (modelo, imei, precio) = (celular.Modelo, celular.Imei, celular.PrecioVenta);
        Reservar(celular).Cancelar(celular, "No viene", UsuarioId, Ahora);

        Assert.Equal((modelo, imei, precio), (celular.Modelo, celular.Imei, celular.PrecioVenta));
        Assert.True(celular.EsEditable);
        Assert.Throws<InvalidOperationException>(() => Reservar(celular)); // hasta que se vuelva a publicar

        celular.CambiarEstado(EstadosDeCelular.Disponible, 1);

        Assert.True(Reservar(celular).EstaActiva);
    }

    [Theory]
    [InlineData(DestinosDeSena.Devuelta)]
    [InlineData(DestinosDeSena.Retenida)]
    public void La_sena_se_decide_una_sola_vez(string destino)
    {
        var celular = Disponible();
        var reserva = Reservar(celular);
        Assert.Throws<InvalidOperationException>(() => reserva.DecidirSena(destino, UsuarioId, Ahora)); // sigue activa
        reserva.Cancelar(celular, "No viene", UsuarioId, Ahora);

        reserva.DecidirSena(destino, UsuarioId, Ahora.AddHours(2));

        Assert.Equal((destino, UsuarioId, Ahora.AddHours(2)), (reserva.DestinoSena, reserva.DecididaPorUsuarioId, reserva.DecididaEn!.Value));
        Assert.Throws<InvalidOperationException>(() => reserva.DecidirSena(DestinosDeSena.Devuelta, UsuarioId, Ahora));
    }

    [Theory]
    [InlineData(DestinosDeSena.Aplicada)]
    [InlineData(DestinosDeSena.PorDecidir)]
    [InlineData("perdida")]
    public void Solo_se_decide_devuelta_o_retenida(string destino)
    {
        var celular = Disponible();
        var reserva = Reservar(celular);
        reserva.Cancelar(celular, "No viene", null, Ahora);

        Assert.Throws<ArgumentException>(() => reserva.DecidirSena(destino, null, Ahora));
    }

    [Fact]
    public void Vender_con_reserva_aplica_la_sena_y_cobra_solo_el_saldo()
    {
        var celular = Disponible();
        var reserva = Reservar(celular);

        var venta = VentaDeCelular.Vender(
            celular, reserva, Guid.NewGuid(), 450_000m, MetodosDePago.TransferenciaBancaria, OpcionesDeGarantia.Dias30, 300_000m, UsuarioId, Ahora);

        Assert.Equal(EstadosDeCelular.Vendido, celular.Estado);
        Assert.Equal((EstadosDeReserva.Convertida, DestinosDeSena.Aplicada), (reserva.Estado, reserva.DestinoSena));
        Assert.Equal((450_000m, 90_000m, 360_000m), (venta.PrecioFinal, venta.SenaAplicada, venta.Saldo));
        Assert.Equal(ClienteId, venta.ClienteId); // siempre el de la reserva
        Assert.Equal(reserva.Id, venta.ReservaId);
        Assert.Equal(MetodosDePago.TransferenciaBancaria, venta.MetodoPagoSaldo);
        Assert.Equal((OpcionesDeGarantia.Dias30, 30, new DateOnly(2027, 1, 5)), (venta.Garantia, venta.GarantiaDias!.Value, venta.GarantiaVenceEn!.Value));
        Assert.Equal((300_000m, 150_000m), (venta.CostoTotalSnapshot!.Value, venta.GananciaSnapshot!.Value));
        Assert.False(EstadosDeCelular.EsVisibleEnCatalogo(celular.Estado));
    }

    [Fact]
    public void Venta_directa_sin_sena_ni_costo_a_consumidor_final()
    {
        var celular = Disponible();

        var venta = VentaDeCelular.Vender(
            celular, null, null, 440_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, null, null, Ahora);

        Assert.Equal((0m, 440_000m), (venta.SenaAplicada, venta.Saldo));
        Assert.Null(venta.ClienteId);
        Assert.Null(venta.ReservaId);
        Assert.Null(venta.GarantiaVenceEn);
        Assert.Null(venta.CostoTotalSnapshot);
        Assert.Null(venta.GananciaSnapshot);
        Assert.Equal(EstadosDeCelular.Vendido, celular.Estado);
    }

    [Fact]
    public void Sin_saldo_no_hace_falta_metodo_de_pago()
    {
        var celular = Disponible();
        var reserva = Reservar(celular, 450_000m);

        var venta = VentaDeCelular.Vender(celular, reserva, null, 450_000m, "cualquiera", OpcionesDeGarantia.Dias15, null, null, Ahora);

        Assert.Equal(0m, venta.Saldo);
        Assert.Null(venta.MetodoPagoSaldo);
    }

    [Fact]
    public void El_precio_final_no_puede_quedar_debajo_de_la_sena_y_con_saldo_pide_metodo()
    {
        var celular = Disponible();
        var reserva = Reservar(celular);

        Assert.Throws<ArgumentException>(() => VentaDeCelular.Vender(
            celular, reserva, null, 89_999m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, null, null, Ahora));
        Assert.Throws<ArgumentException>(() => VentaDeCelular.Vender(
            celular, reserva, null, 450_000m, null, OpcionesDeGarantia.SinGarantia, null, null, Ahora));
        Assert.Throws<ArgumentException>(() => VentaDeCelular.Vender(
            celular, reserva, null, 450_000m, MetodosDePago.Efectivo, "90_dias", null, null, Ahora));
        Assert.True(reserva.EstaActiva);
        Assert.Equal(EstadosDeCelular.Reservado, celular.Estado);
    }

    [Fact]
    public void No_se_vende_un_reservado_sin_su_reserva_ni_un_vendido_otra_vez()
    {
        var celular = Disponible();
        var reserva = Reservar(celular);

        Assert.Throws<InvalidOperationException>(() => VentaDeCelular.Vender(
            celular, null, null, 450_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, null, null, Ahora));
        VentaDeCelular.Vender(celular, reserva, null, 450_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, null, null, Ahora);
        Assert.Throws<InvalidOperationException>(() => VentaDeCelular.Vender(
            celular, null, null, 450_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, null, null, Ahora));
        Assert.Throws<InvalidOperationException>(() => VentaDeCelular.Vender(
            celular, reserva, null, 450_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, null, null, Ahora));
    }

    [Fact]
    public void Una_reserva_cancelada_no_se_vende_y_un_vendido_no_se_libera()
    {
        var celular = Disponible();
        var reserva = Reservar(celular);
        reserva.Cancelar(celular, "No viene", null, Ahora);

        // Aunque se vuelva a publicar, con la reserva cancelada no se puede convertir.
        celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        Assert.Throws<InvalidOperationException>(() => VentaDeCelular.Vender(
            celular, reserva, null, 450_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, null, null, Ahora));
        Assert.Equal(DestinosDeSena.PorDecidir, reserva.DestinoSena);
    }

    [Fact]
    public void Los_ajustes_del_local_van_de_0_a_100_y_de_1_a_720()
    {
        var local = new Local(Guid.NewGuid(), "Punto iOS");
        Assert.Equal((20, 72), (local.PorcentajeSenaReserva, local.HorasDeReserva));

        var cambios = local.CambiarAjustesDeReservas(30, 48);

        Assert.Equal((30, 48), (local.PorcentajeSenaReserva, local.HorasDeReserva));
        Assert.Equal(["porcentaje_sena", "horas_de_reserva"], cambios.Select(c => c.Campo));
        Assert.Empty(local.CambiarAjustesDeReservas(30, 48));
        Assert.Throws<ArgumentException>(() => local.CambiarAjustesDeReservas(101, 48));
        Assert.Throws<ArgumentException>(() => local.CambiarAjustesDeReservas(-1, 48));
        Assert.Throws<ArgumentException>(() => local.CambiarAjustesDeReservas(20, 0));
        Assert.Throws<ArgumentException>(() => local.CambiarAjustesDeReservas(20, 721));
        Assert.Single(local.CambiarAjustesDeReservas(0, 48));
    }
}
