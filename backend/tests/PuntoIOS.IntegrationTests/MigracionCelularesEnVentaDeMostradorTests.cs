using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>CelularesEnVentaDeMostrador</c> sobre ventas que ya existían (mostrador y celulares a mano): ninguna fila
/// cambia y se siguen leyendo y anulando. La base cuida las reglas nuevas, y Down se niega si se perderían ventas.
/// </summary>
public class MigracionCelularesEnVentaDeMostradorTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261222060531_CompraDeIphones";
    private const string Mostrador = "/api/v1/mostrador/ventas";

    [Fact]
    public async Task Las_ventas_que_ya_existian_siguen_igual_y_se_pueden_anular()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", stockInicial: 5, costo: 4_000m);
        var venta = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 2, "efectivo");
        var iphone = (await AyudasFinanzas.CelularDisponibleAsync(admin, "355260181590838")).Id;
        await AyudasFinanzas.VenderCelularAsync(api, admin, iphone, 880_000m, "efectivo");

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        var conexion = db.Database.GetConnectionString()!;
        await migrador.MigrateAsync(MigracionAnterior);
        // Los ítems como los guardaba la versión anterior: sin las claves nuevas.
        await EscalarAsync(conexion, """
            UPDATE ventas_mostrador
            SET items = (SELECT jsonb_agg(e - 'CelularId' - 'Almacenamiento' - 'Color') FROM jsonb_array_elements(items) e)
            """);
        const string Foto = """
            SELECT (SELECT jsonb_agg(to_jsonb(v) ORDER BY v.id)::text FROM ventas_mostrador v)
                || (SELECT jsonb_agg(to_jsonb(v) - 'anulada_en' - 'venta_mostrador_id' ORDER BY v.id)::text FROM ventas_celular v)
            """;
        var antes = (string)(await EscalarAsync(conexion, Foto))!;

        await migrador.MigrateAsync();

        Assert.Equal(antes, await EscalarAsync(conexion, Foto));
        Assert.Equal(1L, await EscalarAsync(
            conexion, "SELECT count(*) FROM ventas_celular WHERE anulada_en IS NULL AND venta_mostrador_id IS NULL"));
        var leida = (await admin.GetFromJsonAsync<VentaDeMostradorDto>($"{Mostrador}/{venta.Id}"))!;
        Assert.Equal((funda, 2, 0), (Assert.Single(leida.Items).VarianteId, leida.Unidades, leida.Celulares.Count));
        var deCelular = Assert.Single((await admin.GetFromJsonAsync<PagedResult<VentaResumenDto>>("/api/v1/celulares/ventas"))!.Items);
        Assert.Equal((iphone, (Guid?)null), (deCelular.CelularId, deCelular.VentaMostradorId));
        Assert.Equal(HttpStatusCode.OK, (await AyudasFinanzas.AnularMostradorAsync(admin, venta.Id)).StatusCode);
        Assert.Equal((5, (decimal?)4_000m, 5), await AyudasCompras.StockAsync(api, funda));
    }

    [Fact]
    public async Task La_base_cuida_las_reglas_y_down_no_pierde_ventas()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var iphone = (await AyudasFinanzas.CelularDisponibleAsync(admin, "355260181590838")).Id;
        var respuesta = await admin.PostAsJsonAsync(
            Mostrador, new RegistrarVentaRequest(null, "efectivo", Celulares: [new CelularDeVentaRequest(iphone, null, "30_dias")]));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var conexion = db.Database.GetConnectionString()!;
        const string Duplicar = """
            INSERT INTO ventas_celular
            SELECT (jsonb_populate_record(v, jsonb_build_object('id', gen_random_uuid(), 'anulada_en', {0}))).* FROM ventas_celular v LIMIT 1
            """;

        await FallaAsync("IX_ventas_celular_celular_id", conexion, Duplicar.Replace("{0}", "null::timestamptz"));
        await EscalarAsync(conexion, Duplicar.Replace("{0}", "now()")); // una anulada del mismo celular sí
        await FallaAsync(
            "CK_ventas_mostrador_items", conexion, "UPDATE ventas_mostrador SET items = jsonb_set(items, '{0,CelularId}', 'null')");
        await FallaAsync(
            "CK_ventas_mostrador_items",
            conexion,
            "UPDATE ventas_mostrador SET items = jsonb_set(items, '{0,VarianteId}', to_jsonb(gen_random_uuid()::text))");
        await FallaAsync("CK_ventas_celular_un_origen", conexion, "UPDATE ventas_celular SET pedido_id = gen_random_uuid()");

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync(MigracionAnterior));
        Assert.Contains("Hay celulares vendidos en el mostrador", error.MessageText);
        Assert.Equal(2L, await EscalarAsync(conexion, "SELECT count(*) FROM ventas_celular WHERE venta_mostrador_id IS NOT NULL"));
    }

    private static async Task FallaAsync(string restriccion, string conexion, string sql) =>
        Assert.Equal(restriccion, (await Assert.ThrowsAsync<PostgresException>(() => EscalarAsync(conexion, sql))).ConstraintName);

    private static async Task<object?> EscalarAsync(string conexion, string sql)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, npgsql);
        return await comando.ExecuteScalarAsync();
    }
}
