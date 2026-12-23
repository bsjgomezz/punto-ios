using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Gastos;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Finanzas;

public class GastosHandlersTests
{
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    // 18/12/2026 18:00 en Argentina.
    private static readonly DateTimeOffset Ahora = new(2026, 12, 18, 21, 0, 0, TimeSpan.Zero);
    private readonly FinanzasRepoEnMemoria _finanzas = new(LocalId);
    private readonly RelojFijo _reloj = new(Ahora);

    private RegistradorDeMovimientosDeDinero Registrador() => new(_finanzas, new LocalFijo(LocalId));

    private RegistrarGastoHandler Gasto() => new(Operaciones.OperacionesEnMemoria.Nuevas(), _finanzas, Registrador(), new UsuarioFijo(UsuarioId), _reloj);

    private RegistrarRetiroHandler Retiro() => new(Operaciones.OperacionesEnMemoria.Nuevas(), _finanzas, Registrador(), new UsuarioFijo(UsuarioId), _reloj);

    private AnularEgresoManualHandler Anular() => new(_finanzas, Registrador(), new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private RegistrarTransferenciaHandler Transferir() => new(Operaciones.OperacionesEnMemoria.Nuevas(), _finanzas, Registrador(), new UsuarioFijo(UsuarioId), _reloj);

    private Guid Efectivo => _finanzas.Cuenta(CuentasDeDineroPorDefecto.Efectivo).Id;

    private Guid Banco => _finanzas.Cuenta(CuentasDeDineroPorDefecto.Banco).Id;

    [Fact]
    public async Task Gasto_valido_es_un_egreso_con_origen_gasto_y_su_categoria()
    {
        var resultado = await Gasto().HandleAsync(
            new RegistrarGastoCommand(new DateOnly(2026, 12, 10), Banco, CategoriasDeGasto.Alquiler, 150_000m, "Diciembre"), default);

        var gasto = resultado.Valor!;
        var egreso = Assert.Single(_finanzas.Movimientos);
        Assert.Equal(
            (OrigenesDeMovimientoDeDinero.Gasto, TiposDeMovimientoDeDinero.Egreso, CategoriasDeGasto.Alquiler, 150_000m, Banco, "Diciembre"),
            (egreso.Origen, egreso.Tipo, egreso.Categoria, egreso.Monto, egreso.CuentaId, egreso.Descripcion));
        Assert.Equal(gasto.Id, egreso.OrigenId);
        // Día anterior: las 12:00 de Argentina de ese día; registrado ahora.
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 15, 0, 0, TimeSpan.Zero), egreso.Fecha);
        Assert.Equal(Ahora, egreso.CreadoEn);
        Assert.Equal(UsuarioId, egreso.UsuarioId);
        Assert.False(gasto.Anulado);
    }

    [Theory]
    [InlineData(null, "Alquiler", 10, null, 0, "cuenta_obligatoria")]
    [InlineData("banco", "Retiro por gasto personal", 10, null, 0, "categoria_invalida")]
    [InlineData("banco", "alquiler", 10, null, 0, "categoria_invalida")]
    [InlineData("banco", "Alquiler", 0, null, 0, "monto_invalido")]
    [InlineData("banco", "Alquiler", -5, null, 0, "monto_invalido")]
    [InlineData("banco", "Alquiler", 10.001, null, 0, "monto_invalido")]
    [InlineData("banco", "Alquiler", 100000000, null, 0, "monto_invalido")]
    [InlineData("banco", "Alquiler", 10, 301, 0, "nota_invalida")]
    [InlineData("banco", "Alquiler", 10, null, 1, "fecha_invalida")]
    public async Task Gasto_invalido_no_escribe_nada(
        string? cuenta, string categoria, decimal monto, int? largoNota, int diasAdelante, string codigo)
    {
        var hoy = new DateOnly(2026, 12, 18);
        var comando = new RegistrarGastoCommand(
            hoy.AddDays(diasAdelante),
            cuenta is null ? null : _finanzas.Cuenta(cuenta).Id,
            categoria,
            monto,
            largoNota is { } n ? new string('x', n) : null);

        Assert.Equal(codigo, (await Gasto().HandleAsync(comando, default)).Error!.Codigo);
        Assert.Empty(_finanzas.Movimientos);
    }

    [Fact]
    public async Task Gasto_en_cuenta_inexistente_o_inactiva()
    {
        Assert.Equal(
            "cuenta_inexistente",
            (await Gasto().HandleAsync(new RegistrarGastoCommand(null, Guid.NewGuid(), CategoriasDeGasto.Otros, 10m, null), default)).Error!.Codigo);
        var inactiva = CuentaDeDinero.Crear(LocalId, "Caja vieja", "vieja", false, activa: false);
        _finanzas.Cuentas.Add(inactiva);
        Assert.Equal(
            "cuenta_inactiva",
            (await Gasto().HandleAsync(new RegistrarGastoCommand(null, inactiva.Id, CategoriasDeGasto.Otros, 10m, null), default)).Error!.Codigo);
        Assert.Empty(_finanzas.Movimientos);
    }

    [Fact]
    public async Task Retiro_va_con_su_categoria_separada_y_se_anula_con_el_movimiento_contrario()
    {
        var retiro = (await Retiro().HandleAsync(new RegistrarRetiroCommand(null, Efectivo, 20_000m, null), default)).Valor!;
        Assert.Equal((CategoriasDeMovimientoDeDinero.RetiroPersonal, Ahora), (retiro.Categoria, retiro.Fecha));

        Assert.Equal(
            "motivo_obligatorio",
            (await Anular().HandleAsync(OrigenesDeMovimientoDeDinero.Retiro, new AnularEgresoManualCommand(retiro.Id, " "), default)).Error!.Codigo);
        Assert.Equal(
            "motivo_invalido",
            (await Anular().HandleAsync(OrigenesDeMovimientoDeDinero.Retiro, new AnularEgresoManualCommand(retiro.Id, "no"), default)).Error!.Codigo);
        // Un retiro no se anula como gasto.
        Assert.Equal(
            "gasto_inexistente",
            (await Anular().HandleAsync(OrigenesDeMovimientoDeDinero.Gasto, new AnularEgresoManualCommand(retiro.Id, "Error de carga"), default))
            .Error!.Codigo);

        var anulado = (await Anular().HandleAsync(
            OrigenesDeMovimientoDeDinero.Retiro, new AnularEgresoManualCommand(retiro.Id, "Error de carga"), default)).Valor!;
        Assert.Equal((true, "Error de carga"), (anulado.Anulado, anulado.MotivoAnulacion));
        Assert.Equal(
            "retiro_ya_anulado",
            (await Anular().HandleAsync(OrigenesDeMovimientoDeDinero.Retiro, new AnularEgresoManualCommand(retiro.Id, "Otra vez"), default))
            .Error!.Codigo);

        Assert.Equal(
            [(TiposDeMovimientoDeDinero.Egreso, 20_000m), (TiposDeMovimientoDeDinero.Ingreso, 20_000m)],
            _finanzas.Movimientos.Select(m => (m.Tipo, m.Monto)).ToList());
        Assert.All(_finanzas.Movimientos, m => Assert.Equal((Efectivo, CategoriasDeMovimientoDeDinero.RetiroPersonal), (m.CuentaId, m.Categoria)));
    }

    [Fact]
    public async Task Transferencia_es_un_par_egreso_ingreso_con_el_mismo_id()
    {
        var transferencia = (await Transferir().HandleAsync(
            new RegistrarTransferenciaCommand(Efectivo, Banco, 50_000m, "Depósito"), default)).Valor!;

        Assert.Equal(
            [(Efectivo, TiposDeMovimientoDeDinero.Egreso), (Banco, TiposDeMovimientoDeDinero.Ingreso)],
            _finanzas.Movimientos.Select(m => (m.CuentaId, m.Tipo)).ToList());
        Assert.All(_finanzas.Movimientos, m => Assert.Equal(
            (OrigenesDeMovimientoDeDinero.Transferencia, transferencia.Id, 50_000m, CategoriasDeMovimientoDeDinero.Transferencia),
            (m.Origen, m.OrigenId, m.Monto, m.Categoria)));
        Assert.Equal(("Efectivo", "Banco"), (transferencia.CuentaOrigenNombre, transferencia.CuentaDestinoNombre));
    }

    [Fact]
    public async Task Transferencia_invalida_no_escribe_nada()
    {
        Assert.Equal("cuenta_obligatoria", (await Transferir().HandleAsync(new RegistrarTransferenciaCommand(null, Banco, 1m, null), default)).Error!.Codigo);
        Assert.Equal("cuentas_iguales", (await Transferir().HandleAsync(new RegistrarTransferenciaCommand(Banco, Banco, 1m, null), default)).Error!.Codigo);
        Assert.Equal("monto_invalido", (await Transferir().HandleAsync(new RegistrarTransferenciaCommand(Efectivo, Banco, 0m, null), default)).Error!.Codigo);
        Assert.Equal(
            "cuenta_inexistente",
            (await Transferir().HandleAsync(new RegistrarTransferenciaCommand(Efectivo, Guid.NewGuid(), 1m, null), default)).Error!.Codigo);
        Assert.Equal(0, _finanzas.Guardados);
    }
}
