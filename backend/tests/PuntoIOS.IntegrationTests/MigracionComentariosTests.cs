using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>ComentariosDeClientes</c> sobre una base ya creada: el permiso llega a Administrador, Admin2 y Gestión, y una
/// sola vez a los roles hechos a mano que corresponden; no toca los demás datos ni carga ningún comentario.
/// </summary>
public class MigracionComentariosTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261223035038_ContarLaPlata";
    private const string MigracionProbada = "ComentariosDeClientes";
    private const string Permiso = "comentarios.gestionar";
    private static readonly Guid GestionPropiaId = Guid.Parse("0195a000-0000-7000-8000-0000000000dd");
    private static readonly Guid SocioId = Guid.Parse("0195a000-0000-7000-8000-0000000000de");
    private static readonly Guid VendedorId = Guid.Parse("0195a000-0000-7000-8000-0000000000df");

    [Fact]
    public async Task El_permiso_llega_a_los_que_administran_y_no_se_carga_ningun_comentario()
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
            UPDATE roles SET nombre = 'Gestión anterior', nombre_normalizado = 'gestion anterior' WHERE id = '{{RolesDeSistema.GestionId}}';
            INSERT INTO roles (id, nombre, nombre_normalizado, descripcion, es_de_sistema) VALUES
                ('{{GestionPropiaId}}', ' GESTIÓN ', 'gestion', 'Creado por el dueño', false),
                ('{{SocioId}}', 'Socio', 'socio', 'Configura la tienda', false),
                ('{{VendedorId}}', 'Vendedor', 'vendedor', 'Solo vende', false);
            INSERT INTO roles_permisos (rol_id, permiso_codigo) VALUES
                ('{{SocioId}}', 'tienda.configurar'), ('{{VendedorId}}', 'pedidos.ver');
            """);
        var antes = await EscalarAsync(conexion, "SELECT count(*) FROM roles_permisos");

        await migrador.MigrateAsync(MigracionProbada);

        Assert.Equal(
            new[]
            {
                RolesDeSistema.AdministradorId, RolesDeSistema.Admin2Id, RolesDeSistema.GestionId, GestionPropiaId, SocioId,
            }.Order(),
            (await RolesConElPermisoAsync(conexion)).Order());
        Assert.Equal((long)antes! + 5, await EscalarAsync(conexion, "SELECT count(*) FROM roles_permisos"));
        Assert.Equal(0L, await EscalarAsync(conexion, "SELECT count(*) FROM comentarios_cliente"));

        // Down: el permiso sale de todos los roles y del catálogo, y la tabla desaparece.
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Empty(await RolesConElPermisoAsync(conexion));
        Assert.Equal(antes, await EscalarAsync(conexion, "SELECT count(*) FROM roles_permisos"));
        Assert.Equal(0L, await EscalarAsync(conexion, $"SELECT count(*) FROM permisos WHERE codigo = '{Permiso}'"));
        Assert.Equal(0L, await EscalarAsync(
            conexion, "SELECT count(*) FROM information_schema.tables WHERE table_name = 'comentarios_cliente'"));

        // Y vuelve a subir sin duplicar nada.
        await migrador.MigrateAsync(MigracionProbada);
        Assert.Equal(5, (await RolesConElPermisoAsync(conexion)).Count);
    }

    private static async Task<List<Guid>> RolesConElPermisoAsync(string conexion)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand("SELECT rol_id FROM roles_permisos WHERE permiso_codigo = @permiso", npgsql);
        comando.Parameters.AddWithValue("permiso", Permiso);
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
