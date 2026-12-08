using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Proveedores;
using PuntoIOS.Application.Features.Proveedores.BuscarProveedores;
using PuntoIOS.Application.Features.Proveedores.CrearProveedor;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Proveedores;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Proveedores;

/// <summary>
/// Proveedores en memoria. <see cref="GanadorEnParalelo"/> simula que otra alta con el mismo nombre se guardó primero:
/// el próximo guardado falla como si lo frenara el índice único y ese proveedor pasa a estar guardado.
/// </summary>
internal sealed class ProveedorRepoEnMemoria : IProveedorRepositorio
{
    private readonly List<Proveedor> _pendientes = [];

    public List<Proveedor> Proveedores { get; } = [];

    public Proveedor? GanadorEnParalelo { get; set; }

    public int Guardados { get; private set; }

    public Task<IReadOnlyList<Proveedor>> ObtenerPorIdsAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var lista = ids.ToList();
        return Task.FromResult<IReadOnlyList<Proveedor>>(Proveedores.Where(p => lista.Contains(p.Id)).ToList());
    }

    public Task<Proveedor?> ObtenerPorNombreNormalizadoAsync(string nombreNormalizado, CancellationToken ct) =>
        Task.FromResult(Proveedores.FirstOrDefault(p => p.NombreNormalizado == nombreNormalizado));

    public Task<Proveedor?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Proveedores.FirstOrDefault(p => p.Id == id));

    public Task<IReadOnlyList<Proveedor>> BuscarAsync(string nombreNormalizado, int maximo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Proveedor>>(Proveedores
            .Where(p => p.Activo)
            .Where(p => p.NombreNormalizado.Contains(nombreNormalizado, StringComparison.Ordinal))
            .OrderBy(p => p.NombreNormalizado, StringComparer.Ordinal)
            .Take(maximo)
            .ToList());

    public Task<PagedResult<Proveedor>> ListarAsync(
        string nombreNormalizado, bool incluirInactivos, PageRequest pagina, CancellationToken ct)
    {
        var items = Proveedores
            .Where(p => incluirInactivos || p.Activo)
            .Where(p => p.NombreNormalizado.Contains(nombreNormalizado, StringComparison.Ordinal))
            .OrderBy(p => p.NombreNormalizado, StringComparer.Ordinal)
            .ToList();
        return Task.FromResult(new PagedResult<Proveedor>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public void Agregar(Proveedor proveedor) => _pendientes.Add(proveedor);

    public Task<bool> IntentarGuardarAsync(CancellationToken ct)
    {
        if (GanadorEnParalelo is { } ganador)
        {
            Proveedores.Add(ganador);
            GanadorEnParalelo = null;
            _pendientes.Clear();
            return Task.FromResult(false);
        }

        Proveedores.AddRange(_pendientes);
        _pendientes.Clear();
        Guardados++;
        return Task.FromResult(true);
    }
}

public class ProveedorTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Repuestos  Ñandú ", "repuestos nandu")]
    [InlineData("repuestos nandu", "repuestos nandu")]
    [InlineData("  CÉLULAS   Güemes\t", "celulas guemes")]
    public void NormalizarNombre_ignora_mayusculas_tildes_y_espacios_de_mas(string nombre, string esperado)
    {
        Assert.Equal(esperado, Proveedor.NormalizarNombre(nombre));
    }

    [Fact]
    public void Registrar_guarda_el_nombre_sin_espacios_de_mas_y_su_forma_normalizada()
    {
        var localId = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();

        var proveedor = Proveedor.Registrar(localId, "  Repuestos   Ñandú ", usuarioId, Ahora);

        Assert.NotEqual(Guid.Empty, proveedor.Id);
        Assert.Equal(
            (localId, "Repuestos Ñandú", "repuestos nandu", usuarioId, Ahora),
            (proveedor.LocalId, proveedor.Nombre, proveedor.NombreNormalizado, proveedor.CreadoPorUsuarioId, proveedor.CreadoEn));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Registrar_sin_nombre_falla(string? nombre)
    {
        Assert.Throws<ArgumentException>(() => Proveedor.Registrar(Guid.NewGuid(), nombre!, null, Ahora));
    }

    [Fact]
    public void Registrar_con_un_nombre_demasiado_largo_falla()
    {
        Assert.Throws<ArgumentException>(
            () => Proveedor.Registrar(Guid.NewGuid(), new string('x', Proveedor.LargoMaximoNombre + 1), null, Ahora));
    }
}

public class CrearProveedorHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private readonly ProveedorRepoEnMemoria _proveedores = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();

    private CrearProveedorHandler Crear() =>
        new(_proveedores, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), new RelojFijo(Ahora));

    [Fact]
    public async Task Registra_el_proveedor_en_el_local_y_lo_devuelve()
    {
        var resultado = await Crear().HandleAsync(new CrearProveedorCommand(" Repuestos   Ñandú "), default);

        Assert.True(resultado.EsExitoso);
        var guardado = Assert.Single(_proveedores.Proveedores);
        Assert.Equal(new ProveedorDto(guardado.Id, "Repuestos Ñandú"), resultado.Valor);
        Assert.Equal((LocalId, UsuarioId, Ahora), (guardado.LocalId, guardado.CreadoPorUsuarioId, guardado.CreadoEn));
        Assert.Equal(1, _proveedores.Guardados);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Un_nombre_vacio_se_rechaza_sin_guardar(string? nombre)
    {
        var resultado = await Crear().HandleAsync(new CrearProveedorCommand(nombre), default);

        Assert.Equal(TipoError.Validacion, resultado.Error!.Tipo);
        Assert.Equal("proveedor_invalido", resultado.Error.Codigo);
        Assert.Empty(_proveedores.Proveedores);
        Assert.Equal(0, _proveedores.Guardados);
    }

    [Fact]
    public async Task Un_nombre_demasiado_largo_se_rechaza_sin_guardar()
    {
        var resultado = await Crear().HandleAsync(
            new CrearProveedorCommand(new string('x', Proveedor.LargoMaximoNombre + 1)), default);

        Assert.Equal("proveedor_invalido", resultado.Error!.Codigo);
        Assert.Empty(_proveedores.Proveedores);
    }

    [Fact]
    public async Task Con_el_mismo_nombre_normalizado_responde_conflicto_con_el_existente()
    {
        var existente = Proveedor.Registrar(LocalId, "Repuestos Ñandú", null, Ahora);
        _proveedores.Proveedores.Add(existente);

        var resultado = await Crear().HandleAsync(new CrearProveedorCommand("REPUESTOS   nandu "), default);

        Assert.Equal(TipoError.Conflicto, resultado.Error!.Tipo);
        Assert.Equal("proveedor_existente", resultado.Error.Codigo);
        Assert.Equal(new ProveedorDto(existente.Id, "Repuestos Ñandú"), resultado.Error.Datos![ErroresDeProveedores.ClaveProveedor]);
        Assert.Single(_proveedores.Proveedores);
        Assert.Equal(0, _proveedores.Guardados);
    }

    [Fact]
    public async Task Si_otra_alta_igual_gana_en_paralelo_responde_el_mismo_conflicto_con_la_ganadora()
    {
        var ganador = Proveedor.Registrar(LocalId, "Repuestos Ñandú", null, Ahora);
        _proveedores.GanadorEnParalelo = ganador;

        var resultado = await Crear().HandleAsync(new CrearProveedorCommand("repuestos ñandu"), default);

        Assert.Equal("proveedor_existente", resultado.Error!.Codigo);
        Assert.Equal(new ProveedorDto(ganador.Id, ganador.Nombre), resultado.Error.Datos![ErroresDeProveedores.ClaveProveedor]);
        Assert.Equal(ganador, Assert.Single(_proveedores.Proveedores));
    }
}

public class BuscarProveedoresHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private readonly ProveedorRepoEnMemoria _proveedores = new();

    private void Cargar(params string[] nombres) =>
        _proveedores.Proveedores.AddRange(nombres.Select(n => Proveedor.Registrar(Guid.NewGuid(), n, null, Ahora)));

    [Fact]
    public async Task Busca_sin_importar_mayusculas_tildes_ni_espacios_de_mas()
    {
        Cargar("Repuestos Ñandú", "Celulares Güemes", "Distribuidora Norte");

        var resultado = await new BuscarProveedoresHandler(_proveedores).HandleAsync("  ÑANDU ", default);

        Assert.Equal(["Repuestos Ñandú"], resultado.Select(p => p.Nombre));
    }

    [Fact]
    public async Task Sin_texto_devuelve_los_primeros_por_orden_alfabetico_hasta_el_maximo()
    {
        Cargar(Enumerable.Range(0, BuscarProveedoresHandler.Maximo + 5).Select(i => $"Proveedor {i:D2}").Reverse().ToArray());

        var resultado = await new BuscarProveedoresHandler(_proveedores).HandleAsync(null, default);

        Assert.Equal(
            Enumerable.Range(0, BuscarProveedoresHandler.Maximo).Select(i => $"Proveedor {i:D2}"),
            resultado.Select(p => p.Nombre));
    }
}
