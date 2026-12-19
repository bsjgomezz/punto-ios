using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Clientes;

namespace PuntoIOS.UnitTests.Finanzas;

public class RegistradorDeMovimientosDeDineroTests
{
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly DateTimeOffset Ahora = new(2026, 12, 18, 15, 0, 0, TimeSpan.Zero);
    private readonly FinanzasRepoEnMemoria _repo = new(LocalId);

    private RegistradorDeMovimientosDeDinero Registrador() => new(_repo, new LocalFijo(LocalId));

    private Task<Error?> IngresoAsync(string metodo, decimal monto, Guid origenId, string origen = OrigenesDeMovimientoDeDinero.Mostrador) =>
        Registrador().RegistrarIngresoPorMetodoPagoAsync(
            metodo, monto, CategoriasDeMovimientoDeDinero.VentaMostrador, origen, origenId, "Venta", null, Ahora, default);

    [Theory]
    [InlineData(MetodosDePago.Efectivo, CuentasDeDineroPorDefecto.Efectivo)]
    [InlineData(MetodosDePago.TransferenciaBancaria, CuentasDeDineroPorDefecto.Banco)]
    [InlineData(MetodosDePago.TarjetaDebito, CuentasDeDineroPorDefecto.Banco)]
    [InlineData(MetodosDePago.TarjetaCredito, CuentasDeDineroPorDefecto.Banco)]
    [InlineData(MetodosDePago.MercadoPago, CuentasDeDineroPorDefecto.MercadoPago)]
    public async Task El_ingreso_va_a_la_cuenta_del_metodo(string metodo, string cuenta)
    {
        Assert.Null(await IngresoAsync(metodo, 1234.56m, Guid.NewGuid()));

        var movimiento = Assert.Single(_repo.Movimientos);
        Assert.Equal(_repo.Cuenta(cuenta).Id, movimiento.CuentaId);
        Assert.Equal(TiposDeMovimientoDeDinero.Ingreso, movimiento.Tipo);
        Assert.Equal(1234.56m, movimiento.Monto);
        Assert.Equal(LocalId, movimiento.LocalId);
    }

    [Fact]
    public async Task Registrar_dos_veces_el_mismo_cobro_no_duplica_ni_falla()
    {
        var ventaId = Guid.NewGuid();
        Assert.Null(await IngresoAsync(MetodosDePago.Efectivo, 500m, ventaId));
        Assert.Null(await IngresoAsync(MetodosDePago.Efectivo, 500m, ventaId));
        // Aunque cambie el método (otro intento del mismo cobro): la clave es origen + id + tipo.
        Assert.Null(await IngresoAsync(MetodosDePago.MercadoPago, 500m, ventaId));

        Assert.Single(_repo.Movimientos);
    }

    [Fact]
    public async Task Monto_cero_no_escribe_nada_y_negativo_o_con_mas_decimales_es_error()
    {
        Assert.Null(await IngresoAsync(MetodosDePago.Efectivo, 0m, Guid.NewGuid()));
        Assert.Empty(_repo.Movimientos);

        Assert.Equal("monto_invalido", (await IngresoAsync(MetodosDePago.Efectivo, -1m, Guid.NewGuid()))!.Codigo);
        Assert.Equal("monto_invalido", (await IngresoAsync(MetodosDePago.Efectivo, 1.005m, Guid.NewGuid()))!.Codigo);
        Assert.Empty(_repo.Movimientos);
    }

    [Fact]
    public async Task Metodo_sin_cuenta_en_el_mapa_es_conflicto()
    {
        var error = await IngresoAsync("cheque", 100m, Guid.NewGuid());

        Assert.Equal(TipoError.Conflicto, error!.Tipo);
        Assert.Equal("cuenta_no_configurada", error.Codigo);
        Assert.Empty(_repo.Movimientos);
    }

    [Fact]
    public async Task Revertir_usa_la_cuenta_monto_y_categoria_del_original_aunque_el_mapa_haya_cambiado()
    {
        var ventaId = Guid.NewGuid();
        await IngresoAsync(MetodosDePago.TarjetaDebito, 800m, ventaId);
        // El dueño cambió el mapa: débito ahora va a Mercado Pago. La anulación vuelve igual a Banco.
        _repo.Mapeos.Single(m => m.MetodoPago == MetodosDePago.TarjetaDebito).CambiarCuenta(_repo.Cuenta("mercado_pago").Id);

        var error = await Registrador().RevertirAsync(
            OrigenesDeMovimientoDeDinero.Mostrador, ventaId, TiposDeMovimientoDeDinero.Ingreso, "Anulación", null, Ahora, default,
            new ContrapartidaSinOriginal(MetodosDePago.TarjetaDebito, 800m, CategoriasDeMovimientoDeDinero.VentaMostrador));

        Assert.Null(error);
        var egreso = Assert.Single(_repo.Movimientos, m => m.Tipo == TiposDeMovimientoDeDinero.Egreso);
        Assert.Equal(_repo.Cuenta("banco").Id, egreso.CuentaId);
        Assert.Equal(800m, egreso.Monto);
        Assert.Equal(CategoriasDeMovimientoDeDinero.VentaMostrador, egreso.Categoria);
        Assert.Equal(ventaId, egreso.OrigenId);

        // Reintento de la anulación: no duplica.
        await Registrador().RevertirAsync(
            OrigenesDeMovimientoDeDinero.Mostrador, ventaId, TiposDeMovimientoDeDinero.Ingreso, "Anulación", null, Ahora, default);
        Assert.Equal(2, _repo.Movimientos.Count);
        Assert.Equal(0m, (await _repo.SaldosPorCuentaAsync(default))[_repo.Cuenta("banco").Id]);
    }

    [Fact]
    public async Task Revertir_sin_original_usa_la_contrapartida_o_no_hace_nada()
    {
        var sinOriginal = Guid.NewGuid();
        await Registrador().RevertirAsync(
            OrigenesDeMovimientoDeDinero.Compra, sinOriginal, TiposDeMovimientoDeDinero.Egreso, "Anulación compra", null, Ahora, default);
        Assert.Empty(_repo.Movimientos);

        await Registrador().RevertirAsync(
            OrigenesDeMovimientoDeDinero.Sena, sinOriginal, TiposDeMovimientoDeDinero.Ingreso, "Devolución de seña", null, Ahora, default,
            new ContrapartidaSinOriginal(MetodosDePago.Efectivo, 300m, CategoriasDeMovimientoDeDinero.SenaReserva));
        var egreso = Assert.Single(_repo.Movimientos);
        Assert.Equal(TiposDeMovimientoDeDinero.Egreso, egreso.Tipo);
        Assert.Equal(_repo.Cuenta("efectivo").Id, egreso.CuentaId);
    }

    [Fact]
    public async Task Egreso_en_cuenta_elegida_valida_que_exista_y_este_activa()
    {
        var compraId = Guid.NewGuid();
        var inexistente = await Registrador().RegistrarEgresoEnCuentaAsync(
            Guid.NewGuid(), 100m, CategoriasDeMovimientoDeDinero.Mercaderia, OrigenesDeMovimientoDeDinero.Compra, compraId, null, null,
            Ahora, default);
        Assert.Equal(TipoError.Validacion, inexistente!.Tipo);
        Assert.Equal("cuenta_inexistente", inexistente.Codigo);

        var inactiva = CuentaDeDinero.Crear(LocalId, "Caja vieja", "caja_vieja", false, activa: false);
        _repo.Cuentas.Add(inactiva);
        Assert.Equal("cuenta_inactiva", (await Registrador().RegistrarEgresoEnCuentaAsync(
            inactiva.Id, 100m, CategoriasDeMovimientoDeDinero.Mercaderia, OrigenesDeMovimientoDeDinero.Compra, compraId, null, null,
            Ahora, default))!.Codigo);

        Assert.Null(await Registrador().RegistrarEgresoEnCuentaAsync(
            _repo.Cuenta("banco").Id, 100m, CategoriasDeMovimientoDeDinero.Mercaderia, OrigenesDeMovimientoDeDinero.Compra, compraId,
            "Compra C-000001", null, Ahora, default));
        var egreso = Assert.Single(_repo.Movimientos);
        Assert.Equal(-100m, egreso.EfectoSobreSaldo);
        Assert.Equal(CategoriasDeMovimientoDeDinero.Mercaderia, egreso.Categoria);
    }
}
