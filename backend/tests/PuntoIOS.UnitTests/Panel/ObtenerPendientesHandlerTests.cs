using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Celulares.ConsultarCelulares;
using PuntoIOS.Application.Features.Panel;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.UnitTests.Accesorios;
using PuntoIOS.UnitTests.Canjes;
using PuntoIOS.UnitTests.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Finanzas;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Pedidos;

namespace PuntoIOS.UnitTests.Panel;

/// <summary>
/// "Para hacer hoy": el día de Argentina de la caja y los permisos. Que cada cantidad sea el total de su lista lo prueban
/// los tests de integración, con la base real.
/// </summary>
public class ObtenerPendientesHandlerTests
{
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly CajaRepoEnMemoria _cajas = new(new FinanzasRepoEnMemoria(LocalId));

    private async Task<IEnumerable<(string Codigo, int Cantidad)>> PendientesAsync(DateTimeOffset ahora, ICurrentUserAccessor usuario) =>
        (await new ObtenerPendientesHandler(
            new PedidoRepoEnMemoria(_celulares), new CanjeRepoEnMemoria(), new OrdenRepoEnMemoria(), _celulares,
            new ProductoRepoEnMemoria(), _cajas, usuario, new RelojFijo(ahora)).HandleAsync(default))
        .Pendientes.Select(p => (p.Codigo, p.Cantidad));

    /// <summary>La medianoche de Argentina son las 03:00 UTC.</summary>
    [Theory]
    [InlineData("2026-12-22T21:00:00Z", "2026-12-23T02:59:59Z", false)] // 18:00 y 23:59:59 del mismo día (en UTC, otro)
    [InlineData("2026-12-22T21:00:00Z", "2026-12-23T03:00:00Z", true)] // ya es el día siguiente
    [InlineData("2026-12-23T02:59:59Z", "2026-12-23T03:00:00Z", true)] // un segundo, dos días (en UTC, el mismo)
    [InlineData("2026-12-23T03:00:00Z", "2026-12-23T03:00:00Z", false)]
    public async Task La_caja_es_de_un_dia_anterior_en_Argentina(string abierta, string ahora, bool pendiente)
    {
        var cultura = System.Globalization.CultureInfo.InvariantCulture;
        _cajas.Cajas.Add(CajaDiaria.Abrir(LocalId, Guid.NewGuid(), 0m, UsuarioId, DateTimeOffset.Parse(abierta, cultura)));

        var pendientes = await PendientesAsync(
            DateTimeOffset.Parse(ahora, cultura), new UsuarioConPermisos(UsuarioId, Permisos.CajaOperar));

        Assert.Equal(pendiente ? [("caja_sin_cerrar", 1)] : [], pendientes);
    }

    [Fact]
    public async Task Sin_costo_pide_los_dos_permisos_y_sin_permisos_no_hay_renglones()
    {
        var ahora = new DateTimeOffset(2026, 12, 22, 15, 0, 0, TimeSpan.Zero);
        var vendido = CelularEnVentaTests.EnEstado(EstadosDeCelular.Disponible);
        _celulares.Agregar(vendido);
        _celulares.AgregarVenta(VentaDeCelular.Vender(
            vendido, null, null, 450_000m, "efectivo", "sin_garantia", null, UsuarioId, ahora));

        Assert.Empty(await PendientesAsync(ahora, new UsuarioFijo(UsuarioId)));
        Assert.Empty(await PendientesAsync(ahora, new UsuarioConPermisos(UsuarioId, Permisos.CelularesGestionar)));
        Assert.Empty(await PendientesAsync(ahora, new UsuarioConPermisos(UsuarioId, Permisos.CelularesVerCostos)));
        Assert.Equal(
            [("celulares_sin_costo", 1)],
            await PendientesAsync(ahora, new UsuarioConPermisos(UsuarioId, Permisos.CelularesGestionar, Permisos.CelularesVerCostos)));
    }

    [Fact]
    public async Task El_filtro_de_costo_de_la_lista_pide_ver_costos()
    {
        async Task<(TipoError?, string?)> ErrorAsync(string pendiente, params string[] permisos)
        {
            var resultado = await new ListarCelularesHandler(_celulares, new UsuarioConPermisos(UsuarioId, permisos))
                .HandleAsync(null, null, pendiente, new PageRequest(), default);
            return (resultado.Error?.Tipo, resultado.Error?.Codigo);
        }

        Assert.Equal((TipoError.Prohibido, "sin_permiso_costos"), await ErrorAsync("costo", Permisos.CelularesVer));
        Assert.Equal((null, null), await ErrorAsync("costo", Permisos.CelularesVer, Permisos.CelularesVerCostos));
        Assert.Equal((null, null), await ErrorAsync("publicar", Permisos.CelularesVer));
        Assert.Equal((null, null), await ErrorAsync(" ", Permisos.CelularesVer));
        Assert.Equal((TipoError.Validacion, "pendiente_invalido"), await ErrorAsync("otro", Permisos.CelularesVerCostos));
    }
}
