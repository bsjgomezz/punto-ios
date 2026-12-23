using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>ContarLaPlata</c> sobre una base con una caja abierta, otra cerrada y movimientos con <c>caja_id</c>: las cajas
/// se van, los movimientos quedan igual, cambia el texto del permiso y se puede contar. Down recrea la estructura vacía.
/// </summary>
public class MigracionContarLaPlataTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261222233811_CelularesEnVentaDeMostrador";
    private const string Permiso = "SELECT descripcion FROM permisos WHERE codigo = 'caja.operar'";
    private const string Libro = """
        SELECT jsonb_agg(to_jsonb(m) - 'caja_id' - 'orden' ORDER BY m.id)::text FROM movimientos_dinero m
        """;
    private const string Estructura = """
        SELECT count(*) FROM information_schema.columns
        WHERE table_name = 'cajas_diarias' OR (table_name = 'movimientos_dinero' AND column_name = 'caja_id')
        """;

    [Fact]
    public async Task Se_van_las_cajas_los_movimientos_quedan_igual_y_down_recrea_la_estructura_vacia()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 5_000m, "efectivo");
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 2_000m, "efectivo");
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 9_000m, "tarjeta_debito");

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        var conexion = db.Database.GetConnectionString()!;
        await migrador.MigrateAsync(MigracionAnterior);
        await EscalarAsync(conexion, """
            INSERT INTO cajas_diarias (id, local_id, cuenta_id, estado, abierta_en, efectivo_inicial, cerrada_en, efectivo_contado, esperado, diferencia, nota_cierre)
            SELECT 'c0000000-0000-7000-8000-000000000001'::uuid, local_id, id, 'cerrada', now() - interval '1 day', 1000, now(), 6100, 6000, 100, 'Sobró' FROM cuentas_dinero WHERE es_efectivo
            UNION ALL
            SELECT 'c0000000-0000-7000-8000-000000000002'::uuid, local_id, id, 'abierta', now(), 6100, null, null, null, null, null FROM cuentas_dinero WHERE es_efectivo;
            UPDATE movimientos_dinero SET caja_id = 'c0000000-0000-7000-8000-000000000001' WHERE monto = 5000;
            UPDATE movimientos_dinero SET caja_id = 'c0000000-0000-7000-8000-000000000002' WHERE monto = 2000;
            INSERT INTO movimientos_dinero (id, local_id, cuenta_id, fecha, tipo, categoria, monto, origen, origen_id, creado_en, caja_id)
            SELECT gen_random_uuid(), local_id, cuenta_id, now(), 'ingreso', 'Ajuste de caja', 100, 'cierre', id, now(), id
            FROM cajas_diarias WHERE estado = 'cerrada';
            """);
        Assert.Equal("Abrir y cerrar la caja diaria del local", await EscalarAsync(conexion, Permiso));
        var antes = (string)(await EscalarAsync(conexion, Libro))!;

        await migrador.MigrateAsync();

        Assert.Equal(antes, await EscalarAsync(conexion, Libro));
        Assert.Equal(0L, await EscalarAsync(conexion, Estructura));
        Assert.Equal("Ver el efectivo del local y contar la plata", await EscalarAsync(conexion, Permiso));
        Assert.Equal(4L, await EscalarAsync(conexion, "SELECT count(DISTINCT orden) FROM movimientos_dinero"));

        // Las cajas viejas no son conteos: el primero es el punto de partida, sobre el saldo que ya había.
        var actual = await AyudasFinanzas.EfectivoAsync(admin);
        Assert.Equal((7_100m, null, 3), (actual.TieneQueHaber, actual.UltimoConteo, actual.CantidadDeMovimientos));
        Assert.True((await AyudasFinanzas.ContarAsync(admin, 8_000m, 7_100m)).EsInicial);
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 500m, "efectivo");
        Assert.Equal((8_500m, 500m), ((await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber, (await AyudasFinanzas.EfectivoAsync(admin)).Entro));
        await FallaAsync("CK_conteos_de_efectivo_diferencia", conexion, "UPDATE conteos_de_efectivo SET diferencia = 1");
        await FallaAsync("CK_conteos_de_efectivo_contado", conexion, "UPDATE conteos_de_efectivo SET contado = -1, diferencia = -1 - esperado");
        await FallaAsync("IX_conteos_de_efectivo_un_inicial_por_cuenta", conexion, """
            INSERT INTO conteos_de_efectivo (id, local_id, cuenta_id, esperado, contado, diferencia, es_inicial, fecha)
            SELECT gen_random_uuid(), local_id, cuenta_id, 0, 0, 0, true, now() FROM conteos_de_efectivo
            """);

        var conContado = (string)(await EscalarAsync(conexion, Libro))!;
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Equal(conContado, await EscalarAsync(conexion, Libro));
        Assert.Equal(14L, await EscalarAsync(conexion, Estructura));
        Assert.Equal(0L, await EscalarAsync(
            conexion, "SELECT (SELECT count(*) FROM cajas_diarias) + (SELECT count(*) FROM movimientos_dinero WHERE caja_id IS NOT NULL)"));
        Assert.Equal(0L, await EscalarAsync(
            conexion, "SELECT count(*) FROM information_schema.columns WHERE table_name = 'conteos_de_efectivo' OR (table_name = 'movimientos_dinero' AND column_name = 'orden')"));
        Assert.Equal("Abrir y cerrar la caja diaria del local", await EscalarAsync(conexion, Permiso));

        await migrador.MigrateAsync();
        Assert.Equal((8_500m, null), ((await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber, (await AyudasFinanzas.EfectivoAsync(admin)).UltimoConteo));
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
