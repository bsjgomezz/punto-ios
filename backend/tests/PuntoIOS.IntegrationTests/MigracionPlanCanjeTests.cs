using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Canjes.Puertos;
using PuntoIOS.Domain.Canjes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>PlanCanje</c>: los permisos de canje llegan a Administrador, Admin2, Gestión y Recepción/Ventas (por la
/// siembra) y una sola vez al rol "Gestión" creado a mano (por el bloque de datos); el Técnico no los recibe. Además, el
/// repositorio guarda y lee las ofertas y las imágenes (columnas JSON) y filtra las ofertas con el plazo finalizado.
/// </summary>
public class MigracionPlanCanjeTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261219110756_CostoEnLineasDeVenta";
    private const string MigracionProbada = "PlanCanje";
    private static readonly Guid GestionPropiaId = Guid.Parse("0195a000-0000-7000-8000-0000000000dd");
    private static readonly DateTimeOffset Ahora = DateTimeOffset.Parse("2026-12-20T15:00:00Z");

    [Fact]
    public async Task Los_permisos_de_canje_llegan_a_admin_admin2_gestion_recepcion_y_al_gestion_hecho_a_mano()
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
                ('{{GestionPropiaId}}', ' GESTIÓN ', 'gestion', 'Creado por el dueño', false);
            """);

        await migrador.MigrateAsync(MigracionProbada);

        string[] nuevos = ["canjes.gestionar", "canjes.ver"];
        foreach (var rol in new[]
        {
            RolesDeSistema.AdministradorId, RolesDeSistema.Admin2Id, RolesDeSistema.GestionId,
            RolesDeSistema.RecepcionVentasId, GestionPropiaId,
        })
        {
            Assert.Superset(new HashSet<string>(nuevos), (await PermisosAsync(conexion, rol)).ToHashSet());
        }

        Assert.DoesNotContain("canjes.ver", await PermisosAsync(conexion, RolesDeSistema.TecnicoId));
        Assert.Equal(nuevos, await PermisosAsync(conexion, GestionPropiaId));

        // Down: los permisos salen de todos los roles y del catálogo, y la tabla desaparece.
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Empty(await PermisosAsync(conexion, GestionPropiaId));
        Assert.Equal(0L, (long)(await EscalarAsync(conexion, "SELECT count(*) FROM permisos WHERE codigo LIKE 'canjes.%'"))!);
        Assert.Equal(0L, (long)(await EscalarAsync(
            conexion, "SELECT count(*) FROM information_schema.tables WHERE table_name = 'solicitudes_canje'"))!);

        // Y vuelve a subir sin duplicar nada.
        await migrador.MigrateAsync(MigracionProbada);
        Assert.Equal(nuevos, await PermisosAsync(conexion, GestionPropiaId));
    }

    [Fact]
    public async Task El_repositorio_guarda_y_lee_ofertas_imagenes_y_filtra_el_plazo_finalizado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var ct = CancellationToken.None;
        Guid cuentaId;
        Guid solicitudId;

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var repo = scope.ServiceProvider.GetRequiredService<ICanjeRepositorio>();
            var cuenta = CuentaCliente.Crear("uid-canje", "canje@x.com", true, "Ana Firebase", Ahora);
            cuenta.ActualizarPerfil("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe", Ahora);
            db.CuentasCliente.Add(cuenta);
            await db.SaveChangesAsync(ct);
            cuentaId = cuenta.Id;

            var numero = await repo.ReservarNumeroAsync(ct);
            var solicitud = SolicitudDeCanje.Crear(
                LocalesDeSistema.PrincipalId,
                numero,
                cuenta,
                new DatosDeCanje("iphone_13", "128 GB", 87, "35 693803-5643809", false, null),
                [
                    new ImagenNuevaDeCanje(TiposDeImagenDeCanje.Historial, "png", "image/png", 2_000),
                    new ImagenNuevaDeCanje(TiposDeImagenDeCanje.Foto, "jpg", "image/jpeg", 3_000),
                    new ImagenNuevaDeCanje(TiposDeImagenDeCanje.Foto, "webp", "image/webp", 4_000),
                ],
                (Guid.NewGuid(), new string('x', 400)),
                Ahora);
            solicitud.Ofertar(450_000m, "Con caja", new DateOnly(2026, 12, 22), null, Ahora);
            repo.Agregar(solicitud);
            await repo.GuardarCambiosAsync(ct);
            solicitudId = solicitud.Id;
        }

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<ICanjeRepositorio>();
            var leida = await repo.ObtenerDeLaCuentaAsync(solicitudId, cuentaId, ct);

            Assert.NotNull(leida);
            Assert.Equal(new DateOnly(2026, 12, 22), leida!.Ofertas.Single().PlazoHasta);
            Assert.Equal(450_000m, leida.Ofertas.Single().Monto);
            Assert.Equal(3, leida.Imagenes.Count);
            Assert.Equal([0, 1, 2], leida.Imagenes.OrderBy(i => i.Orden).Select(i => i.Orden));
            Assert.Equal("356938035643809", leida.Imei);
            Assert.Equal(SolicitudDeCanje.LargoMaximoCelularInteresNombre, leida.CelularInteresNombre!.Length);
            Assert.Null(await repo.ObtenerDeLaCuentaAsync(solicitudId, Guid.NewGuid(), ct));
            Assert.Equal(1, await repo.ContarAbiertasAsync(cuentaId, ct));
            Assert.Single((await repo.ListarDeLaCuentaAsync(cuentaId, new PageRequest(1, 20), ct)).Items);

            var vencidas = await repo.ListarAsync(
                new FiltroDeCanjes([EstadosDeCanje.Cotizada], true, new DateOnly(2026, 12, 23), null), new PageRequest(1, 20), ct);
            Assert.Single(vencidas.Items);
            Assert.Empty((await repo.ListarAsync(
                new FiltroDeCanjes([EstadosDeCanje.Cotizada], true, new DateOnly(2026, 12, 22), null), new PageRequest(1, 20), ct)).Items);
            Assert.Single((await repo.ListarAsync(
                new FiltroDeCanjes(null, false, default, "5643809"), new PageRequest(1, 20), ct)).Items);
            Assert.Empty((await repo.ListarAsync(
                new FiltroDeCanjes([EstadosDeCanje.Nueva], false, default, null), new PageRequest(1, 20), ct)).Items);

            // Bloqueos dentro de la transacción.
            await repo.EjecutarEnTransaccionAsync(async c =>
            {
                await repo.BloquearCuentaAsync(cuentaId, c);
                await repo.BloquearSolicitudAsync(solicitudId, c);
                var bloqueada = await repo.ObtenerPorIdAsync(solicitudId, c);
                bloqueada!.Rechazar(1, Ahora);
                await repo.GuardarCambiosAsync(c);
                return true;
            }, ct);
        }

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<ICanjeRepositorio>();
            var leida = await repo.ObtenerPorIdAsync(solicitudId, ct);
            Assert.Equal(EstadosDeCanje.Rechazada, leida!.Estado);
            Assert.Equal(RespuestasDeOferta.Rechazada, leida.Ofertas.Single().Respuesta);
            Assert.Equal(0, await repo.ContarAbiertasAsync(cuentaId, ct));
        }
    }

    private static async Task<List<string>> PermisosAsync(string conexion, Guid rolId)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(
            "SELECT permiso_codigo FROM roles_permisos WHERE rol_id = @id AND permiso_codigo LIKE 'canjes.%' ORDER BY permiso_codigo COLLATE \"C\"",
            npgsql);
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
