using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Control;
using PuntoIOS.Application.Features.Control.Consumos;
using PuntoIOS.Application.Features.Control.Movimientos;
using PuntoIOS.Application.Features.Control.Puertos;
using PuntoIOS.Application.Features.Control.Tablero;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.UnitTests.Celulares;

namespace PuntoIOS.UnitTests.Control;

public class ControlHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 15, 15, 0, 0, TimeSpan.Zero); // 12:00 Argentina

    [Fact]
    public async Task Tablero_agrupa_por_tecnico_cuenta_activos_atrasadas_y_promedios()
    {
        var repo = new FakeControlRepositorio
        {
            Activas =
            [
                new(null, "recibido", new DateOnly(2026, 12, 10)), // sin técnico, atrasada (hoy 15)
                new(Tecnicos.Ana, "diagnosticando", new DateOnly(2026, 12, 20)), // no atrasada
                new(Tecnicos.Ana, "aprobado", new DateOnly(2026, 12, 14)), // atrasada
                new(Tecnicos.Ana, "listo_para_retirar", new DateOnly(2026, 12, 1)), // no cuenta como atrasada (ya lista)
                new(Tecnicos.Beto, "recibido", null),
            ],
            Completadas =
            [
                new(Tecnicos.Ana, Ahora.AddDays(-5), Ahora.AddDays(-3)), // 2 días, entra en 30 y 90
                new(Tecnicos.Ana, Ahora.AddDays(-40), Ahora.AddDays(-35)), // 5 días, entra en 90 pero no 30
                new(Tecnicos.Beto, Ahora.AddDays(-10), Ahora.AddDays(-9)), // 1 día
            ]
        };
        var handler = new ObtenerTableroControlHandler(repo, new FakeDirectorio(), new RelojFijo(Ahora));

        var resultado = await handler.HandleAsync(CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        var dto = resultado.Valor!;
        Assert.Equal(5, dto.TotalActivas);
        Assert.Equal(2, dto.TotalAtrasadas);

        var ana = dto.Tecnicos.Single(t => t.TecnicoUsuarioId == Tecnicos.Ana);
        Assert.Equal("Ana", ana.Nombre);
        Assert.Equal(3, ana.TotalActivas);
        Assert.Equal(1, ana.Atrasadas);
        Assert.Contains(ana.PorEstado, e => e.Estado == "diagnosticando" && e.Cantidad == 1);
        Assert.Contains(ana.PorEstado, e => e.Estado == "aprobado" && e.Cantidad == 1);
        Assert.Contains(ana.PorEstado, e => e.Estado == "listo_para_retirar" && e.Cantidad == 1);
        Assert.Equal(2m, ana.Promedio.Dias30);
        Assert.Equal(1, ana.Promedio.Muestras30);
        Assert.Equal(3.5m, ana.Promedio.Dias90);
        Assert.Equal(2, ana.Promedio.Muestras90);

        var sinTecnico = dto.Tecnicos.Single(t => t.TecnicoUsuarioId is null);
        Assert.Equal("Sin técnico", sinTecnico.Nombre);
        Assert.Equal(1, sinTecnico.TotalActivas);
        Assert.Equal(1, sinTecnico.Atrasadas);

        var beto = dto.Tecnicos.Single(t => t.TecnicoUsuarioId == Tecnicos.Beto);
        Assert.Equal(1m, beto.Promedio.Dias30);
        Assert.Equal(1, beto.Promedio.Muestras30);
    }

    [Fact]
    public async Task Tablero_sin_datos_devuelve_ceros()
    {
        var handler = new ObtenerTableroControlHandler(new FakeControlRepositorio(), new FakeDirectorio(), new RelojFijo(Ahora));
        var resultado = await handler.HandleAsync(CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Empty(resultado.Valor!.Tecnicos);
        Assert.Equal(0, resultado.Valor.TotalActivas);
        Assert.Equal(0, resultado.Valor.TotalAtrasadas);
    }

    private static readonly UsuarioConPermisos QuienVeCostos = new(Tecnicos.Ana, Permisos.RepuestosVerCostos);

    [Fact]
    public async Task Consumos_rechaza_rango_invalido()
    {
        var handler = new ListarConsumosControlHandler(new FakeControlRepositorio(), new FakeDirectorio(), QuienVeCostos);
        var resultado = await handler.HandleAsync(
            new ListarConsumosControlQuery(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 1), null, new PageRequest(1, 20)),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("rango_invalido", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task Consumos_mapea_tecnico_y_costo_total()
    {
        var repo = new FakeControlRepositorio
        {
            Consumos = new PagedResult<ConsumoRepuestoFila>(
                [
                    new ConsumoRepuestoFila(Guid.NewGuid(), Ahora, Tecnicos.Ana, Guid.NewGuid(), 1040, Guid.NewGuid(), "Módulo", Guid.NewGuid(), "iPhone 13", "REP-1", 2, 100m),
                    new ConsumoRepuestoFila(Guid.NewGuid(), Ahora, null, Guid.NewGuid(), 1041, Guid.NewGuid(), "Batería", Guid.NewGuid(), "Genérica", "REP-2", 1, null)
                ],
                1, 20, 2)
        };
        var handler = new ListarConsumosControlHandler(repo, new FakeDirectorio(), QuienVeCostos);

        var resultado = await handler.HandleAsync(
            new ListarConsumosControlQuery(null, null, null, new PageRequest(1, 20)),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        var items = resultado.Valor!.Items;
        Assert.Equal("Ana", items[0].TecnicoNombre);
        Assert.Equal(200m, items[0].CostoTotal);
        Assert.Equal("Sin técnico", items[1].TecnicoNombre);
        Assert.Null(items[1].CostoTotal);
    }

    [Fact]
    public async Task Movimientos_rechaza_tipo_invalido()
    {
        var handler = new ListarMovimientosControlHandler(new FakeControlRepositorio(), new FakeDirectorio(), QuienVeCostos);
        var resultado = await handler.HandleAsync(
            new ListarMovimientosControlQuery("inventado", null, null, null, false, new PageRequest(1, 20)),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("tipo_invalido", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task Movimientos_pasa_filtro_incluir_accesorios_y_mapea_nombres()
    {
        var repo = new FakeControlRepositorio
        {
            Movimientos = new PagedResult<MovimientoStockFila>(
                [new MovimientoStockFila(Guid.NewGuid(), Ahora, "consumo_reparacion", 1, 4, "Orden 1", 50m, Guid.NewGuid(), "Pantalla", "repuesto", Guid.NewGuid(), "OLED", "REP-1", Tecnicos.Ana)],
                1, 20, 1)
        };
        var handler = new ListarMovimientosControlHandler(repo, new FakeDirectorio(), QuienVeCostos);

        var resultado = await handler.HandleAsync(
            new ListarMovimientosControlQuery("consumo_reparacion", Tecnicos.Ana, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), true, new PageRequest(1, 20)),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.True(repo.UltimoFiltroMovimientos!.IncluirAccesorios);
        Assert.Equal("consumo_reparacion", repo.UltimoFiltroMovimientos.Tipo);
        Assert.Equal(Tecnicos.Ana, repo.UltimoFiltroMovimientos.UsuarioId);
        Assert.NotNull(repo.UltimoFiltroMovimientos.Desde);
        Assert.NotNull(repo.UltimoFiltroMovimientos.Hasta);
        var item = resultado.Valor!.Items.Single();
        Assert.Equal("Consumo en reparación", item.TipoNombre);
        Assert.Equal("Ana", item.UsuarioNombre);
        Assert.Equal("repuesto", item.TipoProducto);
    }

    private static class Tecnicos
    {
        public static readonly Guid Ana = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        public static readonly Guid Beto = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }

    private sealed class FakeDirectorio : IDirectorioDeUsuarios
    {
        public Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresAsync(IEnumerable<Guid> usuarioIds, CancellationToken ct)
        {
            var nombres = new Dictionary<Guid, string>
            {
                [Tecnicos.Ana] = "Ana",
                [Tecnicos.Beto] = "Beto"
            };
            IReadOnlyDictionary<Guid, string> resultado = usuarioIds.Distinct().Where(nombres.ContainsKey).ToDictionary(id => id, id => nombres[id]);
            return Task.FromResult(resultado);
        }

        public Task<IReadOnlyList<UsuarioResumen>> ListarActivosConPermisoAsync(string permiso, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<UsuarioResumen>>([]);
    }

    private sealed class FakeControlRepositorio : IControlRepositorio
    {
        public IReadOnlyList<OrdenActivaControl> Activas { get; set; } = [];
        public IReadOnlyList<ReparacionCompletadaControl> Completadas { get; set; } = [];
        public PagedResult<ConsumoRepuestoFila> Consumos { get; set; } = new([], 1, 20, 0);
        public PagedResult<MovimientoStockFila> Movimientos { get; set; } = new([], 1, 20, 0);
        public FiltroMovimientosControl? UltimoFiltroMovimientos { get; private set; }

        public Task<IReadOnlyList<OrdenActivaControl>> ListarOrdenesActivasAsync(CancellationToken ct) =>
            Task.FromResult(Activas);

        public Task<IReadOnlyList<ReparacionCompletadaControl>> ListarReparacionesCompletadasAsync(DateTimeOffset desde, CancellationToken ct) =>
            Task.FromResult(Completadas);

        public Task<PagedResult<ConsumoRepuestoFila>> ListarConsumosAsync(FiltroConsumosControl filtro, PageRequest pagina, CancellationToken ct) =>
            Task.FromResult(Consumos);

        public Task<PagedResult<MovimientoStockFila>> ListarMovimientosAsync(FiltroMovimientosControl filtro, PageRequest pagina, CancellationToken ct)
        {
            UltimoFiltroMovimientos = filtro;
            return Task.FromResult(Movimientos);
        }
    }
}
