using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Migración <c>CompraDeIphones</c> sobre una base con pedidos en todos los estados, un carrito, un celular reservado con
/// seña y otros vendidos: solo agrega, nada de lo que había cambia y se puede seguir usando. Además, el repositorio guarda
/// juntos el pedido y la reserva del celular, y la base no admite un celular o una venta con dos orígenes.
/// </summary>
public class MigracionCompraDeIphonesTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigracionAnterior = "20261221231948_PagoPorTransferencia";
    private const string MigracionProbada = "CompraDeIphones";
    private static readonly DateTimeOffset Ahora = DateTimeOffset.Parse("2026-12-22T15:00:00Z");
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static readonly Guid CuentaViejaId = Guid.Parse("0195a000-0000-7000-8000-00000000c001");
    private static readonly Guid ClienteId = Guid.Parse("0195a000-0000-7000-8000-00000000c002");
    private static readonly Guid VarianteId = Guid.Parse("0195a000-0000-7000-8000-00000000c003");
    private static readonly Guid ConSenaId = Guid.Parse("0195a000-0000-7000-8000-00000000c011");
    private static readonly Guid VendidoConReservaId = Guid.Parse("0195a000-0000-7000-8000-00000000c012");
    private static readonly Guid VendidoDirectoId = Guid.Parse("0195a000-0000-7000-8000-00000000c013");

    /// <summary>Tablas con datos de antes y las columnas que la migración les agrega (no cuentan en la comparación).</summary>
    private static readonly (string Tabla, string ColumnaNueva)[] TablasConDatos =
    [
        ("pedidos_tienda", "celulares"),
        ("items_carrito", ""),
        ("celulares_en_venta", "reservado_por_pedido_id"),
        ("reservas_celular", ""),
        ("ventas_celular", "pedido_id"),
        ("variantes_producto", ""),
        ("cuentas_cliente", ""),
    ];

    [Fact]
    public async Task Lo_que_ya_existia_sigue_igual_despues_de_migrar()
    {
        using var api = await CrearSinMigrarAsync();
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var migrador = db.GetService<IMigrator>();
        await migrador.MigrateAsync(MigracionAnterior);
        var conexion = db.Database.GetConnectionString()!;
        await InsertarDatosViejosAsync(conexion);
        var antes = await FotografiarAsync(conexion);

        await migrador.MigrateAsync(MigracionProbada);

        Assert.Equal(antes, await FotografiarAsync(conexion));

        // El modelo de hoy se lee con todas las migraciones puestas.
        await migrador.MigrateAsync();
        var pedidos = await db.PedidosTienda.AsNoTracking().OrderBy(p => p.Numero).ToListAsync();
        Assert.Equal(
            [
                (EstadosDePedido.Pendiente, EstadosDePago.SinPagar),
                (EstadosDePedido.Pendiente, EstadosDePago.Informado),
                (EstadosDePedido.Preparado, EstadosDePago.Pagado),
                (EstadosDePedido.Entregado, EstadosDePago.Pagado),
                (EstadosDePedido.Cancelado, EstadosDePago.Devuelto),
            ],
            pedidos.Select(p => (p.Estado, p.EstadoDePago)));
        Assert.All(pedidos, pedido =>
        {
            Assert.Equal(2, pedido.Items.Count);
            Assert.All(pedido.Items, i => Assert.NotEqual(Guid.Empty, i.VarianteId));
            Assert.Empty(pedido.Celulares);
            Assert.Equal(3, pedido.CantidadDeUnidades);
        });
        Assert.Single(pedidos[1].Comprobantes);
        Assert.Equal(5L, await EscalarAsync(conexion, "SELECT count(*) FROM pedidos_tienda WHERE celulares = '[]'"));

        var conSena = await db.CelularesEnVenta.AsNoTracking().SingleAsync(c => c.Id == ConSenaId);
        Assert.Equal((EstadosDeCelular.Reservado, (Guid?)null), (conSena.Estado, conSena.ReservadoPorPedidoId));
        var ventas = await db.VentasCelular.AsNoTracking().ToListAsync();
        Assert.Equal(2, ventas.Count);
        Assert.All(ventas, venta => Assert.Null(venta.PedidoId));
        Assert.NotNull(ventas.Single(v => v.CelularId == VendidoConReservaId).ReservaId);
        Assert.Single(await db.ItemsCarrito.AsNoTracking().ToListAsync());
        Assert.Empty(await db.CelularesCarrito.AsNoTracking().ToListAsync());

        // Down quita lo agregado sin perder nada de lo que había, y vuelve a subir.
        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Equal(antes, await FotografiarAsync(conexion));
        Assert.Equal(0L, await EscalarAsync(
            conexion,
            """
            SELECT (SELECT count(*) FROM information_schema.tables WHERE table_name = 'celulares_carrito')
                 + (SELECT count(*) FROM information_schema.columns
                    WHERE (table_name, column_name) IN (('pedidos_tienda', 'celulares'),
                        ('celulares_en_venta', 'reservado_por_pedido_id'), ('ventas_celular', 'pedido_id')))
            """));
        await migrador.MigrateAsync(MigracionProbada);
        Assert.Equal(antes, await FotografiarAsync(conexion));
    }

    [Fact]
    public async Task Lo_que_ya_existia_se_puede_seguir_cambiando_despues_de_migrar()
    {
        using var api = await CrearSinMigrarAsync();
        string conexion;
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var migrador = db.GetService<IMigrator>();
            await migrador.MigrateAsync(MigracionAnterior);
            conexion = db.Database.GetConnectionString()!;
            await InsertarDatosViejosAsync(conexion);
            await migrador.MigrateAsync();
        }

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var pedidos = await db.PedidosTienda.OrderBy(p => p.Numero).ToListAsync();
            pedidos[0].Preparar(null, Ahora);
            pedidos[1].ConfirmarPago(null, Ahora);
            pedidos[2].Cancelar(OrigenesDeCancelacion.Local, "Sin stock", null, Ahora);

            // La reserva con seña de antes se sigue vendiendo a mano, sin pedido.
            var conSena = await db.CelularesEnVenta.SingleAsync(c => c.Id == ConSenaId);
            var reserva = await db.ReservasCelular.SingleAsync(r => r.CelularId == ConSenaId);
            db.VentasCelular.Add(VentaDeCelular.Vender(
                conSena, reserva, null, 500_000m, MetodosDePago.Efectivo, "30_dias", 300_000m, null, Ahora));
            await db.SaveChangesAsync();
        }

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var pedidos = await db.PedidosTienda.AsNoTracking().OrderBy(p => p.Numero).ToListAsync();
            Assert.Equal(
                [
                    (EstadosDePedido.Preparado, EstadosDePago.SinPagar),
                    (EstadosDePedido.Pendiente, EstadosDePago.Pagado),
                    (EstadosDePedido.Cancelado, EstadosDePago.ADevolver),
                ],
                pedidos.Take(3).Select(p => (p.Estado, p.EstadoDePago)));
            Assert.All(pedidos, p => Assert.Equal((2, 0), (p.Items.Count, p.Celulares.Count)));
            var venta = await db.VentasCelular.AsNoTracking().SingleAsync(v => v.CelularId == ConSenaId);
            Assert.NotNull(venta.ReservaId);
            Assert.Null(venta.PedidoId);
        }
    }

    [Fact]
    public async Task Un_pedido_con_la_columna_de_celulares_en_null_se_lee_y_se_puede_cambiar()
    {
        // La versión anterior de la API, si sigue atendiendo mientras se despliega esta, inserta pedidos sin la columna.
        using var api = await CrearSinMigrarAsync();
        string conexion;
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            await db.GetService<IMigrator>().MigrateAsync();
            conexion = db.Database.GetConnectionString()!;
            await InsertarDatosViejosAsync(conexion);
            Assert.Equal(5L, await EscalarAsync(conexion, "SELECT count(*) FROM pedidos_tienda WHERE celulares IS NULL"));

            // Una consulta sin seguimiento y otra con él.
            Assert.All(await db.PedidosTienda.AsNoTracking().ToListAsync(), p => Assert.Empty(p.Celulares));
            var pedido = await db.PedidosTienda.OrderBy(p => p.Numero).FirstAsync();
            Assert.Empty(pedido.Celulares);
            pedido.Preparar(null, Ahora);
            await db.SaveChangesAsync();
            pedido.InformarPago(ComprobanteDePago.Registrar(pedido.Id, "png", "image/png", 2_000, Ahora), Ahora);
            await db.SaveChangesAsync();
        }

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var pedido = await db.PedidosTienda.AsNoTracking().OrderBy(p => p.Numero).FirstAsync();
            Assert.Equal((EstadosDePedido.Preparado, EstadosDePago.Informado), (pedido.Estado, pedido.EstadoDePago));
            Assert.Equal((2, 0, 1), (pedido.Items.Count, pedido.Celulares.Count, pedido.Comprobantes.Count));
        }
    }

    [Fact]
    public async Task El_pedido_y_la_reserva_del_celular_se_guardan_juntos_y_se_releen()
    {
        using var api = await TestApi.CrearAsync(postgres);
        Guid pedidoId;
        Guid celularId;
        Guid fotoId;
        Guid quitadaId;

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
            var cuenta = await CrearCuentaAsync(db, "uid-iphone");
            var publicado = await CrearCelularAsync(db, "SERIE0001");
            var quitada = Foto(publicado, 0);
            quitada.Eliminar(null, Ahora);
            var portada = Foto(publicado, 1);
            db.FotosCelular.AddRange(quitada, portada, Foto(publicado, 2));
            await db.SaveChangesAsync();
            (celularId, fotoId, quitadaId) = (publicado.Id, portada.Id, quitada.Id);

            // Como lo hace el caso de uso: bloquear, leer seguido, crear el pedido y reservar en un solo guardado.
            pedidoId = await repo.EjecutarEnTransaccionAsync(async c =>
            {
                await repo.BloquearCuentaAsync(cuenta.Id, c);
                await repo.BloquearCelularesAsync([celularId, Guid.NewGuid()], c);
                var enTienda = Assert.Single(await repo.ObtenerCelularesAsync([celularId, Guid.NewGuid()], c)).Value;
                Assert.True(enTienda.SeVende);
                Assert.Equal(fotoId, enTienda.PortadaFotoId);
                var pedido = await AgregarPedidoAsync(repo, cuenta, CelularDePedido.Desde(enTienda.Celular, enTienda.PortadaFotoId));
                enTienda.Celular.ReservarParaPedido(pedido.Id);
                await repo.GuardarCambiosAsync(c);
                return pedido.Id;
            }, Ct);
        }

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
            var leido = (await repo.ObtenerPorIdAsync(pedidoId, Ct))!;
            Assert.Equal(
                new CelularDePedido(celularId, "Apple", "iPhone 13", "128 GB", "Azul", fotoId, 850_000m),
                Assert.Single(leido.Celulares));
            Assert.Empty(leido.Items);
            Assert.Equal(850_000m, leido.Total);

            var enTienda = (await repo.ObtenerCelularesAsync([celularId], Ct))[celularId];
            Assert.Equal((EstadosDeCelular.Reservado, (Guid?)leido.Id), (enTienda.Celular.Estado, enTienda.Celular.ReservadoPorPedidoId));
            Assert.Equal((false, true), (enTienda.SeVende, enTienda.SePuedeNombrar));

            // La foto del pedido se encuentra aunque la hayan quitado de la ficha; la de otro celular, no.
            Assert.Equal(fotoId, (await repo.ObtenerFotoDeCelularAsync(celularId, fotoId, Ct))?.Id);
            Assert.Equal(quitadaId, (await repo.ObtenerFotoDeCelularAsync(celularId, quitadaId, Ct))?.Id);
            Assert.Null(await repo.ObtenerFotoDeCelularAsync(Guid.NewGuid(), fotoId, Ct));

            var numeros = await scope.ServiceProvider.GetRequiredService<ICelularRepositorio>()
                .ObtenerNumerosDePedidoAsync([leido.Id, leido.Id, Guid.NewGuid()], Ct);
            Assert.Equal((leido.Id, leido.Numero), (Assert.Single(numeros).Key, numeros[leido.Id]));

            // Al entregar, la venta queda con el pedido y el celular deja de estar reservado.
            db.VentasCelular.Add(VentaDeCelular.VenderPorPedido(
                enTienda.Celular, leido.Id, null, 850_000m, MetodosDePago.Efectivo, "30_dias", null, null, Ahora));
            await db.SaveChangesAsync();
        }

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var venta = await db.VentasCelular.AsNoTracking().SingleAsync();
            Assert.Equal((celularId, (Guid?)pedidoId, (Guid?)null), (venta.CelularId, venta.PedidoId, venta.ReservaId));
            var vendido = await db.CelularesEnVenta.AsNoTracking().SingleAsync();
            Assert.Equal((EstadosDeCelular.Vendido, (Guid?)null), (vendido.Estado, vendido.ReservadoPorPedidoId));
        }
    }

    [Fact]
    public async Task La_base_no_admite_un_disponible_con_pedido_ni_una_venta_con_reserva_y_pedido()
    {
        using var api = await TestApi.CrearAsync(postgres);
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
        await InsertarDatosViejosAsync(db.Database.GetConnectionString()!);
        var cuenta = await db.CuentasCliente.SingleAsync(c => c.Id == CuentaViejaId);
        var celular = await CrearCelularAsync(db, "SERIE0001");
        var pedido = await AgregarPedidoAsync(repo, cuenta, CelularDePedido.Desde(celular, null));
        await db.SaveChangesAsync();

        db.Entry(celular).Property(c => c.ReservadoPorPedidoId).CurrentValue = pedido.Id;
        AssertCheck("CK_celulares_en_venta_reservado_por_pedido", await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync()));

        db.ChangeTracker.Clear();
        var venta = await db.VentasCelular.SingleAsync(v => v.CelularId == VendidoConReservaId);
        db.Entry(venta).Property(v => v.PedidoId).CurrentValue = pedido.Id;
        AssertCheck("CK_ventas_celular_un_origen", await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync()));
    }

    [Fact]
    public async Task Un_celular_no_se_repite_en_el_carrito_de_una_cuenta()
    {
        using var api = await TestApi.CrearAsync(postgres);
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
        var ana = await CrearCuentaAsync(db, "uid-ana");
        var beto = await CrearCuentaAsync(db, "uid-beto");
        var primero = await CrearCelularAsync(db, "SERIE0001");
        var segundo = await CrearCelularAsync(db, "SERIE0002");

        // El mismo celular puede estar en el carrito de dos cuentas: el carrito no reserva.
        repo.AgregarAlCarrito(CelularDeCarrito.Crear(ana.Id, segundo.Id, Ahora.AddMinutes(1)));
        repo.AgregarAlCarrito(CelularDeCarrito.Crear(ana.Id, primero.Id, Ahora));
        repo.AgregarAlCarrito(CelularDeCarrito.Crear(beto.Id, primero.Id, Ahora));
        await repo.GuardarCambiosAsync(Ct);

        var deAna = await repo.ListarCelularesDelCarritoAsync(ana.Id, Ct);
        Assert.Equal([primero.Id, segundo.Id], deAna.Select(c => c.CelularId));

        repo.AgregarAlCarrito(CelularDeCarrito.Crear(ana.Id, primero.Id, Ahora));
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => repo.GuardarCambiosAsync(Ct));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);

        db.ChangeTracker.Clear();
        repo.QuitarDelCarrito((await repo.ListarCelularesDelCarritoAsync(ana.Id, Ct))[0]);
        await repo.GuardarCambiosAsync(Ct);
        Assert.Equal(segundo.Id, Assert.Single(await repo.ListarCelularesDelCarritoAsync(ana.Id, Ct)).CelularId);
        Assert.Single(await repo.ListarCelularesDelCarritoAsync(beto.Id, Ct));
    }

    [Fact]
    public async Task Cuenta_sin_pagar_solo_los_de_pedidos_sin_el_pago_confirmado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var repo = scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>();
        var ana = await CrearCuentaAsync(db, "uid-ana");
        var beto = await CrearCuentaAsync(db, "uid-beto");

        await ReservarUnoAsync(db, repo, ana, "SERIE0001");
        var informado = await ReservarUnoAsync(db, repo, ana, "SERIE0002");
        informado.InformarPago(ComprobanteDePago.Registrar(informado.Id, "png", "image/png", 2_000, Ahora), Ahora);
        var pagado = await ReservarUnoAsync(db, repo, ana, "SERIE0003");
        pagado.RegistrarPago(MediosDePago.Efectivo, null, Ahora);
        await ReservarUnoAsync(db, repo, beto, "SERIE0004");
        var cancelado = await ReservarUnoAsync(db, repo, ana, "SERIE0005");
        cancelado.Cancelar(OrigenesDeCancelacion.Cliente, null, null, Ahora);
        (await db.CelularesEnVenta.SingleAsync(c => c.ReservadoPorPedidoId == cancelado.Id)).LiberarDePedido(cancelado.Id, true);
        await repo.GuardarCambiosAsync(Ct);

        Assert.Equal(2, await repo.ContarCelularesSinPagarAsync(ana.Id, Ct));
        Assert.Equal(1, await repo.ContarCelularesSinPagarAsync(beto.Id, Ct));
        Assert.Equal(0, await repo.ContarCelularesSinPagarAsync(Guid.NewGuid(), Ct));
    }

    private Task<TestApi> CrearSinMigrarAsync() =>
        TestApi.CrearAsync(postgres, new Dictionary<string, string?> { ["Database:MigrateOnStartup"] = "false" });

    private static void AssertCheck(string nombre, DbUpdateException error)
    {
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal((PostgresErrorCodes.CheckViolation, nombre), (postgres.SqlState, postgres.ConstraintName));
    }

    private static async Task<CuentaCliente> CrearCuentaAsync(PuntoIosDbContext db, string uid)
    {
        var cuenta = CuentaCliente.Crear(uid, $"{uid}@x.com", true, "Ana Firebase", Ahora);
        cuenta.ActualizarPerfil("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe", Ahora);
        db.CuentasCliente.Add(cuenta);
        await db.SaveChangesAsync();
        return cuenta;
    }

    private static async Task<CelularEnVenta> CrearCelularAsync(PuntoIosDbContext db, string serie)
    {
        var celular = CelularEnVenta.Registrar(
            LocalesDeSistema.PrincipalId,
            new DatosDeCelular("Apple", "iPhone 13", "128 GB", "Azul", EstadosFisicos.Excelente, 88, null, [], null, 850_000m),
            serie,
            null,
            Ahora);
        celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        db.CelularesEnVenta.Add(celular);
        await db.SaveChangesAsync();
        return celular;
    }

    private static FotoCelular Foto(CelularEnVenta celular, int orden) =>
        FotoCelular.Registrar(celular.LocalId, celular.Id, "jpg", "image/jpeg", 1_000, null, Ahora, orden);

    private static async Task<PedidoDeTienda> AgregarPedidoAsync(
        IPedidoRepositorio repo, CuentaCliente cuenta, CelularDePedido celular)
    {
        var pedido = PedidoDeTienda.Crear(
            LocalesDeSistema.PrincipalId,
            // Lejos de los números de los pedidos viejos.
            100 + await repo.ReservarNumeroAsync(Ct),
            cuenta,
            TiposDeEntrega.Retiro,
            null,
            null,
            [],
            Ahora,
            PedidoDeTienda.HorasDeReservaPorDefecto,
            celulares: [celular]);
        repo.Agregar(pedido);
        return pedido;
    }

    private static async Task<PedidoDeTienda> ReservarUnoAsync(
        PuntoIosDbContext db, IPedidoRepositorio repo, CuentaCliente cuenta, string serie)
    {
        var celular = await CrearCelularAsync(db, serie);
        var pedido = await AgregarPedidoAsync(repo, cuenta, CelularDePedido.Desde(celular, null));
        celular.ReservarParaPedido(pedido.Id);
        await repo.GuardarCambiosAsync(Ct);
        return pedido;
    }

    /// <summary>
    /// Con las columnas de antes de la migración: una cuenta con cinco pedidos (todos los estados, con y sin pago), su
    /// carrito con una variante, un celular reservado con seña, uno vendido desde su reserva y otro vendido directo.
    /// </summary>
    private static async Task InsertarDatosViejosAsync(string conexion)
    {
        var local = LocalesDeSistema.PrincipalId;
        var producto = Guid.NewGuid();
        var reservaConvertida = Guid.NewGuid();
        await EjecutarAsync(conexion, $$"""
            INSERT INTO cuentas_cliente (id, firebase_uid, email, email_verificado, creada_en, ultimo_ingreso_en,
                nombre, apellido, telefono, localidad, provincia)
            VALUES ('{{CuentaViejaId}}', 'uid-viejo', 'viejo@x.com', true, '{{Ahora:O}}', '{{Ahora:O}}',
                'Ana', 'Pérez', '3498123456', 'San Justo', 'santa_fe');
            INSERT INTO clientes (id, local_id, nombre, apellido, telefono, telefono_normalizado, creado_en)
            VALUES ('{{ClienteId}}', '{{local}}', 'Ana', 'Pérez', '3498123456', '3498123456', '{{Ahora:O}}');

            INSERT INTO productos (id, local_id, tipo, nombre, estado, modelos_compatibles, texto_busqueda, creado_en)
            VALUES ('{{producto}}', '{{local}}', 'funda', 'Funda', 'publicado', '{}', 'funda', '{{Ahora:O}}');
            INSERT INTO variantes_producto (id, local_id, producto_id, nombre, sku, precio, costo, stock_actual,
                stock_reservado, stock_minimo, activa, creado_en)
            VALUES ('{{VarianteId}}', '{{local}}', '{{producto}}', 'Negra', 'ACC-VIEJA', 9000, 4000, 10, 3, 1, true, '{{Ahora:O}}');
            INSERT INTO items_carrito (id, cuenta_cliente_id, variante_id, cantidad, agregado_en)
            VALUES ('{{Guid.NewGuid()}}', '{{CuentaViejaId}}', '{{VarianteId}}', 2, '{{Ahora:O}}');

            INSERT INTO celulares_en_venta (id, local_id, marca, modelo, almacenamiento, estado_fisico, imei, accesorios,
                precio_venta, costo_compra, estado, creado_en)
            VALUES
                ('{{ConSenaId}}', '{{local}}', 'Apple', 'iPhone 12', '64 GB', 'excelente', 'VIEJO0001', '{}', 500000, 300000, 'reservado', '{{Ahora:O}}'),
                ('{{VendidoConReservaId}}', '{{local}}', 'Apple', 'iPhone 11', '64 GB', 'excelente', 'VIEJO0002', '{}', 400000, 250000, 'vendido', '{{Ahora:O}}'),
                ('{{VendidoDirectoId}}', '{{local}}', 'Apple', 'iPhone XR', '64 GB', 'excelente', 'VIEJO0003', '{}', 300000, null, 'vendido', '{{Ahora:O}}');
            INSERT INTO reservas_celular (id, local_id, celular_id, cliente_id, precio_acordado, monto_sena,
                metodo_pago_sena, creada_en, vence_en, estado, destino_sena, convertida_en)
            VALUES
                ('{{Guid.NewGuid()}}', '{{local}}', '{{ConSenaId}}', '{{ClienteId}}', 500000, 50000, 'efectivo', '{{Ahora:O}}', '{{Ahora.AddDays(7):O}}', 'activa', 'pendiente', null),
                ('{{reservaConvertida}}', '{{local}}', '{{VendidoConReservaId}}', '{{ClienteId}}', 400000, 40000, 'efectivo', '{{Ahora:O}}', '{{Ahora.AddDays(7):O}}', 'convertida', 'aplicada', '{{Ahora:O}}');
            INSERT INTO ventas_celular (id, local_id, celular_id, cliente_id, reserva_id, precio_final, sena_aplicada,
                saldo, metodo_pago_saldo, garantia, garantia_dias, costo_total_snapshot, ganancia_snapshot, vendida_en)
            VALUES
                ('{{Guid.NewGuid()}}', '{{local}}', '{{VendidoConReservaId}}', '{{ClienteId}}', '{{reservaConvertida}}', 400000, 40000, 360000, 'efectivo', '30_dias', 30, 250000, 150000, '{{Ahora:O}}'),
                ('{{Guid.NewGuid()}}', '{{local}}', '{{VendidoDirectoId}}', null, null, 300000, 0, 300000, 'efectivo', '30_dias', 30, null, null, '{{Ahora:O}}');
            """);

        (string Estado, string EstadoDePago, string? Medio, string Extra)[] pedidos =
        [
            ("pendiente", "sin_pagar", null, "null"),
            ("pendiente", "informado", null, "null"),
            ("preparado", "pagado", "efectivo", "null"),
            ("entregado", "pagado", "transferencia", "null"),
            ("cancelado", "devuelto", "transferencia", "'local'"),
        ];
        for (var i = 0; i < pedidos.Length; i++)
        {
            var (estado, estadoDePago, medio, canceladoPor) = pedidos[i];
            var id = Guid.NewGuid();
            var comprobantes = estadoDePago == "informado"
                ? $$"""[{"Id":"{{Guid.NewGuid()}}","Ruta":"comprobantes/{{id}}/a.png","TipoContenido":"image/png","Tamano":2000,"SubidoEn":"{{Ahora:O}}","Estado":"pendiente","MotivoRechazo":null,"RevisadoEn":null,"RevisadoPorUsuarioId":null}]"""
                : "[]";
            await EjecutarAsync(conexion, $$"""
                INSERT INTO pedidos_tienda
                    (id, local_id, numero, cuenta_cliente_id, nombre_cliente, telefono_cliente, entrega, estado, total,
                     texto_busqueda, creado_en, vence_en, forma_de_pago, estado_de_pago, medio_de_pago, cancelado_por,
                     comprobantes, items)
                VALUES
                    ('{{id}}', '{{local}}', 'PED-00000{{i + 1}}', '{{CuentaViejaId}}', 'Ana Pérez', '3498123456', 'retiro',
                     '{{estado}}', 23000, 'ana', '{{Ahora:O}}', '{{Ahora.AddHours(12):O}}', 'transferencia',
                     '{{estadoDePago}}', {{(medio is null ? "null" : $"'{medio}'")}}, {{canceladoPor}}, '{{comprobantes}}',
                     '[{"VarianteId":"{{VarianteId}}","ProductoId":"{{producto}}","ProductoNombre":"Funda","VarianteNombre":"Negra","PrecioUnitario":9000,"Cantidad":2,"Subtotal":18000,"CostoUnitario":4000},
                       {"VarianteId":"{{Guid.NewGuid()}}","ProductoId":"{{Guid.NewGuid()}}","ProductoNombre":"Cable","VarianteNombre":"USB-C","PrecioUnitario":5000,"Cantidad":1,"Subtotal":5000,"CostoUnitario":null}]');
                """);
        }
    }

    /// <summary>Todas las filas de cada tabla con sus columnas de antes, como texto, para comparar que nada cambió.</summary>
    private static async Task<List<string>> FotografiarAsync(string conexion)
    {
        var filas = new List<string>();
        foreach (var (tabla, columnaNueva) in TablasConDatos)
        {
            var foto = (string)(await EscalarAsync(
                conexion, $"SELECT jsonb_agg(to_jsonb(t) - '{columnaNueva}' ORDER BY t.id)::text FROM {tabla} t"))!;
            filas.Add($"{tabla}: {foto}");
        }

        return filas;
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
