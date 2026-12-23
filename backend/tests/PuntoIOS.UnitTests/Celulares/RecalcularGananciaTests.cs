using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.ConsultarCelulares;
using PuntoIOS.Application.Features.Celulares.Costos;
using PuntoIOS.Application.Features.Celulares.Ventas;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Operaciones;

namespace PuntoIOS.UnitTests.Celulares;

/// <summary>
/// Un celular vendido sin costo admite cargarlo después y copiarlo en su venta una sola vez. Una venta que ya tiene costo no
/// cambia nunca.
/// </summary>
public class RecalcularGananciaTests
{
    private static readonly DateTimeOffset Vendido = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Ahora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();

    private static readonly UsuarioConPermisos ConCostos =
        new(Gestor, Permisos.CelularesVer, Permisos.CelularesGestionar, Permisos.CelularesVerCostos);

    private static readonly UsuarioConPermisos SinCostos = new(Guid.NewGuid(), Permisos.CelularesVer, Permisos.CelularesGestionar);

    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly RelojFijo _reloj = new(Ahora);

    /// <summary>Precio de lista 450.000, vendido a <paramref name="precio"/> con el costo que tenga cargado (null = sin costo).</summary>
    private (CelularEnVenta Celular, VentaDeCelular Venta) NuevoVendido(decimal precio = 400_000m, decimal? costo = null)
    {
        var celular = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        celular.CambiarCostoCompra(costo);
        var venta = VentaDeCelular.Vender(
            celular, null, null, precio, MetodosDePago.Efectivo, OpcionesDeGarantia.SinGarantia, costo, null, Vendido);
        _celulares.Agregar(celular);
        _celulares.AgregarVenta(venta);
        return (celular, venta);
    }

    private Task<Resultado<CostosCelularDto>> CostoAsync(Guid id, decimal? costo) =>
        new CambiarCostoCompraHandler(_celulares, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj, OperacionesEnMemoria.Nuevas(), PagosDePrueba.Nuevos())
            .HandleAsync(new CambiarCostoCompraCommand(id, costo), default);

    private Task<Resultado<CostosCelularDto>> GastoAsync(Guid id, decimal monto) =>
        new AgregarGastoHandler(_celulares, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj, OperacionesEnMemoria.Nuevas(), PagosDePrueba.Nuevos())
            .HandleAsync(new AgregarGastoCommand(id, "Batería", monto), default);

    private Task<Resultado<bool>> QuitarGastoAsync(Guid id, Guid gastoId) =>
        new EliminarGastoHandler(_celulares, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj, PagosDePrueba.Nuevos()).HandleAsync(id, gastoId, default);

    private Task<Resultado<CelularDto>> RecalcularAsync(Guid id, decimal? visto) =>
        new RecalcularGananciaHandler(_celulares, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj)
            .HandleAsync(new RecalcularGananciaCommand(id, visto), default);

    private async Task<CostosCelularDto> CostosDeLaFichaAsync(Guid id) =>
        (await new ObtenerCelularHandler(_celulares, ConCostos).HandleAsync(id, default)).Valor!.Costos!;

    [Fact]
    public void Completar_el_costo_calcula_la_ganancia_una_sola_vez_y_no_toca_nada_mas()
    {
        var (_, venta) = NuevoVendido(400_000m);

        Assert.Throws<ArgumentException>(() => venta.CompletarCosto(-1m));
        Assert.Throws<ArgumentException>(() => venta.CompletarCosto(1.005m));
        Assert.Null(venta.CostoTotalSnapshot);
        venta.CompletarCosto(420_000.50m);

        Assert.Equal((420_000.50m, -20_000.50m), (venta.CostoTotalSnapshot, venta.GananciaSnapshot));
        Assert.Equal((400_000m, 400_000m, Vendido), (venta.PrecioFinal, venta.Saldo, venta.VendidaEn));
        Assert.Throws<InvalidOperationException>(() => venta.CompletarCosto(420_000.50m));
        Assert.Equal(420_000.50m, venta.CostoTotalSnapshot);

        // Un costo cero es un costo: la venta ya lo tiene.
        var (_, regalado) = NuevoVendido(100_000m, costo: 0m);
        Assert.Throws<InvalidOperationException>(() => regalado.CompletarCosto(1m));
    }

    [Fact]
    public void Un_vendido_admite_costos_solo_con_su_venta_y_mientras_no_tenga_costo()
    {
        var (celular, venta) = NuevoVendido();
        var (_, deOtro) = NuevoVendido();

        Assert.False(celular.AdmiteCambiosDeCostosCon(null));
        Assert.False(celular.AdmiteCambiosDeCostosCon(deOtro));
        Assert.Throws<InvalidOperationException>(() => celular.CambiarCostoCompra(1m));
        Assert.Throws<InvalidOperationException>(() => celular.CambiarCostoCompra(1m, deOtro));
        Assert.Throws<InvalidOperationException>(() => celular.RegistrarGasto("Batería", 1m, null, Ahora));

        Assert.True(celular.AdmiteCambiosDeCostosCon(venta));
        Assert.Equal("300000.00", celular.CambiarCostoCompra(300_000m, venta)!.Nuevo);
        Assert.Equal(1m, celular.RegistrarGasto("Batería", 1m, null, Ahora, venta).Monto);

        venta.CompletarCosto(300_001m);
        Assert.False(celular.AdmiteCambiosDeCostosCon(venta));
        Assert.Throws<InvalidOperationException>(() => celular.CambiarCostoCompra(1m, venta));
        Assert.Throws<InvalidOperationException>(() => celular.RegistrarGasto("Batería", 1m, null, Ahora, venta));

        var archivado = CelularEnVentaTests.EnEstado(EstadosDeCelular.Archivado);
        Assert.False(archivado.AdmiteCambiosDeCostosCon(venta));
        Assert.True(CelularEnVentaTests.Nuevo().AdmiteCambiosDeCostosCon(null));
    }

    [Fact]
    public async Task Cargar_el_costo_de_un_vendido_no_cambia_la_venta_y_la_cuenta_usa_el_precio_de_la_venta()
    {
        var (celular, venta) = NuevoVendido(400_000m); // la lista decía 450.000
        Assert.True((await CostosDeLaFichaAsync(celular.Id)).Editables);

        Assert.True((await CostoAsync(celular.Id, 300_000m)).EsExitoso);
        var conGasto = (await GastoAsync(celular.Id, 20_000m)).Valor!;
        var otro = (await GastoAsync(celular.Id, 5_000m)).Valor!.Gastos.Last();
        Assert.True((await QuitarGastoAsync(celular.Id, otro.Id)).EsExitoso);

        Assert.Equal((320_000m, 80_000m, 25.0m, true), (conGasto.CostoTotal, conGasto.GananciaEstimada, conGasto.MargenSobreCosto, conGasto.Editables));
        var ficha = await CostosDeLaFichaAsync(celular.Id);
        Assert.Equal((320_000m, 80_000m), (ficha.CostoTotal, ficha.GananciaEstimada));
        Assert.Null(venta.CostoTotalSnapshot);
        Assert.Null(venta.GananciaSnapshot);
        Assert.Equal(EstadosDeCelular.Vendido, celular.Estado);
    }

    [Fact]
    public async Task Recalcular_copia_el_costo_visto_y_queda_en_el_historial_solo_con_ver_costos()
    {
        var (celular, venta) = NuevoVendido(400_000m);
        await CostoAsync(celular.Id, 410_000m);
        await GastoAsync(celular.Id, 20_000m);
        var bloqueos = _celulares.Bloqueos;

        var resultado = await RecalcularAsync(celular.Id, 430_000m);

        Assert.True(resultado.EsExitoso);
        Assert.Equal((430_000m, -30_000m), (resultado.Valor!.Venta!.CostoTotal, resultado.Valor.Venta.Ganancia));
        Assert.False(resultado.Valor.Costos!.Editables);
        Assert.Equal((430_000m, -30_000m), (venta.CostoTotalSnapshot, venta.GananciaSnapshot));
        Assert.Equal(bloqueos + 1, _celulares.Bloqueos);
        var registro = _auditoria.Registros.Last();
        Assert.Equal(
            (EntidadesAuditadas.Celular, celular.Id, "ganancia_recalculada", Gestor, Ahora),
            (registro.Entidad, registro.EntidadId, registro.Accion, registro.UsuarioId, registro.Fecha));
        Assert.Equal(
            [new CambioDeCampo("costo_total", null, "430000.00"), new CambioDeCampo("ganancia", null, "-30000.00")], registro.Cambios);

        var directorio = new DirectorioFijo(new Dictionary<Guid, string>());
        async Task<IReadOnlyList<CambioDeCampo>> CambiosVistosAsync(UsuarioConPermisos usuario) =>
            (await new HistorialCelularHandler(_celulares, _auditoria, directorio, usuario).HandleAsync(celular.Id, new PageRequest(), default))
                .Valor!.Items.Single(r => r.Accion == AccionesAuditadas.GananciaRecalculada).Cambios;
        Assert.Equal(2, (await CambiosVistosAsync(ConCostos)).Count);
        Assert.Empty(await CambiosVistosAsync(SinCostos));
    }

    [Fact]
    public async Task Despues_de_recalcular_ya_no_cambia_por_ningun_camino()
    {
        var (celular, venta) = NuevoVendido(400_000m);
        await CostoAsync(celular.Id, 300_000m);
        var gasto = (await GastoAsync(celular.Id, 20_000m)).Valor!.Gastos.Single();
        await RecalcularAsync(celular.Id, 320_000m);
        var registros = _auditoria.Registros.Count;

        Assert.Equal("ganancia_ya_calculada", (await RecalcularAsync(celular.Id, 320_000m)).Error!.Codigo);
        Assert.Equal("costos_no_editables", (await CostoAsync(celular.Id, 1m)).Error!.Codigo);
        Assert.Equal("costos_no_editables", (await GastoAsync(celular.Id, 1m)).Error!.Codigo);
        Assert.Equal("costos_no_editables", (await QuitarGastoAsync(celular.Id, gasto.Id)).Error!.Codigo);

        Assert.Equal((320_000m, 80_000m), (venta.CostoTotalSnapshot, venta.GananciaSnapshot));
        Assert.Equal(300_000m, celular.CostoCompra);
        Assert.Single(_celulares.Gastos);
        Assert.Equal(registros, _auditoria.Registros.Count);
    }

    [Fact]
    public async Task Cada_motivo_tiene_su_codigo_y_no_cambia_nada()
    {
        var (sinCosto, venta) = NuevoVendido();
        await GastoAsync(sinCosto.Id, 20_000m); // con gastos y sin costo de compra sigue sin costo
        var (conCosto, ventaConCosto) = NuevoVendido(costo: 300_000m);
        var disponible = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        var archivado = CelularEnVentaTests.EnEstado(EstadosDeCelular.Archivado);
        _celulares.Agregar(disponible);
        _celulares.Agregar(archivado);
        var registros = _auditoria.Registros.Count;

        async Task AssertErrorAsync(Guid id, decimal? visto, TipoError tipo, string codigo)
        {
            var error = (await RecalcularAsync(id, visto)).Error!;
            Assert.Equal((tipo, codigo), (error.Tipo, error.Codigo));
        }

        await AssertErrorAsync(Guid.NewGuid(), 1m, TipoError.NoEncontrado, "celular_inexistente");
        await AssertErrorAsync(disponible.Id, 1m, TipoError.Conflicto, "sin_venta");
        await AssertErrorAsync(archivado.Id, 1m, TipoError.Conflicto, "sin_venta");
        await AssertErrorAsync(conCosto.Id, 300_000m, TipoError.Conflicto, "ganancia_ya_calculada");
        await AssertErrorAsync(sinCosto.Id, 20_000m, TipoError.Conflicto, "costo_sin_cargar");
        await CostoAsync(sinCosto.Id, 300_000m);
        await AssertErrorAsync(sinCosto.Id, 300_000m, TipoError.Conflicto, "costo_cambio"); // falta el gasto
        await AssertErrorAsync(sinCosto.Id, null, TipoError.Conflicto, "costo_cambio");

        Assert.Null(venta.CostoTotalSnapshot);
        Assert.Equal(300_000m, ventaConCosto.CostoTotalSnapshot);
        Assert.Equal(registros + 1, _auditoria.Registros.Count); // solo la carga del costo
    }
}
