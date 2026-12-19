using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Caja;
using PuntoIOS.Application.Features.Finanzas.Gastos;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Finanzas;

/// <summary>Cajas en memoria sobre el mismo libro que <see cref="FinanzasRepoEnMemoria"/>.</summary>
internal sealed class CajaRepoEnMemoria(FinanzasRepoEnMemoria finanzas) : ICajaRepositorio
{
    public readonly List<CajaDiaria> Cajas = [];

    public Task<CajaDiaria?> ObtenerAbiertaAsync(CancellationToken ct) => Task.FromResult(Cajas.FirstOrDefault(c => c.EstaAbierta));

    public Task<CajaDiaria?> ObtenerUltimaCerradaAsync(CancellationToken ct) =>
        Task.FromResult(Cajas.Where(c => !c.EstaAbierta).OrderByDescending(c => c.CerradaEn).FirstOrDefault());

    public Task<bool> IntentarAbrirAsync(CajaDiaria caja, CancellationToken ct)
    {
        if (Cajas.Any(c => c.EstaAbierta))
        {
            return Task.FromResult(false);
        }

        Cajas.Add(caja);
        finanzas.CajaAbierta = (caja.Id, caja.CuentaId);
        return Task.FromResult(true);
    }

    public Task BloquearAbiertaAsync(CancellationToken ct) => Task.CompletedTask;

    public async Task<TotalesDeCaja> TotalesAsync(Guid cajaId, CancellationToken ct) =>
        (await TotalesPorCajaAsync([cajaId], ct)).GetValueOrDefault(cajaId, TotalesDeCaja.Cero);

    public Task<IReadOnlyDictionary<Guid, TotalesDeCaja>> TotalesPorCajaAsync(IReadOnlyCollection<Guid> cajaIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, TotalesDeCaja>>(finanzas.Movimientos
            .Where(m => m.CajaId is { } id && cajaIds.Contains(id) && m.Origen != OrigenesDeMovimientoDeDinero.Cierre)
            .GroupBy(m => m.CajaId!.Value)
            .ToDictionary(
                g => g.Key,
                g => new TotalesDeCaja(
                    g.Where(m => m.Tipo == TiposDeMovimientoDeDinero.Ingreso).Sum(m => m.Monto),
                    g.Where(m => m.Tipo == TiposDeMovimientoDeDinero.Egreso).Sum(m => m.Monto))));

    public Task<(IReadOnlyList<MovimientoDeDinero> Items, int Total)> MovimientosAsync(Guid cajaId, int maximo, CancellationToken ct)
    {
        var items = finanzas.Movimientos.Where(m => m.CajaId == cajaId).OrderByDescending(m => m.Fecha).ToList();
        return Task.FromResult<(IReadOnlyList<MovimientoDeDinero>, int)>((items.Take(maximo).ToList(), items.Count));
    }

    public Task<PagedResult<CajaDiaria>> ListarAsync(PageRequest pagina, CancellationToken ct) =>
        Task.FromResult(new PagedResult<CajaDiaria>(Cajas.ToList(), pagina.Page, pagina.PageSize, Cajas.Count));
}

public class CajaYGastosHandlersTests
{
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    // 18/12/2026 18:00 en Argentina.
    private static readonly DateTimeOffset Ahora = new(2026, 12, 18, 21, 0, 0, TimeSpan.Zero);
    private readonly FinanzasRepoEnMemoria _finanzas = new(LocalId);
    private readonly CajaRepoEnMemoria _cajas;
    private readonly RelojFijo _reloj = new(Ahora);

    public CajaYGastosHandlersTests() => _cajas = new CajaRepoEnMemoria(_finanzas);

    private RegistradorDeMovimientosDeDinero Registrador() => new(_finanzas, new LocalFijo(LocalId));

    private AbrirCajaHandler Abrir() => new(_cajas, _finanzas, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private CerrarCajaHandler Cerrar() => new(_cajas, _finanzas, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private RegistrarGastoHandler Gasto() => new(_finanzas, Registrador(), new UsuarioFijo(UsuarioId), _reloj);

    private RegistrarRetiroHandler Retiro() => new(_finanzas, Registrador(), new UsuarioFijo(UsuarioId), _reloj);

    private AnularEgresoManualHandler Anular() => new(_finanzas, Registrador(), new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private RegistrarTransferenciaHandler Transferir() => new(_finanzas, Registrador(), new UsuarioFijo(UsuarioId), _reloj);

    private Guid Efectivo => _finanzas.Cuenta(CuentasDeDineroPorDefecto.Efectivo).Id;

    private Guid Banco => _finanzas.Cuenta(CuentasDeDineroPorDefecto.Banco).Id;

    private Task<Error?> CobroAsync(string metodo, decimal monto) =>
        Registrador().RegistrarIngresoPorMetodoPagoAsync(
            metodo, monto, CategoriasDeMovimientoDeDinero.VentaMostrador, OrigenesDeMovimientoDeDinero.Mostrador, Guid.NewGuid(), null,
            null, Ahora, default);

    [Fact]
    public async Task Con_caja_abierta_solo_los_movimientos_en_efectivo_quedan_en_la_caja()
    {
        await CobroAsync(MetodosDePago.Efectivo, 100m);
        var caja = (await Abrir().HandleAsync(new AbrirCajaCommand(5_000m), default)).Valor!;
        await CobroAsync(MetodosDePago.Efectivo, 200m);
        await CobroAsync(MetodosDePago.TarjetaDebito, 300m);

        Assert.Equal(
            [(100m, (Guid?)null), (200m, caja.Id), (300m, null)],
            _finanzas.Movimientos.Select(m => (m.Monto, m.CajaId)).ToList());
    }

    [Fact]
    public async Task Abrir_valida_el_efectivo_inicial_y_no_deja_dos_abiertas()
    {
        foreach (var monto in new decimal?[] { null, -1m, 0.001m, 100_000_000m })
        {
            Assert.Equal("efectivo_inicial_invalido", (await Abrir().HandleAsync(new AbrirCajaCommand(monto), default)).Error!.Codigo);
        }

        Assert.True((await Abrir().HandleAsync(new AbrirCajaCommand(0m), default)).EsExitoso);
        Assert.Equal("caja_ya_abierta", (await Abrir().HandleAsync(new AbrirCajaCommand(0m), default)).Error!.Codigo);
    }

    [Theory]
    [InlineData(5_700, null, 0)]
    [InlineData(6_000, TiposDeMovimientoDeDinero.Ingreso, 300)]
    [InlineData(5_000, TiposDeMovimientoDeDinero.Egreso, 700)]
    public async Task Cerrar_calcula_esperado_y_diferencia_y_registra_el_ajuste_con_su_direccion(
        decimal contado, string? tipoAjuste, decimal montoAjuste)
    {
        var caja = (await Abrir().HandleAsync(new AbrirCajaCommand(5_000m), default)).Valor!;
        await CobroAsync(MetodosDePago.Efectivo, 1_200m);
        await Registrador().RegistrarEgresoEnCuentaAsync(
            Efectivo, 500m, CategoriasDeGasto.Insumos, OrigenesDeMovimientoDeDinero.Gasto, Guid.NewGuid(), null, null, Ahora, default);

        var resultado = await Cerrar().HandleAsync(new CerrarCajaCommand(caja.Id, contado, tipoAjuste is null ? null : "Conté dos veces"), default);

        var cerrada = resultado.Valor!;
        Assert.Equal(
            (EstadosDeCajaDiaria.Cerrada, 1_200m, 500m, 5_700m, (decimal?)(contado - 5_700m)),
            (cerrada.Estado, cerrada.Ingresos, cerrada.Egresos, cerrada.Esperado, cerrada.Diferencia));
        var ajuste = _finanzas.Movimientos.SingleOrDefault(m => m.Origen == OrigenesDeMovimientoDeDinero.Cierre);
        Assert.Equal(tipoAjuste, ajuste?.Tipo);
        if (ajuste is not null)
        {
            Assert.Equal(
                (montoAjuste, Efectivo, caja.Id, (Guid?)caja.Id, CategoriasDeMovimientoDeDinero.AjusteDeCaja, "Conté dos veces"),
                (ajuste.Monto, ajuste.CuentaId, ajuste.OrigenId, ajuste.CajaId, ajuste.Categoria, ajuste.Descripcion));
            // El saldo del efectivo queda igual a lo contado (más lo que entró sin caja: nada).
            Assert.Equal(contado - 5_000m, _finanzas.Movimientos.Where(m => m.CuentaId == Efectivo).Sum(m => m.EfectoSobreSaldo));
        }
    }

    [Fact]
    public async Task Cerrar_con_diferencia_y_sin_nota_no_cierra_y_valida_lo_contado()
    {
        var caja = (await Abrir().HandleAsync(new AbrirCajaCommand(1_000m), default)).Valor!;

        var sinNota = await Cerrar().HandleAsync(new CerrarCajaCommand(caja.Id, 900m, " "), default);
        Assert.Equal("nota_obligatoria", sinNota.Error!.Codigo);
        Assert.Equal(1_000m, sinNota.Error.Datos!["esperado"]);
        Assert.Equal("nota_invalida", (await Cerrar().HandleAsync(new CerrarCajaCommand(caja.Id, 900m, "no"), default)).Error!.Codigo);
        Assert.Equal("efectivo_contado_invalido", (await Cerrar().HandleAsync(new CerrarCajaCommand(caja.Id, -1m, null), default)).Error!.Codigo);
        Assert.Equal("caja_ya_cerrada", (await Cerrar().HandleAsync(new CerrarCajaCommand(Guid.NewGuid(), 1_000m, null), default)).Error!.Codigo);
        Assert.True(_cajas.Cajas.Single().EstaAbierta);
        Assert.Empty(_finanzas.Movimientos);

        Assert.True((await Cerrar().HandleAsync(new CerrarCajaCommand(null, 1_000m, null), default)).EsExitoso);
        Assert.Equal("caja_no_abierta", (await Cerrar().HandleAsync(new CerrarCajaCommand(null, 1_000m, null), default)).Error!.Codigo);
        Assert.Equal("caja_ya_cerrada", (await Cerrar().HandleAsync(new CerrarCajaCommand(caja.Id, 1_000m, null), default)).Error!.Codigo);
    }

    [Fact]
    public async Task La_sugerencia_de_apertura_es_lo_contado_en_el_ultimo_cierre()
    {
        var actual = new ObtenerCajaActualHandler(_cajas, _finanzas);
        Assert.Equal((false, (decimal?)null), ((await actual.HandleAsync(default)).Abierta, (await actual.HandleAsync(default)).SugerenciaEfectivoInicial));

        await Abrir().HandleAsync(new AbrirCajaCommand(1_000m), default);
        await CobroAsync(MetodosDePago.Efectivo, 250m);
        var abierta = await actual.HandleAsync(default);
        Assert.True(abierta.Abierta);
        Assert.Equal((250m, 0m, 1_250m, 1), (abierta.Caja!.Ingresos, abierta.Caja.Egresos, abierta.Caja.Esperado, abierta.CantidadDeMovimientos));

        await Cerrar().HandleAsync(new CerrarCajaCommand(null, 1_240m, "Faltan diez"), default);
        var despues = await actual.HandleAsync(default);
        Assert.Equal((false, (decimal?)1_240m), (despues.Abierta, despues.SugerenciaEfectivoInicial));
    }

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
