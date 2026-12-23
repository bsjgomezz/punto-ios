using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>DecisionesDelLocal</c> sobre una base con datos: los permisos llegan solo a quien corresponde, y los costos ya
/// cargados quedan sin dato de pago y sin mover plata.
/// </summary>
public class MigracionDecisionesDelLocalTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261223121058_OperacionesRegistradas";
    private const string MigracionProbada = "DecisionesDelLocal";
    private static readonly Guid GestionPropiaId = Guid.Parse("0195a000-0000-7000-8000-0000000000dd");
    private static readonly Guid EncargadoId = Guid.Parse("0195a000-0000-7000-8000-0000000000de");

    [Fact]
    public async Task Los_permisos_llegan_a_quien_corresponde_y_los_costos_cargados_quedan_sin_dato()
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

        // Un "Gestión" propio y un rol a mano que hoy carga celulares y accesorios, y un celular con costo y un arreglo.
        await EjecutarAsync(conexion, $"""
            UPDATE roles SET nombre = 'Gestión anterior', nombre_normalizado = 'gestion anterior' WHERE id = '{RolesDeSistema.GestionId}';
            INSERT INTO roles (id, nombre, nombre_normalizado, descripcion, es_de_sistema) VALUES
                ('{GestionPropiaId}', ' GESTIÓN ', 'gestion', 'Creado por el dueño', false),
                ('{EncargadoId}', 'Encargado', 'encargado', 'Carga celulares', false);
            INSERT INTO roles_permisos (rol_id, permiso_codigo) VALUES
                ('{EncargadoId}', 'celulares.gestionar'), ('{EncargadoId}', 'accesorios.gestionar');
            INSERT INTO celulares_en_venta
                (id, local_id, marca, modelo, almacenamiento, estado_fisico, imei, accesorios, precio_venta, costo_compra, estado, creado_en)
            SELECT '0195a000-0000-7000-8000-0000000000c1', id, 'Apple', 'iPhone 13', '128 GB', 'bueno', '490154203237518',
                ARRAY[]::text[], 500000, 300000, 'oculto', now() FROM locales LIMIT 1;
            INSERT INTO gastos_reacondicionamiento (id, local_id, celular_id, concepto, monto, creado_en)
            SELECT '0195a000-0000-7000-8000-0000000000c2', local_id, id, 'Batería', 20000, now() FROM celulares_en_venta;
            """);

        await migrador.MigrateAsync(MigracionProbada);

        Assert.Equal(
            new[] { RolesDeSistema.AdministradorId, RolesDeSistema.Admin2Id, RolesDeSistema.GestionId, GestionPropiaId }.Order(),
            (await RolesConAsync(conexion, Permisos.PreciosDefinir)).Order());
        Assert.Equal([RolesDeSistema.AdministradorId], await RolesConAsync(conexion, Permisos.EntregasAnular));
        Assert.Equal(1L, await EscalarAsync(conexion, """
            SELECT count(*) FROM celulares_en_venta c JOIN gastos_reacondicionamiento g ON g.celular_id = c.id
            WHERE c.costo_compra = 300000 AND c.pago_compra_forma IS NULL AND c.pago_compra_monto IS NULL
              AND g.monto = 20000 AND g.pago_forma IS NULL
            """));
        Assert.Equal(0L, await EscalarAsync(conexion, "SELECT count(*) FROM movimientos_dinero"));

        // Baja y vuelve a subir sin dejar restos ni duplicar.
        await EjecutarAsync(conexion, $"INSERT INTO roles_permisos (rol_id, permiso_codigo) VALUES ('{EncargadoId}', 'entregas.anular')");
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Equal(0L, await EscalarAsync(
            conexion, "SELECT count(*) FROM roles_permisos WHERE permiso_codigo IN ('precios.definir', 'entregas.anular')"));
        await migrador.MigrateAsync(MigracionProbada);
        Assert.Equal(4, (await RolesConAsync(conexion, Permisos.PreciosDefinir)).Count);
    }

    private static async Task<List<Guid>> RolesConAsync(string conexion, string permiso)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand("SELECT rol_id FROM roles_permisos WHERE permiso_codigo = @permiso", npgsql);
        comando.Parameters.AddWithValue("permiso", permiso);
        await using var lector = await comando.ExecuteReaderAsync();
        var roles = new List<Guid>();
        while (await lector.ReadAsync())
        {
            roles.Add(lector.GetGuid(0));
        }

        return roles;
    }

    private static async Task<object?> EscalarAsync(string conexion, string sql)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, npgsql);
        return await comando.ExecuteScalarAsync();
    }

    private static async Task EjecutarAsync(string conexion, string sql)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, npgsql);
        await comando.ExecuteNonQueryAsync();
    }
}
