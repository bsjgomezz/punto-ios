using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>PagoPorTransferencia</c> sobre una base con pedidos en todos los estados: quedan por WhatsApp, sin pagar y
/// sin comprobantes, con su propio vencimiento; <c>tienda.configurar</c> es solo de Administrador y Admin2. Además, el
/// repositorio guarda los comprobantes en orden, los datos bancarios del local y no da por vencido un pago en curso.
/// </summary>
public class MigracionPagoPorTransferenciaTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261220210937_PlanCanje";
    private const string MigracionProbada = "PagoPorTransferencia";
    private static readonly Guid GestionPropiaId = Guid.Parse("0195a000-0000-7000-8000-0000000000dd");
    private static readonly DateTimeOffset Ahora = DateTimeOffset.Parse("2026-12-20T15:00:00Z");
    private static readonly PageRequest Pagina = new(1, 20);

    [Fact]
    public async Task Los_pedidos_existentes_quedan_por_whatsapp_sin_pagar_y_sin_comprobantes()
    {
        using var api = await CrearSinMigrarAsync();
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        await migrador.MigrateAsync(MigracionAnterior);
        var conexion = db.Database.GetConnectionString()!;

        string[] estados =
            [EstadosDePedido.Pendiente, EstadosDePedido.Preparado, EstadosDePedido.Entregado, EstadosDePedido.Cancelado];
        await InsertarPedidosViejosAsync(conexion, estados);

        await migrador.MigrateAsync(); // hasta la última: abajo se lee con el modelo de hoy

        var pedidos = await db.PedidosTienda.AsNoTracking().OrderBy(p => p.Numero).ToListAsync();
        Assert.Equal(estados, pedidos.Select(p => p.Estado));
        Assert.All(pedidos, pedido =>
        {
            Assert.Equal((FormasDePago.Whatsapp, EstadosDePago.SinPagar), (pedido.FormaDePago, pedido.EstadoDePago));
            Assert.Empty(pedido.Comprobantes);
            Assert.Null(pedido.MedioDePago);
            Assert.Null(pedido.PagadoEn);
            Assert.Null(pedido.PagoRegistradoPorUsuarioId);
            Assert.Null(pedido.DevueltoEn);
            Assert.Null(pedido.DevueltoPorUsuarioId);
            Assert.Equal(Ahora.AddHours(48), pedido.VenceEn); // conserva su reserva de 48 horas
            Assert.Single(pedido.Items);
        });
        Assert.Equal(4L, await EscalarAsync(conexion, "SELECT count(*) FROM pedidos_tienda WHERE comprobantes = '[]'"));

        var local = await db.Locales.AsNoTracking().SingleAsync(l => l.Id == LocalesDeSistema.PrincipalId);
        Assert.Null(local.DatosParaTransferir);

        // Un pedido viejo pendiente se puede pagar por transferencia después de migrar.
        var pendiente = await db.PedidosTienda.SingleAsync(p => p.Estado == EstadosDePedido.Pendiente);
        pendiente.InformarPago(Comprobante(pendiente, "pdf", "application/pdf", 1_000), Ahora.AddHours(40));
        await db.SaveChangesAsync();
        Assert.Equal(1L, await EscalarAsync(
            conexion, "SELECT count(*) FROM pedidos_tienda WHERE jsonb_array_length(comprobantes) = 1 AND estado_de_pago = 'informado'"));

        // Down quita las columnas sin perder pedidos, y vuelve a subir.
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Equal(4L, await EscalarAsync(conexion, "SELECT count(*) FROM pedidos_tienda"));
        Assert.Equal(0L, await EscalarAsync(
            conexion,
            "SELECT count(*) FROM information_schema.columns WHERE column_name IN ('estado_de_pago', 'comprobantes', 'transferencia_cbu')"));
        await migrador.MigrateAsync(MigracionProbada);
        Assert.Equal(4L, await EscalarAsync(conexion, "SELECT count(*) FROM pedidos_tienda WHERE estado_de_pago = 'sin_pagar'"));
    }

    [Fact]
    public async Task Tienda_configurar_es_solo_de_administrador_y_admin2()
    {
        using var api = await CrearSinMigrarAsync();
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        await migrador.MigrateAsync(MigracionAnterior);
        var conexion = db.Database.GetConnectionString()!;
        await EjecutarAsync(conexion, $$"""
            UPDATE roles SET nombre = 'Gestión anterior', nombre_normalizado = 'gestion anterior' WHERE id = '{{RolesDeSistema.GestionId}}';
            INSERT INTO roles (id, nombre, nombre_normalizado, descripcion, es_de_sistema) VALUES
                ('{{GestionPropiaId}}', 'Gestión', 'gestion', 'Creado por el dueño', false);
            """);

        await migrador.MigrateAsync(MigracionProbada);

        Assert.Contains("tienda.configurar", await PermisosAsync(conexion, RolesDeSistema.AdministradorId));
        Assert.Contains("tienda.configurar", await PermisosAsync(conexion, RolesDeSistema.Admin2Id));
        Assert.DoesNotContain("tienda.configurar", await PermisosAsync(conexion, RolesDeSistema.GestionId));
        Assert.DoesNotContain("tienda.configurar", await PermisosAsync(conexion, RolesDeSistema.RecepcionVentasId));
        Assert.DoesNotContain("tienda.configurar", await PermisosAsync(conexion, RolesDeSistema.TecnicoId));
        Assert.DoesNotContain("tienda.configurar", await PermisosAsync(conexion, GestionPropiaId));

        // Down también funciona si el dueño le dio el permiso a otro rol desde el panel.
        await EjecutarAsync(
            conexion, $"INSERT INTO roles_permisos (rol_id, permiso_codigo) VALUES ('{GestionPropiaId}', 'tienda.configurar')");
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Equal(0L, await EscalarAsync(conexion, "SELECT count(*) FROM permisos WHERE codigo = 'tienda.configurar'"));
    }

    [Fact]
    public async Task El_repositorio_no_lista_como_vencidos_los_pedidos_con_pago_informado_o_pagado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var ct = CancellationToken.None;
        await using var scope = api.Servicios.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
        var cuenta = await CrearCuentaAsync(scope.ServiceProvider);

        var sinPagar = await AgregarPedidoAsync(repo, cuenta);
        var informado = await AgregarPedidoAsync(repo, cuenta);
        informado.InformarPago(Comprobante(informado, "png", "image/png", 2_000), Ahora);
        var pagado = await AgregarPedidoAsync(repo, cuenta);
        pagado.RegistrarPago(MediosDePago.Efectivo, null, Ahora);
        var rechazado = await AgregarPedidoAsync(repo, cuenta);
        rechazado.InformarPago(Comprobante(rechazado, "png", "image/png", 2_000), Ahora);
        rechazado.RechazarComprobante("No se ve el monto", null, Ahora);
        await repo.GuardarCambiosAsync(ct);

        var vencidos = await repo.ListarVencidosAsync(Ahora.AddHours(13), 10, ct);

        Assert.Equal(new[] { sinPagar.Id, rechazado.Id }.Order(), vencidos.Order());
        Assert.Empty(await repo.ListarVencidosAsync(Ahora.AddHours(11), 10, ct));

        var informados = await repo.ListarAsync(new FiltroDePedidos(null, null, [EstadosDePago.Informado]), Pagina, ct);
        Assert.Equal(informado.Id, Assert.Single(informados.Items).Id);
        Assert.Equal(4, (await repo.ListarAsync(new FiltroDePedidos(null, null), Pagina, ct)).TotalCount);
    }

    [Fact]
    public async Task El_repositorio_guarda_los_comprobantes_en_orden_con_su_revision_y_la_devolucion()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var ct = CancellationToken.None;
        var usuarioId = Guid.NewGuid();
        Guid pedidoId;
        ComprobanteDePago primero;
        ComprobanteDePago segundo;

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
            var pedido = await AgregarPedidoAsync(repo, await CrearCuentaAsync(scope.ServiceProvider));
            pedidoId = pedido.Id;
            primero = Comprobante(pedido, "jpg", "image/jpeg", 3_000);
            segundo = Comprobante(pedido, "pdf", "application/pdf", 4_000);
            await repo.GuardarCambiosAsync(ct);
        }

        // Cada paso en su propia unidad de trabajo, como lo hacen los casos de uso.
        await CambiarAsync(api, pedidoId, p => p.InformarPago(primero, Ahora.AddHours(1)));
        await CambiarAsync(api, pedidoId, p => p.RechazarComprobante("No se ve el monto", usuarioId, Ahora.AddHours(2)));
        await CambiarAsync(api, pedidoId, p => p.InformarPago(segundo, Ahora.AddHours(3)));
        await CambiarAsync(api, pedidoId, p => p.ConfirmarPago(usuarioId, Ahora.AddHours(4)));

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var leido = (await scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>().ObtenerPorIdAsync(pedidoId, ct))!;
            Assert.Equal(
                [
                    primero with
                    {
                        Estado = EstadosDeComprobante.Rechazado, MotivoRechazo = "No se ve el monto",
                        RevisadoEn = Ahora.AddHours(2), RevisadoPorUsuarioId = usuarioId,
                    },
                    segundo with
                    {
                        Estado = EstadosDeComprobante.Aceptado, RevisadoEn = Ahora.AddHours(4), RevisadoPorUsuarioId = usuarioId,
                    },
                ],
                leido.Comprobantes);
            Assert.Equal(
                (FormasDePago.Transferencia, EstadosDePago.Pagado, MediosDePago.Transferencia),
                (leido.FormaDePago, leido.EstadoDePago, leido.MedioDePago));
            Assert.Equal((Ahora.AddHours(4), usuarioId), (leido.PagadoEn, leido.PagoRegistradoPorUsuarioId));
        }

        await CambiarAsync(api, pedidoId, p => p.Cancelar(OrigenesDeCancelacion.Local, "Sin stock", usuarioId, Ahora.AddHours(5)));
        await CambiarAsync(api, pedidoId, p => p.RegistrarDevolucion(usuarioId, Ahora.AddHours(6)));

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var leido = (await scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>().ObtenerPorIdAsync(pedidoId, ct))!;
            Assert.Equal(EstadosDePago.Devuelto, leido.EstadoDePago);
            Assert.Equal((Ahora.AddHours(6), usuarioId), (leido.DevueltoEn, leido.DevueltoPorUsuarioId));
        }
    }

    [Fact]
    public async Task El_repositorio_trae_el_local_para_editar_sus_datos_bancarios()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var ct = CancellationToken.None;
        var datos = new DatosParaTransferir(
            "punto.ios.tienda", "2850590940090418135201", "Punto iOS", "Banco Macro", "20123456786");

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
            var local = await repo.ObtenerLocalAsync(LocalesDeSistema.PrincipalId, ct);
            Assert.Equal(5, local!.CambiarDatosParaTransferir(datos).Count);
            await repo.GuardarCambiosAsync(ct);
            Assert.Null(await repo.ObtenerLocalAsync(Guid.NewGuid(), ct));
        }

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
            Assert.Equal(datos, (await repo.ObtenerLocalAsync(LocalesDeSistema.PrincipalId, ct))!.DatosParaTransferir);
        }
    }

    private Task<TestApi> CrearSinMigrarAsync() =>
        TestApi.CrearAsync(postgres, new Dictionary<string, string?> { ["Database:MigrateOnStartup"] = "false" });

    private static async Task<CuentaCliente> CrearCuentaAsync(IServiceProvider servicios)
    {
        var db = servicios.GetRequiredService<PuntoIosDbContext>();
        var cuenta = CuentaCliente.Crear("uid-pago", "pago@x.com", true, "Ana Firebase", Ahora);
        cuenta.ActualizarPerfil("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe", Ahora);
        db.CuentasCliente.Add(cuenta);
        await db.SaveChangesAsync();
        return cuenta;
    }

    private static async Task<PedidoDeTienda> AgregarPedidoAsync(IPedidoRepositorio repo, CuentaCliente cuenta)
    {
        var pedido = PedidoDeTienda.Crear(
            LocalesDeSistema.PrincipalId,
            await repo.ReservarNumeroAsync(CancellationToken.None),
            cuenta,
            TiposDeEntrega.Retiro,
            null,
            null,
            [ItemDePedido.Crear(Guid.NewGuid(), Guid.NewGuid(), "Funda", "Negra", 9_000m, 1)],
            Ahora,
            PedidoDeTienda.HorasDeReservaPorDefecto);
        repo.Agregar(pedido);
        return pedido;
    }

    private static ComprobanteDePago Comprobante(PedidoDeTienda pedido, string extension, string tipo, long tamano) =>
        ComprobanteDePago.Registrar(pedido.Id, extension, tipo, tamano, Ahora);

    private static async Task CambiarAsync(TestApi api, Guid pedidoId, Action<PedidoDeTienda> cambio)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
        cambio((await repo.ObtenerPorIdAsync(pedidoId, CancellationToken.None))!);
        await repo.GuardarCambiosAsync(CancellationToken.None);
    }

    /// <summary>Una cuenta con un pedido por estado, con las columnas de antes de la migración y 48 horas de reserva.</summary>
    private static async Task InsertarPedidosViejosAsync(string conexion, string[] estados)
    {
        var cuentaId = Guid.NewGuid();
        await EjecutarAsync(conexion, $$"""
            INSERT INTO cuentas_cliente (id, firebase_uid, email, email_verificado, creada_en, ultimo_ingreso_en)
            VALUES ('{{cuentaId}}', 'uid-viejo', 'viejo@x.com', true, '{{Ahora:O}}', '{{Ahora:O}}');
            """);
        for (var i = 0; i < estados.Length; i++)
        {
            await EjecutarAsync(conexion, $$"""
                INSERT INTO pedidos_tienda
                    (id, local_id, numero, cuenta_cliente_id, nombre_cliente, telefono_cliente, entrega, estado, total,
                     texto_busqueda, creado_en, vence_en, items)
                VALUES
                    ('{{Guid.NewGuid()}}', '{{LocalesDeSistema.PrincipalId}}', 'PED-00000{{i + 1}}', '{{cuentaId}}', 'Ana Pérez',
                     '3498123456', 'retiro', '{{estados[i]}}', 9000, 'ana', '{{Ahora:O}}', '{{Ahora.AddHours(48):O}}',
                     '[{"VarianteId":"{{Guid.NewGuid()}}","ProductoId":"{{Guid.NewGuid()}}","ProductoNombre":"Funda","VarianteNombre":"Negra","PrecioUnitario":9000,"Cantidad":1,"Subtotal":9000,"CostoUnitario":null}]');
                """);
        }
    }

    private static async Task<List<string>> PermisosAsync(string conexion, Guid rolId)
    {
        await using var npgsql = new NpgsqlConnection(conexion);
        await npgsql.OpenAsync();
        await using var comando = new NpgsqlCommand("SELECT permiso_codigo FROM roles_permisos WHERE rol_id = @id", npgsql);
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
