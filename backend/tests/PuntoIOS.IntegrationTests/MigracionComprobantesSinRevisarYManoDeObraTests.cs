using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>ComprobantesSinRevisarYManoDeObra</c> sobre una base con datos: el permiso llega a todo rol que hoy arma presupuestos
/// (también a los creados a mano) y a nadie más, y un comprobante viejo recibe primero el recordatorio.
/// </summary>
public class MigracionComprobantesSinRevisarYManoDeObraTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261223170913_DecisionesDelLocal";
    private const string MigracionProbada = "ComprobantesSinRevisarYManoDeObra";
    private static readonly Guid TallerId = Guid.Parse("0195a000-0000-7000-8000-0000000000e1");
    private static readonly Guid CadeteId = Guid.Parse("0195a000-0000-7000-8000-0000000000e2");
    private static readonly Guid PedidoId = Guid.Parse("0195a000-0000-7000-8000-0000000000e3");

    [Fact]
    public async Task El_permiso_llega_a_quien_arma_presupuestos_y_un_comprobante_viejo_recibe_primero_el_recordatorio()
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

        // Un rol a mano que arma presupuestos, otro que no, Recepción sin ese permiso (se lo sacaron) y un pedido con un
        // comprobante de hace 20 días.
        var viejo = DateTimeOffset.UtcNow.AddDays(-20);
        await EjecutarAsync(conexion, $$"""
            INSERT INTO roles (id, nombre, nombre_normalizado, descripcion, es_de_sistema) VALUES
                ('{{TallerId}}', 'Taller', 'taller', 'Creado por el dueño', false),
                ('{{CadeteId}}', 'Cadete', 'cadete', 'Creado por el dueño', false);
            INSERT INTO roles_permisos (rol_id, permiso_codigo) VALUES
                ('{{TallerId}}', 'presupuestos.gestionar'), ('{{CadeteId}}', 'clientes.ver');
            DELETE FROM roles_permisos WHERE rol_id = '{{RolesDeSistema.RecepcionVentasId}}' AND permiso_codigo = 'presupuestos.gestionar';
            INSERT INTO usuarios (id, email, nombre, activo, rol_id, creado_en)
            VALUES ('{{Guid.NewGuid()}}', 'gestion@x.com', 'Gestión', true, '{{RolesDeSistema.GestionId}}', now());
            INSERT INTO cuentas_cliente (id, firebase_uid, email, nombre, creada_en, ultimo_ingreso_en, email_verificado)
            VALUES ('{{CadeteId}}', 'uid-ana', 'ana@x.com', 'Ana', now(), now(), true);
            INSERT INTO pedidos_tienda
                (id, local_id, numero, cuenta_cliente_id, nombre_cliente, telefono_cliente, entrega, estado, total, texto_busqueda,
                 creado_en, vence_en, forma_de_pago, estado_de_pago, comprobantes, items, celulares)
            SELECT '{{PedidoId}}', id, 'PED-000001', '{{CadeteId}}', 'Ana Pérez', '3498123456', 'retiro', 'pendiente', 850000, 'ana',
                '{{viejo:O}}', '{{viejo.AddHours(12):O}}', 'transferencia', 'informado',
                '[{"Id":"{{Guid.NewGuid()}}","Ruta":"pedidos/a.png","TipoContenido":"image/png","Tamano":2000,"SubidoEn":"{{viejo:O}}","Estado":"pendiente","MotivoRechazo":null,"RevisadoEn":null,"RevisadoPorUsuarioId":null}]',
                '[]',
                '[{"CelularId":"{{Guid.NewGuid()}}","Marca":"Apple","Modelo":"iPhone 13","Almacenamiento":"128 GB","Color":null,"FotoId":null,"Precio":850000}]'
            FROM locales LIMIT 1;
            """);

        await migrador.MigrateAsync(MigracionProbada);

        Guid[] esperados =
            [RolesDeSistema.AdministradorId, RolesDeSistema.Admin2Id, RolesDeSistema.GestionId, RolesDeSistema.TecnicoId, TallerId];
        Assert.Equal(esperados.Order(), (await RolesConElPermisoAsync(conexion)).Order());

        // Baja y vuelve a subir sin dejar restos ni duplicar.
        await EjecutarAsync(conexion, $"INSERT INTO roles_permisos (rol_id, permiso_codigo) VALUES ('{CadeteId}', 'presupuestos.mano_de_obra')");
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Empty(await RolesConElPermisoAsync(conexion));
        await migrador.MigrateAsync(MigracionProbada);
        Assert.Equal(esperados.Order(), (await RolesConElPermisoAsync(conexion)).Order());

        // Con el esquema de hoy, el comprobante viejo no libera nada sin avisar antes.
        await migrador.MigrateAsync();
        var liberar = scope.ServiceProvider.GetRequiredService<LiberarCelularesSinRevisarHandler>();
        Assert.Equal(0, await liberar.HandleAsync(default));
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<RecordarComprobantesHandler>().HandleAsync(default));
        Assert.Equal(0, await liberar.HandleAsync(default));
        var pedido = await db.PedidosTienda.AsNoTracking().SingleAsync();
        Assert.Equal(EstadosDePago.Informado, pedido.EstadoDePago);
        Assert.NotNull(pedido.RecordatorioDeComprobanteEn);
        Assert.Null(pedido.CelularesLiberadosEn);
        Assert.Empty(pedido.CelularesSinApartar);
    }

    private static async Task<List<Guid>> RolesConElPermisoAsync(string conexion)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT rol_id FROM roles_permisos WHERE permiso_codigo = '{Permisos.PresupuestosManoDeObra}'", npgsql);
        await using var lector = await comando.ExecuteReaderAsync();
        var roles = new List<Guid>();
        while (await lector.ReadAsync())
        {
            roles.Add(lector.GetGuid(0));
        }

        return roles;
    }

    private static async Task EjecutarAsync(string conexion, string sql)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, npgsql);
        await comando.ExecuteNonQueryAsync();
    }
}
