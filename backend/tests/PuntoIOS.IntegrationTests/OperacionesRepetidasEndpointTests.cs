using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// <c>operacionId</c>: el mismo envío dos veces (se cortó internet y se reintenta, o salen dos juntos) registra una sola vez y
/// devuelve lo mismo; el mismo id con otro contenido se rechaza; y un envío que falló no gasta el id.
/// </summary>
public class OperacionesRepetidasEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Finanzas = AyudasFinanzas.Ruta;
    private const string Ventas = "/api/v1/mostrador/ventas";

    /// <summary>Lo que hay registrado de cada cosa: si algo se cargó dos veces, cambia.</summary>
    private sealed record Registrado(int Dinero, int Compras, int Ventas, int Ordenes, int Equipos, int MovimientosDeStock, int Auditoria);

    private static Task<Registrado> RegistradoAsync(TestApi api) => AyudasCompras.EnLaBaseAsync(api, async db => new Registrado(
        await db.MovimientosDeDinero.CountAsync(),
        await db.Compras.CountAsync(),
        await db.VentasMostrador.CountAsync(),
        await db.OrdenesReparacion.CountAsync(),
        await db.Dispositivos.CountAsync(),
        await db.MovimientosStock.CountAsync(),
        await db.Auditoria.CountAsync()));

    /// <summary>Un envío válido de cada operación, y el campo que se cambia para probar "otro contenido".</summary>
    private static async Task<List<(string Ruta, JsonObject Cuerpo, Action<JsonObject> Cambiar)>> OperacionesAsync(TestApi api, HttpClient admin)
    {
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");
        var proveedor = await AyudasCompras.ProveedorAsync(admin);
        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", "funda", 10, 100m);
        var cliente = await AyudasFinanzas.ClienteAsync(admin);
        return
        [
            ($"{Finanzas}/gastos",
                new JsonObject { ["cuentaId"] = efectivo, ["categoria"] = "Alquiler", ["monto"] = 100_000m, ["nota"] = "Diciembre" },
                c => c["monto"] = 90_000m),
            ($"{Finanzas}/retiros", new JsonObject { ["cuentaId"] = efectivo, ["monto"] = 5_000m }, c => c["nota"] = "Otra"),
            ($"{Finanzas}/transferencias",
                new JsonObject { ["cuentaOrigenId"] = efectivo, ["cuentaDestinoId"] = banco, ["monto"] = 7_000m },
                c => (c["cuentaOrigenId"], c["cuentaDestinoId"]) = (banco, efectivo)),
            (AyudasCompras.RutaCompras,
                new JsonObject
                {
                    ["proveedorId"] = proveedor,
                    ["cuentaPagoId"] = efectivo,
                    ["items"] = new JsonArray(new JsonObject { ["varianteId"] = variante, ["cantidad"] = 5, ["costoUnitario"] = 1_000m }),
                },
                c => c["items"]![0]!["cantidad"] = 6),
            (Ventas,
                new JsonObject
                {
                    ["metodoPago"] = "efectivo",
                    ["items"] = new JsonArray(new JsonObject { ["varianteId"] = variante, ["cantidad"] = 2 }),
                },
                c => c["metodoPago"] = "transferencia_bancaria"),
            (AyudasOrdenes.Ruta,
                new JsonObject
                {
                    ["clienteId"] = cliente,
                    ["equipoNuevo"] = new JsonObject { ["marca"] = "Apple", ["modelo"] = "iPhone 13", ["imeiSerie"] = "356938035643809" },
                    ["problemaInformado"] = "No carga",
                    ["tiposReparacion"] = new JsonArray("conector_carga"),
                    ["desbloqueoTipo"] = "pin",
                    ["desbloqueoValor"] = "1234",
                },
                c => c["desbloqueoValor"] = "9999"),
        ];
    }

    private static JsonObject Con(JsonObject cuerpo, Guid operacionId)
    {
        var copia = cuerpo.DeepClone().AsObject();
        copia["operacionId"] = operacionId;
        return copia;
    }

    private static async Task<JsonElement> CreadoAsync(HttpResponseMessage respuesta)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, $"{respuesta.RequestMessage?.RequestUri}: {(int)respuesta.StatusCode} {cuerpo}");
        return JsonDocument.Parse(cuerpo).RootElement;
    }

    [Fact]
    public async Task Repetir_el_mismo_envio_devuelve_lo_mismo_sin_registrar_de_nuevo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        foreach (var (ruta, cuerpo, cambiar) in await OperacionesAsync(api, admin))
        {
            var id = Guid.NewGuid();
            var original = await CreadoAsync(await admin.PostAsJsonAsync(ruta, Con(cuerpo, id)));
            var registrado = await RegistradoAsync(api);

            var repetido = await CreadoAsync(await admin.PostAsJsonAsync(ruta, Con(cuerpo, id)));

            Assert.Equal(original.GetProperty("id").GetGuid(), repetido.GetProperty("id").GetGuid());
            Assert.Equal(
                original.EnumerateObject().Select(p => p.Name), repetido.EnumerateObject().Select(p => p.Name));
            Assert.Equal(registrado, await RegistradoAsync(api));

            // El mismo id con otro contenido: no se registra ni se confunde con el original.
            var distinto = Con(cuerpo, id);
            cambiar(distinto);
            var rechazo = await admin.PostAsJsonAsync(ruta, distinto);
            Assert.Equal((HttpStatusCode.Conflict, "operacion_repetida"), (rechazo.StatusCode, await AyudasCompras.CodigoAsync(rechazo)));
            Assert.Equal(registrado, await RegistradoAsync(api));
        }
    }

    [Fact]
    public async Task Dos_envios_iguales_a_la_vez_registran_uno_solo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        foreach (var (ruta, cuerpo, _) in await OperacionesAsync(api, admin))
        {
            var id = Guid.NewGuid();
            var antes = await RegistradoAsync(api);

            var respuestas = await Task.WhenAll(
                Enumerable.Range(0, 4).Select(_ => api.ClienteAdministrador().PostAsJsonAsync(ruta, Con(cuerpo, id))));

            var ids = new List<Guid>();
            foreach (var respuesta in respuestas)
            {
                ids.Add((await CreadoAsync(respuesta)).GetProperty("id").GetGuid());
            }

            Assert.Single(ids.Distinct());
            var despues = await RegistradoAsync(api);
            var esperado = ruta switch
            {
                Ventas => antes with { Dinero = antes.Dinero + 1, Ventas = antes.Ventas + 1, MovimientosDeStock = antes.MovimientosDeStock + 1 },
                AyudasCompras.RutaCompras =>
                    antes with { Dinero = antes.Dinero + 1, Compras = antes.Compras + 1, MovimientosDeStock = antes.MovimientosDeStock + 1 },
                AyudasOrdenes.Ruta => antes with { Ordenes = antes.Ordenes + 1, Equipos = antes.Equipos + 1 },
                $"{Finanzas}/transferencias" => antes with { Dinero = antes.Dinero + 2 },
                _ => antes with { Dinero = antes.Dinero + 1 },
            };
            Assert.Equal(esperado with { Auditoria = despues.Auditoria }, despues);
        }
    }

    [Fact]
    public async Task Un_envio_rechazado_no_gasta_el_id_y_sin_id_todo_sigue_como_antes()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", "funda", 1, 100m);
        var venta = new JsonObject
        {
            ["metodoPago"] = "efectivo",
            ["items"] = new JsonArray(new JsonObject { ["varianteId"] = variante, ["cantidad"] = 2 }),
            ["operacionId"] = Guid.NewGuid(),
        };
        var sinStock = await admin.PostAsJsonAsync(Ventas, venta);
        Assert.Equal((HttpStatusCode.Conflict, "sin_stock_suficiente"), (sinStock.StatusCode, await AyudasCompras.CodigoAsync(sinStock)));
        venta["items"]![0]!["cantidad"] = 1;
        await CreadoAsync(await admin.PostAsJsonAsync(Ventas, venta));

        var gasto = new JsonObject
        {
            ["cuentaId"] = await AyudasFinanzas.CuentaIdAsync(api, "efectivo"), ["categoria"] = "Alquiler", ["monto"] = 100m,
        };
        var primero = await CreadoAsync(await admin.PostAsJsonAsync($"{Finanzas}/gastos", gasto));
        var segundo = await CreadoAsync(await admin.PostAsJsonAsync($"{Finanzas}/gastos", gasto));
        Assert.NotEqual(primero.GetProperty("id").GetGuid(), segundo.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task El_mismo_id_en_otra_operacion_se_rechaza()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var cuerpo = Con(new JsonObject { ["cuentaId"] = await AyudasFinanzas.CuentaIdAsync(api, "efectivo"), ["monto"] = 100m }, Guid.NewGuid());
        await CreadoAsync(await admin.PostAsJsonAsync($"{Finanzas}/retiros", cuerpo));
        cuerpo["categoria"] = "Otros";

        var gasto = await admin.PostAsJsonAsync($"{Finanzas}/gastos", cuerpo);

        Assert.Equal((HttpStatusCode.Conflict, "operacion_repetida"), (gasto.StatusCode, await AyudasCompras.CodigoAsync(gasto)));
    }

    [Fact]
    public async Task Repetir_despues_de_anular_devuelve_lo_anulado_y_no_lo_registra_de_nuevo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var cuerpo = Con(new JsonObject { ["cuentaId"] = await AyudasFinanzas.CuentaIdAsync(api, "efectivo"), ["monto"] = 100m }, Guid.NewGuid());
        var retiro = (await CreadoAsync(await admin.PostAsJsonAsync($"{Finanzas}/retiros", cuerpo))).GetProperty("id").GetGuid();
        Assert.Equal(
            HttpStatusCode.OK, (await admin.PostAsJsonAsync($"{Finanzas}/retiros/{retiro}/anular", new { motivo = "Error" })).StatusCode);

        var repetido = await CreadoAsync(await admin.PostAsJsonAsync($"{Finanzas}/retiros", cuerpo));

        Assert.Equal(retiro, repetido.GetProperty("id").GetGuid());
        Assert.True(repetido.GetProperty("anulado").GetBoolean());
    }
}
