using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>ComprasProveedoresYPermisosDeRepuestos</c> sobre una base con datos: el rol "Gestión" creado a mano (el
/// de sistema renombrado) recibe una sola vez los 6 permisos nuevos, sin duplicar; los demás roles a medida no; el
/// Técnico recibe repuestos.ver; los proveedores existentes quedan activos. Down quita los permisos de todos los roles.
/// </summary>
public class MigracionComprasYPermisosTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261206230328_ReservasYVentasDeCelulares";

    // Hasta esta migración: las posteriores (p. ej. PermisoStockMinimo) le suman otros permisos al mismo rol.
    private const string MigracionProbada = "20261208044949_ComprasProveedoresYPermisosDeRepuestos";
    private static readonly Guid GestionPropiaId = Guid.Parse("0195a000-0000-7000-8000-0000000000bb");
    private static readonly Guid VentasPropiaId = Guid.Parse("0195a000-0000-7000-8000-0000000000cc");

    private static readonly string[] Nuevos =
    [
        "compras.gestionar", "compras.ver", "control.ver", "repuestos.gestionar", "repuestos.ver", "repuestos.ver_costos",
    ];

    [Fact]
    public async Task El_rol_gestion_recibe_los_permisos_nuevos_una_sola_vez()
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

        // El dueño renombró el rol de sistema y creó su propio "Gestión" (con tilde, mayúsculas y espacios), con algunos
        // permisos; además otro rol a medida. Y ya había un proveedor cargado.
        await EjecutarAsync(conexion, $$"""
            UPDATE roles SET nombre = 'Gestión anterior', nombre_normalizado = 'gestion anterior' WHERE id = '{{RolesDeSistema.GestionId}}';
            INSERT INTO roles (id, nombre, nombre_normalizado, descripcion, es_de_sistema) VALUES
                ('{{GestionPropiaId}}', ' GESTIÓN ', 'gestion', 'Creado por el dueño', false),
                ('{{VentasPropiaId}}', 'Ventas', 'ventas', 'Otro rol a medida', false);
            INSERT INTO roles_permisos (rol_id, permiso_codigo) VALUES
                ('{{GestionPropiaId}}', 'accesorios.ver'), ('{{VentasPropiaId}}', 'accesorios.ver');
            INSERT INTO proveedores (id, local_id, nombre, nombre_normalizado, creado_en)
                SELECT gen_random_uuid(), id, 'Repuestos del Litoral', 'repuestos del litoral', now() FROM locales LIMIT 1;
            """);

        await migrador.MigrateAsync(MigracionProbada);

        Assert.Equal(["accesorios.ver", .. Nuevos], await PermisosAsync(conexion, GestionPropiaId));
        Assert.Equal(["accesorios.ver"], await PermisosAsync(conexion, VentasPropiaId));
        Assert.Equal(Nuevos, (await PermisosAsync(conexion, RolesDeSistema.GestionId)).Intersect(Nuevos).ToList());
        Assert.Equal(Nuevos, (await PermisosAsync(conexion, RolesDeSistema.AdministradorId)).Intersect(Nuevos).ToList());
        Assert.Equal(["repuestos.ver"], (await PermisosAsync(conexion, RolesDeSistema.TecnicoId)).Intersect(Nuevos).ToList());
        Assert.Empty((await PermisosAsync(conexion, RolesDeSistema.RecepcionVentasId)).Intersect(Nuevos));
        Assert.True((bool)(await EscalarAsync(conexion, "SELECT bool_and(activo) FROM proveedores"))!);

        // La migración de datos no corre en el arranque: si el dueño le quita un permiso, no vuelve.
        await EjecutarAsync(conexion, $"DELETE FROM roles_permisos WHERE rol_id = '{GestionPropiaId}' AND permiso_codigo = 'control.ver'");
        using (var arranque = await TestApi.CrearAsync(postgres, new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = conexion,
            ["Database:MigrateOnStartup"] = "true",
        }))
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, (await arranque.Cliente().GetAsync("/health")).StatusCode);
        }

        Assert.DoesNotContain("control.ver", await PermisosAsync(conexion, GestionPropiaId));

        // Down: los permisos nuevos salen de todos los roles y del catálogo, y la columna de baja lógica desaparece.
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Equal(["accesorios.ver"], await PermisosAsync(conexion, GestionPropiaId));
        Assert.Equal(0L, (long)(await EscalarAsync(
            conexion, "SELECT count(*) FROM permisos WHERE codigo LIKE 'repuestos.%' OR codigo LIKE 'compras.%' OR codigo = 'control.ver'"))!);
        Assert.Equal(0L, (long)(await EscalarAsync(
            conexion, "SELECT count(*) FROM information_schema.columns WHERE table_name = 'proveedores' AND column_name = 'activo'"))!);

        // Y vuelve a subir sin duplicar nada.
        await migrador.MigrateAsync(MigracionProbada);
        Assert.Equal(["accesorios.ver", .. Nuevos], await PermisosAsync(conexion, GestionPropiaId));
    }

    private static async Task<List<string>> PermisosAsync(string conexion, Guid rolId)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(
            "SELECT permiso_codigo FROM roles_permisos WHERE rol_id = @id ORDER BY permiso_codigo COLLATE \"C\"", npgsql);
        comando.Parameters.AddWithValue("id", rolId);
        await using var lector = await comando.ExecuteReaderAsync();
        var permisos = new List<string>();
        while (await lector.ReadAsync())
        {
            permisos.Add(lector.GetString(0));
        }

        return permisos;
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
