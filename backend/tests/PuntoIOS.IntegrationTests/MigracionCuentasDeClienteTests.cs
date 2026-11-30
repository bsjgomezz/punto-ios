using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>CuentasDeCliente</c>: las solicitudes de acceso se copian a cuentas de cliente antes de borrar la
/// tabla vieja. Se migra una base nueva hasta la migración anterior, se cargan filas con SQL (el modelo de EF ya no
/// conoce la entidad) y se verifica la copia, el recorte del nombre y el estado de la tabla después de Down.
/// </summary>
public class MigracionCuentasDeClienteTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    /// <summary>Última migración antes de CuentasDeCliente.</summary>
    private const string MigracionAnterior = "20261129212737_FlujoSimplificadoDeReparaciones";

    [Fact]
    public async Task Copia_las_solicitudes_a_cuentas_y_luego_borra_la_tabla_vieja()
    {
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?>
        {
            ["Database:MigrateOnStartup"] = "false",
        });
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        await migrador.MigrateAsync(MigracionAnterior);
        var conexion = db.Database.GetConnectionString()!;

        var creada = new DateTimeOffset(2026, 11, 20, 10, 30, 0, TimeSpan.Zero);
        var ultima = creada.AddDays(2);
        var nombreLargo = new string('x', 120);
        var sql = $$"""
            INSERT INTO solicitudes_acceso (id, firebase_uid, email, email_verificado, nombre, creada_en, ultima_vez_en) VALUES
            ('{{Guid.NewGuid()}}', 'uid-copia', ' Copia@X.com ', true, '{{nombreLargo}}', '{{creada:O}}', '{{ultima:O}}'),
            ('{{Guid.NewGuid()}}', 'uid-sin-nombre', 'otra@x.com', false, NULL, '{{creada:O}}', '{{ultima:O}}');
            """;
        await EjecutarAsync(conexion, sql);

        await migrador.MigrateAsync();

        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using (var comando = new NpgsqlCommand(
            "SELECT firebase_uid, email, email_verificado, nombre, creada_en, ultimo_ingreso_en FROM cuentas_cliente ORDER BY firebase_uid",
            npgsql))
        await using (var lector = await comando.ExecuteReaderAsync())
        {
            Assert.True(await lector.ReadAsync());
            Assert.Equal("uid-copia", lector.GetString(0));
            Assert.Equal(" Copia@X.com ", lector.GetString(1)); // la migración copia el email tal cual
            Assert.True(lector.GetBoolean(2));
            Assert.Equal(100, lector.GetString(3).Length);
            Assert.Equal(creada.UtcDateTime, lector.GetFieldValue<DateTime>(4));
            Assert.Equal(ultima.UtcDateTime, lector.GetFieldValue<DateTime>(5));

            Assert.True(await lector.ReadAsync());
            Assert.Equal("uid-sin-nombre", lector.GetString(0));
            Assert.True(await lector.IsDBNullAsync(3));
            Assert.False(await lector.ReadAsync());
        }

        await using (var comando = new NpgsqlCommand(
            "SELECT to_regclass('public.solicitudes_acceso') IS NULL", npgsql))
        {
            Assert.True((bool)(await comando.ExecuteScalarAsync())!);
        }

        // Down: borra cuentas_cliente y recrea solicitudes_acceso vacía con su forma original.
        await migrador.MigrateAsync(MigracionAnterior);
        await using (var comando = new NpgsqlCommand(
            "SELECT count(*) FROM solicitudes_acceso", npgsql))
        {
            Assert.Equal(0L, (long)(await comando.ExecuteScalarAsync())!);
        }

        await using (var comando = new NpgsqlCommand(
            "SELECT to_regclass('public.cuentas_cliente') IS NULL", npgsql))
        {
            Assert.True((bool)(await comando.ExecuteScalarAsync())!);
        }
    }

    private static async Task EjecutarAsync(string conexion, string sql)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, npgsql);
        await comando.ExecuteNonQueryAsync();
    }
}
