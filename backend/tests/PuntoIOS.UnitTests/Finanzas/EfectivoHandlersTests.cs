using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Efectivo;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Finanzas;

/// <summary>
/// Conteos en memoria sobre el mismo libro que <see cref="FinanzasRepoEnMemoria"/>. El corte es la posición en el libro
/// (en la base, la secuencia que comparten movimientos y conteos).
/// </summary>
internal sealed class ConteoRepoEnMemoria(FinanzasRepoEnMemoria finanzas) : IConteoDeEfectivoRepositorio
{
    private readonly List<(ConteoDeEfectivo Conteo, int Corte)> _conteos = [];

    public IReadOnlyList<ConteoDeEfectivo> Conteos => _conteos.Select(c => c.Conteo).ToList();

    public Task BloquearCuentaAsync(Guid cuentaId, CancellationToken ct) => Task.CompletedTask;

    public Task<ConteoDeEfectivo?> ObtenerUltimoAsync(Guid cuentaId, CancellationToken ct) =>
        Task.FromResult<ConteoDeEfectivo?>(_conteos.LastOrDefault(c => c.Conteo.CuentaId == cuentaId).Conteo);

    public Task<TotalesDeEfectivo> TotalesDesdeAsync(
        Guid cuentaId, ConteoDeEfectivo? conteo, IReadOnlyCollection<string> ocultos, CancellationToken ct)
    {
        var movimientos = Desde(cuentaId, conteo).Where(m => !ocultos.Contains(m.Origen)).ToList();
        return Task.FromResult(new TotalesDeEfectivo(
            movimientos.Where(m => m.EfectoSobreSaldo > 0).Sum(m => m.Monto),
            movimientos.Where(m => m.EfectoSobreSaldo < 0).Sum(m => m.Monto),
            movimientos.Count));
    }

    public Task<IReadOnlyList<MovimientoDeDinero>> MovimientosDesdeAsync(
        Guid cuentaId, ConteoDeEfectivo? conteo, IReadOnlyCollection<string> ocultos, int maximo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<MovimientoDeDinero>>(
            Desde(cuentaId, conteo).Where(m => !ocultos.Contains(m.Origen)).Reverse().OrderByDescending(m => m.Fecha).Take(maximo).ToList());

    public void Agregar(ConteoDeEfectivo conteo) => _conteos.Add((conteo, finanzas.Movimientos.Count));

    public Task<PagedResult<ConteoDeEfectivo>> ListarAsync(PageRequest pagina, CancellationToken ct) =>
        Task.FromResult(new PagedResult<ConteoDeEfectivo>(
            Conteos.Reverse().Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, _conteos.Count));

    public Task<T> LeerJuntoAsync<T>(Func<CancellationToken, Task<T>> lectura, CancellationToken ct) => lectura(ct);

    private IEnumerable<MovimientoDeDinero> Desde(Guid cuentaId, ConteoDeEfectivo? conteo) => finanzas.Movimientos
        .Skip(conteo is null ? 0 : _conteos.Single(c => c.Conteo == conteo).Corte)
        .Where(m => m.CuentaId == cuentaId && m.OrigenId != conteo?.Id);
}

public class EfectivoHandlersTests
{
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();
    private static readonly DateTimeOffset Ahora = new(2026, 12, 23, 21, 0, 0, TimeSpan.Zero);

    private readonly FinanzasRepoEnMemoria _finanzas = new(LocalId);
    private readonly ConteoRepoEnMemoria _conteos;
    private readonly DirectorioFijo _directorio = new(new Dictionary<Guid, string> { [UsuarioId] = "Bauti" });

    // El reloj no se mueve solo: movimientos y conteos caen en el mismo instante salvo que la prueba lo cambie.
    private readonly RelojFijo _reloj = new(Ahora);

    public EfectivoHandlersTests() => _conteos = new ConteoRepoEnMemoria(_finanzas);

    private Task<Resultado<ConteoDto>> ContarAsync(decimal? contado, decimal? esperado, string? nota = null, Guid? usuarioId = null) =>
        new ContarEfectivoHandler(
                _conteos, _finanzas, _directorio, new LocalFijo(LocalId), new UsuarioFijo(usuarioId ?? UsuarioId), _reloj)
            .HandleAsync(new ContarEfectivoCommand(contado, esperado, nota), default);

    private async Task<ConteoDto> ContadoAsync(decimal contado, decimal esperado, string? nota = null) =>
        (await ContarAsync(contado, esperado, nota)).Valor!;

    /// <summary>El efectivo como lo ve quien tiene esos permisos (sin ninguno, no ve los retiros ni lo pagado por equipos).</summary>
    private Task<EfectivoDto> EfectivoQueVeAsync(params string[] permisos) =>
        new ObtenerEfectivoHandler(_conteos, _finanzas, _directorio, new UsuarioConPermisos(UsuarioId, permisos)).HandleAsync(default);

    /// <summary>El efectivo, comprobando siempre que la cuenta cierre.</summary>
    private async Task<EfectivoDto> EfectivoAsync()
    {
        var efectivo = await EfectivoQueVeAsync();
        Assert.Equal(efectivo.TieneQueHaber, (efectivo.UltimoConteo?.Contado ?? 0m) + efectivo.Entro - efectivo.Salio);
        Assert.Equal(efectivo.TieneQueHaber, _finanzas.Movimientos.Where(m => m.CuentaId == Efectivo).Sum(m => m.EfectoSobreSaldo));
        return efectivo;
    }

    private Guid Efectivo => _finanzas.Cuenta(CuentasDeDineroPorDefecto.Efectivo).Id;

    private RegistradorDeMovimientosDeDinero Registrador() => new(_finanzas, new LocalFijo(LocalId));

    private async Task CobroAsync(decimal monto, string metodo = MetodosDePago.Efectivo) =>
        Assert.Null(await Registrador().RegistrarIngresoPorMetodoPagoAsync(
            metodo, monto, CategoriasDeMovimientoDeDinero.VentaMostrador, OrigenesDeMovimientoDeDinero.Mostrador, Guid.NewGuid(), null,
            null, _reloj.Ahora, default));

    private async Task GastoAsync(decimal monto, DateTimeOffset? fecha = null) =>
        Assert.Null(await Registrador().RegistrarEgresoEnCuentaAsync(
            Efectivo, monto, CategoriasDeGasto.Insumos, OrigenesDeMovimientoDeDinero.Gasto, Guid.NewGuid(), null, null,
            fecha ?? _reloj.Ahora, default, _reloj.Ahora));

    [Fact]
    public async Task Los_retiros_y_lo_pagado_por_equipos_solo_los_ve_quien_puede_y_lo_que_tiene_que_haber_no_cambia()
    {
        await CobroAsync(1_000m);
        foreach (var (monto, origen) in new[]
        {
            (100m, OrigenesDeMovimientoDeDinero.Retiro), (200m, OrigenesDeMovimientoDeDinero.CompraCelular),
            (50m, OrigenesDeMovimientoDeDinero.ArregloCelular),
        })
        {
            Assert.Null(await Registrador().RegistrarEgresoEnCuentaAsync(
                Efectivo, monto, "Categoría", origen, Guid.NewGuid(), null, null, _reloj.Ahora, default));
        }

        foreach (var (permisos, salio, cantidad, ocultos) in new[]
        {
            (Array.Empty<string>(), 0m, 1, true),
            ([Permisos.FinanzasRetiros], 100m, 2, true),
            ([Permisos.CelularesVerCostos], 250m, 3, true),
            ([Permisos.FinanzasRetiros, Permisos.CelularesVerCostos], 350m, 4, false),
        })
        {
            var efectivo = await EfectivoQueVeAsync(permisos);
            Assert.Equal((650m, 1_000m, salio), (efectivo.TieneQueHaber, efectivo.Entro, efectivo.Salio));
            Assert.Equal(
                (cantidad, cantidad, ocultos),
                (efectivo.CantidadDeMovimientos, efectivo.Movimientos.Count, efectivo.HayMovimientosOcultos));
        }

        // Si solo hubo un retiro después de contar, repetir el mismo conteo no es el mismo: se cuenta de nuevo.
        await ContadoAsync(650m, 650m);
        Assert.False((await EfectivoQueVeAsync()).HayMovimientosOcultos);
    }

    [Fact]
    public async Task Sin_conteo_cuenta_todo_el_libro_en_efectivo()
    {
        var vacio = await EfectivoAsync();
        Assert.Equal((0m, (ConteoDto?)null, 0m, 0m, 0), (vacio.TieneQueHaber, vacio.UltimoConteo, vacio.Entro, vacio.Salio, vacio.CantidadDeMovimientos));

        await CobroAsync(1_200m);
        await CobroAsync(700m, MetodosDePago.TarjetaDebito);
        await GastoAsync(500m);

        var efectivo = await EfectivoAsync();
        Assert.Equal((700m, 1_200m, 500m, 2), (efectivo.TieneQueHaber, efectivo.Entro, efectivo.Salio, efectivo.CantidadDeMovimientos));
        Assert.Equal([500m, 1_200m], efectivo.Movimientos.Select(m => m.Monto)); // el más nuevo primero
    }

    [Theory]
    [InlineData(0, 5_000, 5_000)]
    [InlineData(1_200, 5_000, 3_800)]
    [InlineData(1_200, 1_200, 0)]
    [InlineData(1_200, 0, -1_200)]
    [InlineData(-900, 5_000, 5_900)]
    [InlineData(-900, 0, 900)]
    public async Task El_primer_conteo_es_el_punto_de_partida(decimal saldo, decimal contado, decimal diferencia)
    {
        if (saldo > 0)
        {
            await CobroAsync(saldo);
        }
        else if (saldo < 0)
        {
            await GastoAsync(-saldo);
        }

        var conteo = await ContadoAsync(contado, saldo);

        Assert.Equal(
            (saldo, contado, diferencia, true, (string?)null, (Guid?)UsuarioId, "Bauti", Ahora),
            (conteo.Esperado, conteo.Contado, conteo.Diferencia, conteo.EsInicial, conteo.Nota, conteo.UsuarioId, conteo.UsuarioNombre, conteo.Fecha));
        Assert.DoesNotContain(_finanzas.Movimientos, m => m.Origen == OrigenesDeMovimientoDeDinero.Cierre);
        Assert.Equal(
            diferencia, _finanzas.Movimientos.Where(m => m.Origen == OrigenesDeMovimientoDeDinero.EfectivoInicial).Sum(m => m.EfectoSobreSaldo));
        var efectivo = await EfectivoAsync();
        Assert.Equal((contado, conteo, 0m, 0m, 0), (efectivo.TieneQueHaber, efectivo.UltimoConteo, efectivo.Entro, efectivo.Salio, efectivo.CantidadDeMovimientos));
        Assert.Empty(efectivo.Movimientos);
    }

    [Theory]
    [InlineData(6_300, 0, null)]
    [InlineData(6_500, 200, TiposDeMovimientoDeDinero.Ingreso)]
    [InlineData(6_000, -300, TiposDeMovimientoDeDinero.Egreso)]
    [InlineData(0, -6_300, TiposDeMovimientoDeDinero.Egreso)]
    public async Task Los_que_siguen_anotan_lo_que_sobro_o_falto_y_la_proxima_arranca_de_ahi(decimal contado, decimal diferencia, string? tipo)
    {
        await ContadoAsync(5_000m, 0m);
        await CobroAsync(1_500m);
        await GastoAsync(200m, Ahora.AddDays(-1)); // con fecha de ayer: igual es posterior al conteo

        var antes = await EfectivoAsync();
        Assert.Equal((6_300m, 1_500m, 200m, 2), (antes.TieneQueHaber, antes.Entro, antes.Salio, antes.CantidadDeMovimientos));

        var conteo = await ContadoAsync(contado, 6_300m);

        Assert.Equal((6_300m, diferencia, false), (conteo.Esperado, conteo.Diferencia, conteo.EsInicial));
        Assert.Equal(tipo, _finanzas.Movimientos.SingleOrDefault(m => m.Origen == OrigenesDeMovimientoDeDinero.Cierre)?.Tipo);
        Assert.Equal(contado, (await EfectivoAsync()).TieneQueHaber);

        await CobroAsync(100m);
        var despues = await EfectivoAsync();
        Assert.Equal((contado + 100m, conteo.Id, 100m, 0m, 1), (despues.TieneQueHaber, despues.UltimoConteo!.Id, despues.Entro, despues.Salio, despues.CantidadDeMovimientos));
    }

    [Fact]
    public async Task Si_cambio_lo_que_tiene_que_haber_no_guarda_y_lo_dice()
    {
        await ContadoAsync(1_000m, 0m);
        await CobroAsync(250m);
        var movimientos = _finanzas.Movimientos.Count;

        foreach (var esperado in new decimal?[] { 1_000m, null })
        {
            var error = (await ContarAsync(1_000m, esperado)).Error!;
            Assert.Equal((TipoError.Conflicto, "cambio_el_efectivo", 1_250m), (error.Tipo, error.Codigo, error.Datos!["tieneQueHaber"]));
        }

        Assert.Single(_conteos.Conteos);
        Assert.Equal(movimientos, _finanzas.Movimientos.Count);
    }

    [Fact]
    public async Task Valida_lo_contado_y_la_nota_y_que_haya_cuenta_de_efectivo()
    {
        foreach (var contado in new decimal?[] { null, -1m, 0.001m, 100_000_000m })
        {
            Assert.Equal("efectivo_contado_invalido", (await ContarAsync(contado, 0m)).Error!.Codigo);
        }

        Assert.Equal("nota_invalida", (await ContarAsync(1m, 0m, new string('x', 301))).Error!.Codigo);
        _finanzas.Cuentas.RemoveAll(c => c.EsEfectivo);
        Assert.Equal("cuenta_efectivo_inexistente", (await ContarAsync(1m, 0m)).Error!.Codigo);
        var sinCuenta = await EfectivoQueVeAsync();
        Assert.Equal((0m, (ConteoDto?)null, 0), (sinCuenta.TieneQueHaber, sinCuenta.UltimoConteo, sinCuenta.CantidadDeMovimientos));
        Assert.Empty(_conteos.Conteos);
        Assert.Equal(0, _finanzas.Guardados);
    }

    [Theory]
    [InlineData(1_000)] // justo: lo esperado sigue igual después del primero
    [InlineData(900)] // con diferencia
    public async Task El_mismo_envio_dos_veces_guarda_uno_y_devuelve_el_mismo(decimal contado)
    {
        await ContadoAsync(1_000m, 0m);
        _reloj.Ahora = Ahora.AddHours(1);

        var primero = await ContadoAsync(contado, 1_000m, "Cierre");
        _reloj.Ahora = _reloj.Ahora.AddSeconds(5);
        var repetido = await ContadoAsync(contado, 1_000m, " Cierre ");

        Assert.Equal(primero, repetido);
        Assert.Equal(2, _conteos.Conteos.Count);
        Assert.Equal(contado, (await EfectivoAsync()).TieneQueHaber);
    }

    [Fact]
    public async Task Contar_de_nuevo_igual_mas_tarde_con_otra_nota_o_despues_de_un_movimiento_es_otro_conteo()
    {
        await ContadoAsync(1_000m, 0m);
        await ContadoAsync(1_000m, 1_000m);
        await ContadoAsync(1_000m, 1_000m, "Otra nota");
        Assert.True((await ContarAsync(1_000m, 1_000m, "Otra nota", Guid.NewGuid())).EsExitoso);
        Assert.Equal(4, _conteos.Conteos.Count);

        await ContadoAsync(1_000m, 1_000m);
        await CobroAsync(100m);
        await GastoAsync(100m);
        await ContadoAsync(1_000m, 1_000m);
        Assert.Equal(6, _conteos.Conteos.Count);

        _reloj.Ahora = Ahora.Add(ContarEfectivoHandler.VentanaDeRepetido);
        await ContadoAsync(1_000m, 1_000m);
        Assert.Equal(7, _conteos.Conteos.Count);
    }

    [Fact]
    public async Task Los_conteos_anteriores_van_del_mas_nuevo_al_mas_viejo()
    {
        await ContadoAsync(1_000m, 0m);
        await ContadoAsync(900m, 1_000m);
        await ContadoAsync(950m, 900m);

        var pagina = await new ListarConteosDeEfectivoHandler(_conteos, _directorio).HandleAsync(new PageRequest(1, 2), default);

        Assert.Equal((3, 2), (pagina.TotalCount, pagina.TotalPages));
        Assert.Equal([(950m, 50m), (900m, -100m)], pagina.Items.Select(c => (c.Contado, c.Diferencia)));
        Assert.All(pagina.Items, c => Assert.Equal("Bauti", c.UsuarioNombre));
    }
}
