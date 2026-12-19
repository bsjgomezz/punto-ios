using System.Globalization;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Infrastructure.Persistence;
using PuntoIOS.Infrastructure.Persistence.Migrations;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>CostoEnLineasDeVenta</c> sobre datos cargados con la API: Down quita el costo de las líneas (como antes de
/// la migración); Up rellena las ventas de mostrador y los pedidos web ENTREGADOS con el costo ACTUAL de la variante
/// (aproximado) solo donde existe, deja sin costo el resto (y el resumen lo sigue advirtiendo), no toca los pedidos sin
/// entregar y, si corre otra vez, no pisa un costo ya cargado.
/// </summary>
public class MigracionCostoEnLineasDeVentaTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261219012109_F11CajaGastosYRetiros";

    /// <summary>Límites altos: todas las solicitudes de la prueba salen de la misma "IP".</summary>
    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["CatalogoPublico:FotosPorMinutoPorIp"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
        ["Pedidos:PedidosPorMinutoPorIp"] = "10000",
    };

    [Fact]
    public async Task Up_rellena_el_historico_con_el_costo_actual_solo_donde_existe_y_down_lo_quita()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();

        var (_, conCosto) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda transparente", stockInicial: 10, costo: 4_000m);
        var (_, sinCosto) = await AyudasCompras.ProductoConVarianteAsync(admin, "Templado sin costo", stockInicial: 10);
        var ventaConCosto = await AyudasFinanzas.VentaMostradorAsync(admin, conCosto, 2, "efectivo");
        var ventaSinCosto = await AyudasFinanzas.VentaMostradorAsync(admin, sinCosto, 1, "efectivo");
        var (entregado, varianteEntregada) =
            await ResumenFinancieroEndpointTests.PedidoWebAsync(api, admin, "Funda de silicona MagSafe", 9_000m, 48_500m);
        var (pendiente, variantePendiente) =
            await ResumenFinancieroEndpointTests.PedidoWebAsync(api, admin, "Cargador 20W", 7_000m, cobrado: null);

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        var conexion = db.Database.GetConnectionString()!;

        // Antes de la migración las líneas no tenían costo: Down lo quita de todas.
        Assert.True(await LineasConCostoAsync(conexion) > 0);
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Equal(0L, await LineasConCostoAsync(conexion));

        // El costo de hoy difiere del de la venta: el relleno usa el ACTUAL (aproximado, documentado).
        await EjecutarAsync(conexion, $"UPDATE variantes_producto SET costo = 4500 WHERE id = '{conCosto}'");
        await EjecutarAsync(conexion, $"UPDATE variantes_producto SET costo = 9500 WHERE id = '{varianteEntregada}'");
        await EjecutarAsync(conexion, $"UPDATE variantes_producto SET costo = 7700 WHERE id = '{variantePendiente}'");

        await migrador.MigrateAsync();

        Assert.Equal(
            ((decimal?)4_500m, (decimal?)null),
            (await CostoMostradorAsync(api, ventaConCosto.Id), await CostoMostradorAsync(api, ventaSinCosto.Id)));
        Assert.Equal((decimal?)9_500m, await CostoPedidoAsync(api, entregado));
        Assert.Null(await CostoPedidoAsync(api, pendiente)); // sin entregar: copia el costo al entregarse
        Assert.Equal(2L, await LineasConCostoAsync(conexion)); // la línea sin costo queda sin la clave (null)

        // Otra corrida no pisa un costo ya cargado.
        await EjecutarAsync(conexion, $"UPDATE variantes_producto SET costo = 5000 WHERE id = '{conCosto}'");
        await EjecutarAsync(conexion, CostoEnLineasDeVenta.RellenarSql("ventas_mostrador", "TRUE"));
        await EjecutarAsync(conexion, CostoEnLineasDeVenta.RellenarSql("pedidos_tienda", "v.estado = 'entregado'"));
        Assert.Equal((decimal?)4_500m, await CostoMostradorAsync(api, ventaConCosto.Id));
        Assert.Equal(2L, await LineasConCostoAsync(conexion));

        // El resumen usa el costo rellenado y sigue advirtiendo la línea histórica sin costo.
        var hoy = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime);
        var rango = $"desde={Dia(hoy.AddDays(-1))}&hasta={Dia(hoy.AddDays(1))}";
        var resumen = (await admin.GetFromJsonAsync<ResumenFinancieroDto>($"{AyudasFinanzas.Ruta}/resumen?{rango}"))!;
        Assert.Equal(new MontosPorFuenteDto(0m, 0m, 9_000m, 19_000m, 28_000m), resumen.CostoDeLoVendido);
        var advertencia = Assert.Single(resumen.Advertencias);
        Assert.Equal(
            (CalculadoraDeResumenFinanciero.CodigoCostoFaltante, OrigenesDeMovimientoDeDinero.Mostrador, 1),
            (advertencia.Codigo, advertencia.Fuente, advertencia.Cantidad));
    }

    private static string Dia(DateOnly dia) => dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static Task<decimal?> CostoMostradorAsync(TestApi api, Guid ventaId) =>
        AyudasCompras.EnLaBaseAsync(api, async db =>
            (await db.VentasMostrador.AsNoTracking().SingleAsync(v => v.Id == ventaId)).Items.Single().CostoUnitario);

    private static Task<decimal?> CostoPedidoAsync(TestApi api, Guid pedidoId) =>
        AyudasCompras.EnLaBaseAsync(api, async db =>
            (await db.PedidosTienda.AsNoTracking().SingleAsync(p => p.Id == pedidoId)).Items.Single().CostoUnitario);

    /// <summary>Líneas (de mostrador y de pedidos) cuyo JSON tiene un costo numérico.</summary>
    private static async Task<long> LineasConCostoAsync(string conexion)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT (SELECT count(*) FROM ventas_mostrador v, jsonb_array_elements(v.items) e
                    WHERE jsonb_typeof(e -> 'CostoUnitario') = 'number')
                 + (SELECT count(*) FROM pedidos_tienda p, jsonb_array_elements(p.items) e
                    WHERE jsonb_typeof(e -> 'CostoUnitario') = 'number')
            """,
            npgsql);
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task EjecutarAsync(string conexion, string sql)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, npgsql);
        await comando.ExecuteNonQueryAsync();
    }
}
