using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración de datos de FlujoSimplificadoDeReparaciones (Fase 8b): se migra una base nueva hasta la migración anterior,
/// se cargan órdenes con los 15 estados viejos (con SQL, porque el modelo de EF ya es el nuevo), se migra hasta la última y
/// se comprueba el mapeo del SDD §6, el plazo de retiro, los presupuestos viejos como enviados y los permisos sembrados.
/// </summary>
public class MigracionFlujoSimplificadoTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    /// <summary>Última migración antes de FlujoSimplificadoDeReparaciones.</summary>
    private const string MigracionAnterior = "20261129160617_FotosOrdenablesYQuitarFotosDeOrden";

    private static readonly Dictionary<string, string> Mapeo = new()
    {
        ["recibido"] = "recibido",
        ["en_pruebas"] = "diagnosticando",
        ["en_diagnostico"] = "diagnosticando",
        ["esperando_presupuesto"] = "diagnosticando",
        ["presupuesto_enviado"] = "esperando_aprobacion",
        ["esperando_aprobacion"] = "esperando_aprobacion",
        ["aprobado"] = "aprobado",
        ["en_reparacion"] = "aprobado",
        ["esperando_repuesto"] = "aprobado",
        ["reparacion_completada"] = "aprobado",
        ["listo_para_retirar"] = "listo_para_retirar",
        ["presupuesto_rechazado"] = "devolucion_sin_reparar",
        ["irreparable"] = "devolucion_sin_reparar",
        ["entregado"] = "entregado",
        ["cancelado"] = "cancelado",
    };

    [Fact]
    public async Task Convierte_los_estados_viejos_graba_el_plazo_de_retiro_y_marca_los_presupuestos_como_enviados()
    {
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?> { ["Database:MigrateOnStartup"] = "false" });
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        await migrador.MigrateAsync(MigracionAnterior);
        var conexion = db.Database.GetConnectionString()!;

        var local = LocalesDeSistema.PrincipalId;
        var clienteId = Guid.NewGuid();
        var equipoId = Guid.NewGuid();
        var ids = Mapeo.Keys.ToDictionary(estado => estado, _ => Guid.NewGuid());
        var versionId = Guid.NewGuid();
        var creadaEn = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        var entroAListo = new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
        var entroARechazado = new DateTimeOffset(2026, 11, 21, 15, 30, 0, TimeSpan.Zero);

        var sql = new StringBuilder();
        sql.Append($"""
            INSERT INTO clientes (id, local_id, nombre, apellido, telefono, telefono_normalizado, creado_en)
            VALUES ('{clienteId}', '{local}', 'Ana', 'Pérez', '3498 111111', '3498111111', now());
            INSERT INTO dispositivos (id, local_id, cliente_id, marca, modelo, creado_en)
            VALUES ('{equipoId}', '{local}', '{clienteId}', 'Apple', 'iPhone 13', now());
            """);
        foreach (var (estado, id) in ids)
        {
            sql.Append($"""
                INSERT INTO ordenes_reparacion (id, local_id, cliente_id, dispositivo_id, problema_informado, tipos_reparacion, estado, creado_en)
                VALUES ('{id}', '{local}', '{clienteId}', '{equipoId}', 'No carga', ARRAY['pantalla'], '{estado}', '{creadaEn:O}');
                """);
        }

        // Historial: "listo para retirar" tiene dos entradas (vale la última); "presupuesto rechazado", una; "irreparable", ninguna.
        sql.Append($$"""
            INSERT INTO auditoria (id, local_id, entidad, entidad_id, accion, usuario_id, fecha, cambios) VALUES
            ('{{Guid.NewGuid()}}', '{{local}}', 'reparacion', '{{ids["listo_para_retirar"]}}', 'estado_cambiado', NULL, '{{entroAListo.AddDays(-5):O}}',
             '[{"Campo":"estado","Anterior":"reparacion_completada","Nuevo":"listo_para_retirar"}]'::jsonb),
            ('{{Guid.NewGuid()}}', '{{local}}', 'reparacion', '{{ids["listo_para_retirar"]}}', 'estado_cambiado', NULL, '{{entroAListo:O}}',
             '[{"Campo":"estado","Anterior":"reparacion_completada","Nuevo":"listo_para_retirar"}]'::jsonb),
            ('{{Guid.NewGuid()}}', '{{local}}', 'reparacion', '{{ids["presupuesto_rechazado"]}}', 'estado_cambiado', NULL, '{{entroARechazado:O}}',
             '[{"Campo":"estado","Anterior":"esperando_aprobacion","Nuevo":"presupuesto_rechazado"}]'::jsonb);
            INSERT INTO versiones_presupuesto (id, local_id, orden_id, numero, total, creado_en, items)
            VALUES ('{{versionId}}', '{{local}}', '{{ids["presupuesto_enviado"]}}', 1, 1000, '{{creadaEn:O}}', '[]'::jsonb);
            """);
        await EjecutarAsync(conexion, sql.ToString());

        await migrador.MigrateAsync();

        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        var ordenes = new Dictionary<Guid, (string Estado, DateTimeOffset? Plazo)>();
        await using (var comando = new NpgsqlCommand("SELECT id, estado, plazo_retiro_desde FROM ordenes_reparacion", npgsql))
        await using (var lector = await comando.ExecuteReaderAsync())
        {
            while (await lector.ReadAsync())
            {
                ordenes[lector.GetGuid(0)] = (
                    lector.GetString(1),
                    lector.IsDBNull(2) ? null : lector.GetFieldValue<DateTimeOffset>(2));
            }
        }

        foreach (var (viejo, nuevo) in Mapeo)
        {
            Assert.Equal(nuevo, ordenes[ids[viejo]].Estado);
        }

        // Plazo de retiro: desde la última vez que entró al estado según el historial; si no hay historial, la hora de la
        // migración. Solo en listo para retirar y devolución sin reparar.
        Assert.Equal(entroAListo, ordenes[ids["listo_para_retirar"]].Plazo);
        Assert.Equal(entroARechazado, ordenes[ids["presupuesto_rechazado"]].Plazo);
        var sinHistorial = ordenes[ids["irreparable"]].Plazo;
        Assert.NotNull(sinHistorial);
        Assert.InRange(sinHistorial.Value, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1));
        Assert.All(
            Mapeo.Where(m => m.Value is not ("listo_para_retirar" or "devolucion_sin_reparar")),
            m => Assert.Null(ordenes[ids[m.Key]].Plazo));

        // Los presupuestos que ya existían los veía el cliente: quedan enviados (con su fecha de creación).
        await using (var comando = new NpgsqlCommand($"SELECT enviada_en FROM versiones_presupuesto WHERE id = '{versionId}'", npgsql))
        {
            // Npgsql devuelve timestamptz como DateTime en UTC.
            Assert.Equal(creadaEn.UtcDateTime, (DateTime)(await comando.ExecuteScalarAsync())!);
        }

        // El historial conserva los códigos viejos (el frontend los muestra con su nombre de antes).
        await using (var comando = new NpgsqlCommand(
            """SELECT count(*) FROM auditoria WHERE cambios @> '[{"Nuevo":"presupuesto_rechazado"}]'::jsonb""", npgsql))
        {
            Assert.Equal(1L, (long)(await comando.ExecuteScalarAsync())!);
        }

        // Permisos: los retirados ya no existen y cada rol tiene los nuevos que le corresponden.
        var permisos = new List<(Guid Rol, string Permiso)>();
        await using (var comando = new NpgsqlCommand("SELECT rol_id, permiso_codigo FROM roles_permisos", npgsql))
        await using (var lector = await comando.ExecuteReaderAsync())
        {
            while (await lector.ReadAsync())
            {
                permisos.Add((lector.GetGuid(0), lector.GetString(1)));
            }
        }

        Assert.DoesNotContain(permisos, p => p.Permiso is "reparaciones.cambiar_estado" or "reparaciones.entregar");
        Assert.Contains((RolesDeSistema.RecepcionVentasId, Permisos.ReparacionesRecepcion), permisos);
        Assert.Contains((RolesDeSistema.TecnicoId, Permisos.ReparacionesTrabajoTecnico), permisos);
        Assert.DoesNotContain((RolesDeSistema.RecepcionVentasId, Permisos.ReparacionesCancelar), permisos);
        Assert.DoesNotContain((RolesDeSistema.TecnicoId, Permisos.ReparacionesCancelar), permisos);
        foreach (var rol in new[] { RolesDeSistema.AdministradorId, RolesDeSistema.Admin2Id, RolesDeSistema.GestionId })
        {
            Assert.Contains((rol, Permisos.ReparacionesRecepcion), permisos);
            Assert.Contains((rol, Permisos.ReparacionesTrabajoTecnico), permisos);
            Assert.Contains((rol, Permisos.ReparacionesCancelar), permisos);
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
