using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Api.Controllers;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Operaciones que se cruzan sobre la misma fila: editar un producto mientras se vende, reemplazar una ficha mientras su
/// cuenta hace un pedido, y recibir un equipo mientras se anula la ficha. Ninguna se traba con la otra.
/// </summary>
public class BloqueosDeFilasEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly TimeSpan Tope = TimeSpan.FromSeconds(20);

    /// <summary>Otra conexión con una transacción abierta (hace de "la otra operación").</summary>
    private sealed class OtraOperacion(string cadena, NpgsqlConnection conexion, NpgsqlTransaction transaccion) : IAsyncDisposable
    {
        public static async Task<OtraOperacion> AbrirAsync(TestApi api)
        {
            var cadena = await AyudasCompras.EnLaBaseAsync(api, db => Task.FromResult(db.Database.GetConnectionString()!));
            var conexion = new NpgsqlConnection(cadena);
            await conexion.OpenAsync();
            return new OtraOperacion(cadena, conexion, await conexion.BeginTransactionAsync());
        }

        public async Task EjecutarAsync(string sql, params object[] valores)
        {
            await using var comando = new NpgsqlCommand(sql, conexion, transaccion);
            foreach (var valor in valores)
            {
                comando.Parameters.Add(new NpgsqlParameter { Value = valor });
            }

            await comando.ExecuteNonQueryAsync();
        }

        /// <summary>Espera a que alguien quede esperando un bloqueo (el de esta transacción).</summary>
        public async Task EsperarQueAlguienEspereAsync()
        {
            await using var monitor = new NpgsqlConnection(cadena);
            await monitor.OpenAsync();
            await using var contar = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", monitor);
            var limite = DateTime.UtcNow.Add(Tope);
            while ((long)(await contar.ExecuteScalarAsync())! < 1)
            {
                Assert.True(DateTime.UtcNow < limite, "Nadie llegó a esperar el bloqueo.");
                await Task.Delay(25);
            }
        }

        public Task ConfirmarAsync() => transaccion.CommitAsync();

        public async ValueTask DisposeAsync()
        {
            await transaccion.DisposeAsync();
            await conexion.DisposeAsync();
        }
    }

    [Fact]
    public async Task Editar_una_variante_no_espera_a_quien_esta_registrando_un_movimiento_del_producto()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (producto, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", "funda", 50, 100m);
        await using var venta = await OtraOperacion.AbrirAsync(api);

        // Lo que toma una venta en el producto al guardar su movimiento de stock (la clave foránea).
        await venta.EjecutarAsync("SELECT id FROM productos WHERE id = $1 FOR KEY SHARE", producto);

        var edicion = await admin.PutAsJsonAsync(
            $"{AyudasCompras.RutaAccesorios}/{producto}/variantes/{variante}",
            new ActualizarVarianteRequest("Única", null, 11_000m, 100m, 0, true)).WaitAsync(Tope);

        Assert.Equal(HttpStatusCode.OK, edicion.StatusCode);
    }

    [Fact]
    public async Task Vender_y_editar_la_misma_variante_a_la_vez_nunca_falla()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (producto, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", "funda", 500, 100m);

        async Task VenderAsync()
        {
            var http = api.ClienteAdministrador();
            for (var i = 0; i < 30; i++)
            {
                var respuesta = await http.PostAsJsonAsync(
                    "/api/v1/mostrador/ventas", new RegistrarVentaRequest([new ItemDeVentaRequest(variante, 1)], "efectivo"));
                Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
            }
        }

        async Task EditarAsync()
        {
            var http = api.ClienteAdministrador();
            for (var i = 0; i < 30; i++)
            {
                var respuesta = await http.PutAsJsonAsync(
                    $"{AyudasCompras.RutaAccesorios}/{producto}/variantes/{variante}",
                    new ActualizarVarianteRequest("Única", null, 10_000m + (i % 2), 100m, 0, true));
                Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            }
        }

        await Task.WhenAll(VenderAsync(), VenderAsync(), EditarAsync(), EditarAsync());

        Assert.Equal(440, (await AyudasCompras.StockAsync(api, variante)).Stock);
    }

    [Fact]
    public async Task Reemplazar_una_ficha_mientras_su_cuenta_hace_un_pedido_no_se_traba()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ficha = await AyudasFinanzas.ClienteAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(TestApi.CrearToken("uid-ana", "ana@x.com")).GetAsync("/api/v1/sesion")).StatusCode);
        var cuenta = await AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            await db.CuentasCliente.ExecuteUpdateAsync(c => c.SetProperty(x => x.ClienteId, ficha));
            return (await db.CuentasCliente.SingleAsync()).Id;
        });
        await using var pedido = await OtraOperacion.AbrirAsync(api);

        // El pedido bloquea la cuenta y, al guardarse, la clave foránea toma la ficha.
        await pedido.EjecutarAsync("SELECT id FROM cuentas_cliente WHERE id = $1 FOR UPDATE", cuenta);
        var reemplazo = admin.PostAsJsonAsync(
            "/api/v1/clientes", new CrearClienteRequest("Ana", "Pérez", "3498 222222", null, null, null, AnularClienteId: ficha));
        await pedido.EsperarQueAlguienEspereAsync();
        await pedido.EjecutarAsync("SET LOCAL lock_timeout = '10s'");
        await pedido.EjecutarAsync("SELECT id FROM clientes WHERE id = $1 FOR KEY SHARE", ficha);
        await pedido.ConfirmarAsync();

        Assert.True((await reemplazo.WaitAsync(Tope)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Recibir_un_equipo_espera_a_que_termine_de_anularse_la_ficha_y_la_rechaza()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (ficha, nueva) = (await AyudasFinanzas.ClienteAsync(admin), await AyudasFinanzas.ClienteAsync(admin));
        await using var anulacion = await OtraOperacion.AbrirAsync(api);
        await anulacion.EjecutarAsync("SELECT id FROM clientes WHERE id = $1 FOR NO KEY UPDATE", ficha);
        await anulacion.EjecutarAsync(
            "UPDATE clientes SET anulada_en = now(), reemplazada_por_cliente_id = $2 WHERE id = $1", ficha, nueva);

        var recepcion = admin.PostAsJsonAsync(
            AyudasOrdenes.Ruta,
            new RecibirEquipoRequest(
                ficha, null, new EquipoNuevoRequest("Apple", "iPhone 13", null, null, null), "No carga", ["conector_carga"]));
        await anulacion.EsperarQueAlguienEspereAsync();
        await anulacion.ConfirmarAsync();

        var respuesta = await recepcion.WaitAsync(Tope);
        Assert.Equal((HttpStatusCode.Conflict, "ficha_anulada"), (respuesta.StatusCode, await AyudasOrdenes.CodigoAsync(respuesta)));
        Assert.Equal(0, await AyudasCompras.EnLaBaseAsync(api, db => db.OrdenesReparacion.CountAsync()));
        Assert.Equal(0, await AyudasCompras.EnLaBaseAsync(api, db => db.Dispositivos.CountAsync()));
    }
}
