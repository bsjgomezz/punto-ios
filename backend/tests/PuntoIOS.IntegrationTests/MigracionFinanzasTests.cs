using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Compras;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;
using PuntoIOS.Infrastructure.Persistence.Migrations;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>S31FinanzasCuentasYMovimientos</c> sobre una base con datos reales (cargados con la API): Down borra el libro,
/// las cuentas y los permisos (de todos los roles); Up vuelve a sembrar las cuentas y la carga histórica reconstruye los mismos
/// movimientos que escribieron los casos de uso (misma cuenta, tipo, categoría, monto, origen, fecha y descripción), sin
/// duplicar si corre otra vez; y los roles creados a mano reciben los permisos por nombre normalizado.
/// </summary>
public class MigracionFinanzasTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261215161602_VentaDeMostrador";

    private static readonly Guid GestionPropiaId = Guid.Parse("0195a000-0000-7000-8000-0000000000d1");
    private static readonly Guid RecepcionPropiaId = Guid.Parse("0195a000-0000-7000-8000-0000000000d2");
    private static readonly Guid OtroRolId = Guid.Parse("0195a000-0000-7000-8000-0000000000d3");

    private sealed record Fila(string Cuenta, string Tipo, string Categoria, decimal Monto, string Origen, Guid OrigenId, DateTimeOffset Fecha, string? Descripcion);

    [Fact]
    public async Task Down_y_up_reconstruyen_el_libro_desde_los_cobros_y_asignan_los_permisos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        // Cobros de todos los orígenes con carga histórica, con métodos que caen en las tres cuentas.
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 45_000m, "efectivo");
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 12_500.50m, "tarjeta_debito");
        var sinCobro = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, sinCobro.Id, "devolucion_sin_reparar");
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.EntregarAsync(admin, sinCobro.Id, null, null, null)).StatusCode);

        var vendido = await AyudasFinanzas.CelularDisponibleAsync(admin, "355260181590838");
        await AyudasFinanzas.ReservarAsync(admin, vendido.Id, 180_000m, "mercado_pago");
        await AyudasFinanzas.VenderCelularAsync(api, admin, vendido.Id, 900_000m, "transferencia_bancaria");
        var sinReserva = await AyudasFinanzas.CelularDisponibleAsync(admin, "353909960308240");
        await AyudasFinanzas.VenderCelularAsync(api, admin, sinReserva.Id, 850_000m, "efectivo");
        var devuelto = await AyudasFinanzas.CelularDisponibleAsync(admin, "350166131860913");
        var reservaDevuelta = await AyudasFinanzas.ReservarAsync(admin, devuelto.Id, 50_000m, "efectivo");
        await admin.PostAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/{devuelto.Id}/reserva/cancelar", new CancelarReservaRequest("No vino"));
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/reservas/{reservaDevuelta}/sena", new DecidirSenaRequest("devuelta")))
                .StatusCode);

        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda MagSafe", stockInicial: 10);
        await AyudasFinanzas.VentaMostradorAsync(admin, variante, 1, "efectivo");
        var anulada = await AyudasFinanzas.VentaMostradorAsync(admin, variante, 2, "mercado_pago");
        Assert.Equal(HttpStatusCode.OK, (await AyudasFinanzas.AnularMostradorAsync(admin, anulada.Id)).StatusCode);

        // Una compra pagada: no tiene carga histórica (antes de S31 no había pago), así que no se compara.
        var proveedor = await AyudasCompras.ProveedorAsync(admin, "Distribuidora Rosario");
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(
            AyudasCompras.RutaCompras,
            new RegistrarCompraRequest(proveedor, [new ItemDeCompraRequest(variante, 1, 100m)], CuentaPagoId: banco))).StatusCode);

        var escritos = (await FilasAsync(api)).Where(f => f.Origen != OrigenesDeMovimientoDeDinero.Compra).ToList();
        Assert.Equal(10, escritos.Count); // 2 reparaciones, 2 señas, 1 devolución, 2 ventas de celular, 2 mostrador + 1 anulación

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        var conexion = db.Database.GetConnectionString()!;

        // Down: sin tablas de finanzas ni permisos nuevos (en ningún rol, tampoco los que se asignaron a mano).
        await EjecutarAsync(conexion, $"INSERT INTO roles_permisos (rol_id, permiso_codigo) VALUES ('{RolesDeSistema.TecnicoId}', 'finanzas.ver')");
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Equal(0L, await EscalarAsync(
            conexion,
            "SELECT count(*) FROM information_schema.tables WHERE table_name IN ('cuentas_dinero', 'cuentas_metodos_pago', 'movimientos_dinero')"));
        Assert.Equal(0L, await EscalarAsync(
            conexion, "SELECT count(*) FROM permisos WHERE codigo LIKE 'finanzas.%' OR codigo = 'caja.operar'"));

        // Roles creados a mano antes de S31 (el dueño renombró el "Gestión" de sistema y creó el suyo).
        await EjecutarAsync(conexion, $$"""
            UPDATE roles SET nombre = 'Gestión anterior', nombre_normalizado = 'gestion anterior' WHERE id = '{{RolesDeSistema.GestionId}}';
            INSERT INTO roles (id, nombre, nombre_normalizado, descripcion, es_de_sistema) VALUES
                ('{{GestionPropiaId}}', ' GESTIÓN ', 'gestion', 'Creado por el dueño', false),
                ('{{RecepcionPropiaId}}', 'Recepción', 'recepcion', 'Creado por el dueño', false),
                ('{{OtroRolId}}', 'Recepción Época', 'recepcion epoca', 'Otro rol a medida', false);
            """);

        // Up: siembra las cuentas, asigna permisos y reconstruye el libro.
        await migrador.MigrateAsync();
        Assert.Equal(escritos, await FilasAsync(api));

        // Sembrado como el dominio.
        var mapa = await AyudasCompras.EnLaBaseAsync(api, d =>
            (from m in d.CuentasMetodosDePago
             join c in d.CuentasDeDinero on m.CuentaId equals c.Id
             select new { m.MetodoPago, c.Codigo }).ToDictionaryAsync(x => x.MetodoPago, x => x.Codigo));
        Assert.Equal(
            CuentasDeDineroPorDefecto.CuentaPorMetodo.OrderBy(x => x.Key, StringComparer.Ordinal),
            mapa.OrderBy(x => x.Key, StringComparer.Ordinal));

        // La carga histórica es idempotente (y lo mismo la siembra de cuentas).
        await EjecutarAsync(conexion, S31FinanzasCuentasYMovimientos.SembrarCuentasSql);
        await EjecutarAsync(conexion, S31FinanzasCuentasYMovimientos.CargaHistoricaSql);
        Assert.Equal(escritos, await FilasAsync(api));
        Assert.Equal(3L, await EscalarAsync(conexion, "SELECT count(*) FROM cuentas_dinero"));

        // Permisos: Gestión (sistema y a mano) ve, carga gastos y opera la caja, sin retiros; Recepción opera la caja; el
        // resto de los roles a medida, nada.
        string[] deGestion = ["caja.operar", "finanzas.gastos", "finanzas.ver"];
        Assert.Equal(deGestion, await PermisosNuevosAsync(conexion, GestionPropiaId));
        Assert.Equal(deGestion, await PermisosNuevosAsync(conexion, RolesDeSistema.GestionId));
        Assert.Equal(["caja.operar"], await PermisosNuevosAsync(conexion, RecepcionPropiaId));
        Assert.Equal(["caja.operar"], await PermisosNuevosAsync(conexion, RolesDeSistema.RecepcionVentasId));
        Assert.Empty(await PermisosNuevosAsync(conexion, OtroRolId));
        Assert.Empty(await PermisosNuevosAsync(conexion, RolesDeSistema.TecnicoId));
        string[] todos = ["caja.operar", "finanzas.gastos", "finanzas.retiros", "finanzas.ver"];
        Assert.Equal(todos, await PermisosNuevosAsync(conexion, RolesDeSistema.AdministradorId));
        Assert.Equal(todos, await PermisosNuevosAsync(conexion, RolesDeSistema.Admin2Id));
        Assert.Equal(4L, await EscalarAsync(
            conexion, "SELECT count(*) FROM permisos WHERE (codigo LIKE 'finanzas.%' OR codigo = 'caja.operar') AND descripcion <> ''"));
    }

    private static Task<List<Fila>> FilasAsync(TestApi api) =>
        AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            var cuentas = await db.CuentasDeDinero.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Codigo);
            var movimientos = await db.MovimientosDeDinero.AsNoTracking().ToListAsync();
            return movimientos
                .Select(m => new Fila(cuentas[m.CuentaId], m.Tipo, m.Categoria, m.Monto, m.Origen, m.OrigenId, m.Fecha, m.Descripcion))
                .OrderBy(f => f.Origen, StringComparer.Ordinal).ThenBy(f => f.OrigenId).ThenBy(f => f.Tipo, StringComparer.Ordinal)
                .ToList();
        });

    private static async Task<List<string>> PermisosNuevosAsync(string conexion, Guid rolId)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT permiso_codigo FROM roles_permisos
            WHERE rol_id = @id AND (permiso_codigo LIKE 'finanzas.%' OR permiso_codigo = 'caja.operar')
            ORDER BY permiso_codigo COLLATE "C"
            """,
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

    private static async Task<long> EscalarAsync(string conexion, string sql)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, npgsql);
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task EjecutarAsync(string conexion, string sql)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, npgsql);
        await comando.ExecuteNonQueryAsync();
    }
}
