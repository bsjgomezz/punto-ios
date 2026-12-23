using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>GestionDeRoles</c>: existiendo roles configurables, el nombre normalizado se rellena antes del
/// índice único, <c>xmin</c> es una columna de sistema (no se ALTER TABLE) y el permiso nuevo queda solo en
/// Administrador. También verifica que Down deje la forma anterior.
/// </summary>
public class MigracionGestionDeRolesTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261130014356_CuentasDeCliente";
    private static readonly Guid RolPersonalizadoId = Guid.Parse("0195a000-0000-7000-8000-0000000000aa");

    [Fact]
    public async Task Rellena_nombres_agrega_el_permiso_y_no_toca_la_columna_de_sistema()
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

        await EjecutarAsync(conexion, $$"""
            INSERT INTO roles (id, nombre, descripcion, es_de_sistema) VALUES
            ('{{RolPersonalizadoId}}', ' Recepción Época ', 'Creado antes de la migración', false);
            """);

        await migrador.MigrateAsync();

        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using (var comando = new NpgsqlCommand(
            "SELECT nombre_normalizado, xmin IS NOT NULL FROM roles WHERE id = @id", npgsql))
        {
            comando.Parameters.AddWithValue("id", RolPersonalizadoId);
            await using var lector = await comando.ExecuteReaderAsync();
            Assert.True(await lector.ReadAsync());
            Assert.Equal("recepcion epoca", lector.GetString(0));
            Assert.True(lector.GetBoolean(1)); // xmin ya existía como columna de sistema
        }

        await using (var comando = new NpgsqlCommand(
            """
            SELECT r.nombre, count(rp.permiso_codigo) AS cantidad
            FROM roles r LEFT JOIN roles_permisos rp ON rp.rol_id = r.id
            GROUP BY r.nombre ORDER BY r.nombre
            """, npgsql))
        await using (var lector = await comando.ExecuteReaderAsync())
        {
            var resultado = new Dictionary<string, long>();
            while (await lector.ReadAsync())
            {
                resultado[lector.GetString(0)] = lector.GetInt64(1);
            }

            Assert.Equal(Permisos.Catalogo.Count, resultado[RolesDeSistema.Administrador]);
            // Admin2: sin roles.gestionar ni entregas.anular (deshacer lo cobrado es solo del Administrador).
            Assert.Equal(Permisos.Catalogo.Count - 2, resultado[RolesDeSistema.Admin2]);
            // Gestión: sin usuarios.*, roles.*, finanzas.retiros (F11), tienda.configurar ni entregas.anular.
            Assert.Equal(Permisos.Catalogo.Count - 7, resultado[RolesDeSistema.Gestion]);
            Assert.Equal(0, resultado[" Recepción Época "]);
        }

        await using (var comando = new NpgsqlCommand(
            "SELECT count(*) FROM permisos WHERE codigo = 'roles.gestionar'", npgsql))
        {
            Assert.Equal(1L, (long)(await comando.ExecuteScalarAsync())!);
        }

        await using (var comando = new NpgsqlCommand(
            "SELECT count(*) FROM roles_permisos WHERE permiso_codigo = 'roles.gestionar'", npgsql))
        {
            Assert.Equal(1L, (long)(await comando.ExecuteScalarAsync())!);
        }

        // Down: saca el índice, la columna y el permiso, y deja el nombre con su longitud original.
        await migrador.MigrateAsync(MigracionAnterior);
        await using (var comando = new NpgsqlCommand(
            """
            SELECT count(*) FROM information_schema.columns
            WHERE table_name = 'roles' AND column_name = 'nombre_normalizado'
            """, npgsql))
        {
            Assert.Equal(0L, (long)(await comando.ExecuteScalarAsync())!);
        }

        await using (var comando = new NpgsqlCommand(
            "SELECT count(*) FROM permisos WHERE codigo = 'roles.gestionar'", npgsql))
        {
            Assert.Equal(0L, (long)(await comando.ExecuteScalarAsync())!);
        }

        await using (var comando = new NpgsqlCommand(
            "SELECT character_maximum_length FROM information_schema.columns WHERE table_name = 'roles' AND column_name = 'nombre'",
            npgsql))
        {
            Assert.Equal(80, (int)(await comando.ExecuteScalarAsync())!);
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
