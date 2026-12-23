using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.CatalogoPublico;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Finanzas.Caja;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Compra de iPhones desde la tienda contra PostgreSQL real: el carrito mezcla celulares y accesorios, y los pedidos de la
/// versión anterior de la página (sin <c>celulares</c>) siguen funcionando sin borrar los iPhones guardados. Un mismo iPhone
/// nunca queda prometido dos veces: pedidos, acciones a mano, cancelaciones y vencimientos a la vez, en los dos órdenes. Al
/// entregar, cada equipo se vende una vez y la plata entra una sola vez, en el libro y en el resumen.
/// </summary>
public class CompraDeIphonesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string RutaCelulares = "/api/v1/celulares";
    private const string RutaAccesorios = "/api/v1/accesorios";
    private const string RutaCarritoPublico = "/api/v1/publico/accesorios/carrito";
    private const string RutaCarrito = "/api/v1/mi-cuenta/carrito";
    private const string RutaPedidos = "/api/v1/mi-cuenta/pedidos";
    private const string Imei = "355260181590838";
    private const string Costo = "613579.37";
    private const string Gasto = "24681.53";

    /// <summary>IMEI válidos (Luhn) y distintos, para publicar varios.</summary>
    internal static readonly string[] Imeis = [Imei, "350166131860913", "353909960308240"];

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    /// <summary>Límites altos: todas las solicitudes de la prueba salen de la misma "IP".</summary>
    internal static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["CatalogoPublico:FotosPorMinutoPorIp"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
        ["Pedidos:PedidosPorMinutoPorIp"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    private static async Task SubirFotoAsync(HttpClient admin, string ruta)
    {
        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "foto.jpg");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync(ruta, contenido)).StatusCode);
    }

    private static async Task EstadoAsync(HttpClient admin, Guid celularId, string estado) =>
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{RutaCelulares}/{celularId}/estado", new CambiarEstadoCelularRequest(estado))).StatusCode);

    /// <summary>iPhone 13 con una foto, publicado a $ 850.000, con ese costo de compra y ese gasto (null = sin cargar).</summary>
    internal static async Task<Guid> PublicarIphoneAsync(
        HttpClient admin, string imei = Imei, string? costoDeCompra = Costo, string? gastoDeArreglo = Gasto)
    {
        var alta = await admin.PostAsJsonAsync(
            RutaCelulares,
            new CrearCelularRequest("Apple", "iPhone 13", "128 GB", "Azul", "muy_bueno", 90, imei, null, ["caja"], null, 850_000m));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var id = (await alta.Content.ReadFromJsonAsync<CelularDto>())!.Id;
        if (costoDeCompra is not null)
        {
            var costo = await admin.PutAsJsonAsync(
                $"{RutaCelulares}/{id}/costo", new CambiarCostoCompraRequest(decimal.Parse(costoDeCompra, CultureInfo.InvariantCulture)));
            Assert.Equal(HttpStatusCode.OK, costo.StatusCode);
        }

        if (gastoDeArreglo is not null)
        {
            var gasto = await admin.PostAsJsonAsync(
                $"{RutaCelulares}/{id}/gastos", new AgregarGastoRequest("Batería", decimal.Parse(gastoDeArreglo, CultureInfo.InvariantCulture)));
            Assert.True(gasto.IsSuccessStatusCode, $"Gasto: {(int)gasto.StatusCode}");
        }

        await SubirFotoAsync(admin, $"{RutaCelulares}/{id}/fotos");
        await EstadoAsync(admin, id, "disponible");
        return id;
    }

    /// <summary>Funda publicada a $ 25.000 con 5 unidades y ese costo (null = sin cargar). Devuelve la variante.</summary>
    internal static async Task<Guid> PublicarFundaAsync(HttpClient admin, decimal? costo = null)
    {
        var creado = await admin.PostAsJsonAsync(RutaAccesorios, new ProductoRequest("funda", "Funda MagSafe", "Apple", null, []));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var id = (await creado.Content.ReadFromJsonAsync<ProductoDto>())!.Id;
        var conVariante = await admin.PostAsJsonAsync(
            $"{RutaAccesorios}/{id}/variantes", new AgregarVarianteRequest("Negro", null, 25_000m, costo, 0, 5));
        Assert.Equal(HttpStatusCode.OK, conVariante.StatusCode);
        await SubirFotoAsync(admin, $"{RutaAccesorios}/{id}/fotos");
        var publicado = await admin.PostAsJsonAsync($"{RutaAccesorios}/{id}/estado", new CambiarEstadoProductoRequest("publicado"));
        Assert.Equal(HttpStatusCode.OK, publicado.StatusCode);
        return (await conVariante.Content.ReadFromJsonAsync<ProductoDto>())!.Variantes.Single().Id;
    }

    private static async Task<HttpClient> ClienteAsync(TestApi api)
    {
        var http = api.Cliente(TestApi.CrearToken("uid-ana", "ana@x.com"));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        return http;
    }

    private static Task<HttpResponseMessage> EnviarAsync(HttpClient http, HttpMethod metodo, string ruta, string json) =>
        http.SendAsync(new HttpRequestMessage(metodo, ruta) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    private static async Task<CarritoDto> CarritoAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CarritoDto>())!;
    }

    private static async Task<List<Guid>> GuardadosAsync(TestApi api)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        return await db.CelularesCarrito.OrderBy(c => c.AgregadoEn).Select(c => c.CelularId).ToListAsync();
    }

    [Fact]
    public async Task El_cuerpo_de_siempre_sigue_funcionando()
    {
        using var api = await CrearApiAsync();
        var varianteId = await PublicarFundaAsync(api.ClienteAdministrador());
        var cliente = await ClienteAsync(api);
        var cuerpo = $$"""{ "items": [{ "varianteId": "{{varianteId}}", "cantidad": 1 }] }""";

        foreach (var (http, metodo, ruta, cantidad) in new[]
        {
            (api.Cliente(), HttpMethod.Post, RutaCarritoPublico, 1),
            (cliente, HttpMethod.Put, RutaCarrito, 1),
            (cliente, HttpMethod.Post, $"{RutaCarrito}/fusionar", 2),
        })
        {
            var respuesta = await EnviarAsync(http, metodo, ruta, cuerpo);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(["items", "total", "hayProblemas", "celulares"], json.EnumerateObject().Select(p => p.Name));
            Assert.Equal(0, json.GetProperty("celulares").GetArrayLength());
            Assert.Equal(25_000m * cantidad, json.GetProperty("total").GetDecimal());
            Assert.False(json.GetProperty("hayProblemas").GetBoolean());
            var item = json.GetProperty("items")[0];
            Assert.Equal(
                ["varianteId", "productoId", "productoNombre", "varianteNombre", "fotoId", "precio", "cantidad", "subtotal", "cantidadMaxima", "problema"],
                item.EnumerateObject().Select(p => p.Name));
            Assert.Equal((varianteId, cantidad), (item.GetProperty("varianteId").GetGuid(), item.GetProperty("cantidad").GetInt32()));
        }
    }

    [Fact]
    public async Task Un_iphone_entra_por_el_navegador_y_se_fusiona_al_ingresar()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var varianteId = await PublicarFundaAsync(admin);
        var anonimo = api.Cliente();
        var request = new CarritoRequest([new ItemDeCarritoRequest(varianteId, 1)], [iphoneId]);

        var navegador = await CarritoAsync(await anonimo.PostAsJsonAsync(RutaCarritoPublico, request));
        Assert.Equal((875_000m, false), (navegador.Total, navegador.HayProblemas));
        var celular = Assert.Single(navegador.Celulares);
        Assert.Equal(("iPhone 13", "128 GB", "Azul", 850_000m), (celular.Modelo, celular.Almacenamiento, celular.Color, celular.Precio));
        Assert.Equal(
            HttpStatusCode.OK,
            (await anonimo.GetAsync($"/api/v1/publico/celulares/{iphoneId}/fotos/{celular.FotoId}")).StatusCode);
        Assert.Empty(await GuardadosAsync(api));

        var cliente = await ClienteAsync(api);
        await CarritoAsync(await cliente.PostAsJsonAsync($"{RutaCarrito}/fusionar", request));
        await CarritoAsync(await cliente.PostAsJsonAsync($"{RutaCarrito}/fusionar", new CarritoRequest(null, [iphoneId])));
        Assert.Equal([iphoneId], await GuardadosAsync(api));

        // La página vieja cambia los accesorios (y hasta los vacía) sin mandar celulares: el iPhone sigue.
        foreach (var cuerpo in new[]
        {
            $$"""{ "items": [{ "varianteId": "{{varianteId}}", "cantidad": 2 }] }""", """{ "items": [] }""", "{}",
        })
        {
            var viejo = await CarritoAsync(await EnviarAsync(cliente, HttpMethod.Put, RutaCarrito, cuerpo));
            Assert.Equal(iphoneId, Assert.Single(viejo.Celulares).CelularId);
        }

        // Si deja de venderse, queda sin precio, sin foto y sin sumar.
        await EstadoAsync(admin, iphoneId, "oculto");
        var leido = (await cliente.GetFromJsonAsync<CarritoDto>(RutaCarrito))!;
        Assert.Equal((0m, true), (leido.Total, leido.HayProblemas));
        Assert.Equal(("iPhone 13", (Guid?)null, 0m, "no_disponible"), (leido.Celulares[0].Modelo, leido.Celulares[0].FotoId, leido.Celulares[0].Precio, leido.Celulares[0].Problema));

        Assert.Empty((await CarritoAsync(await cliente.PutAsJsonAsync(RutaCarrito, new CarritoRequest([], [])))).Celulares);
        Assert.Empty(await GuardadosAsync(api));
    }

    [Fact]
    public async Task Dos_fusiones_a_la_vez_dejan_el_iphone_una_sola_vez()
    {
        using var api = await CrearApiAsync();
        var iphoneId = await PublicarIphoneAsync(api.ClienteAdministrador());
        var cliente = await ClienteAsync(api);

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            cliente.PostAsJsonAsync($"{RutaCarrito}/fusionar", new CarritoRequest(null, [iphoneId]))));

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal([iphoneId], await GuardadosAsync(api));
    }

    [Fact]
    public async Task El_imei_y_los_costos_no_viajan_en_el_carrito_ni_en_sus_errores_ni_en_los_logs()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var cliente = await ClienteAsync(api);
        var anonimo = api.Cliente();
        using var logs = new LogsCapturados();
        api.Servicios.GetRequiredService<ILoggerFactory>().AddProvider(logs);
        var cuerpo = $$"""{ "celulares": ["{{iphoneId}}"] }""";
        const string Invalido = """{ "celulares": ["no-es-un-id"] }""";

        var textos = new List<string>();
        foreach (var estado in new[] { "disponible", "oculto" })
        {
            if (estado == "oculto")
            {
                await EstadoAsync(admin, iphoneId, estado);
            }

            foreach (var respuesta in new[]
            {
                await EnviarAsync(anonimo, HttpMethod.Post, RutaCarritoPublico, cuerpo),
                await EnviarAsync(cliente, HttpMethod.Put, RutaCarrito, cuerpo),
                await EnviarAsync(cliente, HttpMethod.Post, $"{RutaCarrito}/fusionar", cuerpo),
                await cliente.GetAsync(RutaCarrito),
            })
            {
                Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
                var texto = await respuesta.Content.ReadAsStringAsync();
                Assert.Contains(iphoneId.ToString(), texto, StringComparison.Ordinal);
                textos.Add(texto);
            }
        }

        foreach (var respuesta in new[]
        {
            await EnviarAsync(anonimo, HttpMethod.Post, RutaCarritoPublico, Invalido),
            await EnviarAsync(cliente, HttpMethod.Put, RutaCarrito, Invalido),
            await EnviarAsync(admin, HttpMethod.Put, RutaCarrito, cuerpo),
        })
        {
            Assert.InRange((int)respuesta.StatusCode, 400, 499);
            textos.Add(await respuesta.Content.ReadAsStringAsync());
        }

        Assert.NotEmpty(logs.Mensajes);
        foreach (var texto in textos)
        {
            foreach (var palabra in new[] { "imei", "serie", "costo", "ganancia", "gasto" })
            {
                Assert.DoesNotContain(palabra, texto, StringComparison.OrdinalIgnoreCase);
            }
        }

        foreach (var texto in textos.Concat(logs.Mensajes))
        {
            foreach (var valor in new[] { Imei, Costo, Gasto, "638260.9", "211739.1" })
            {
                Assert.DoesNotContain(valor, texto, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>Cuenta con el perfil completo (puede pedir), con su carrito en el orden indicado.</summary>
    internal static async Task<HttpClient> CompradorAsync(TestApi api, string uid, params Guid[] celulares)
    {
        var http = api.Cliente(TestApi.CrearToken(uid, $"{uid}@x.com"));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        var perfil = await http.PutAsJsonAsync(
            "/api/v1/mi-cuenta/perfil", new PerfilRequest("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe"));
        Assert.Equal(HttpStatusCode.OK, perfil.StatusCode);
        if (celulares.Length > 0)
        {
            await PonerEnElCarritoAsync(http, [], celulares);
        }

        return http;
    }

    internal static async Task PonerEnElCarritoAsync(HttpClient http, Guid[] variantes, params Guid[] celulares)
    {
        var carrito = await CarritoAsync(await http.PutAsJsonAsync(
            RutaCarrito, new CarritoRequest([.. variantes.Select(v => new ItemDeCarritoRequest(v, 1))], [.. celulares])));
        Assert.Equal((variantes.Length, celulares.Length), (carrito.Items.Count, carrito.Celulares.Count));
    }

    internal static Task<HttpResponseMessage> PedirAsync(
        HttpClient http, decimal totalVisto, Guid[]? vistos, string formaDePago = "whatsapp") =>
        http.PostAsJsonAsync(RutaPedidos, new CrearPedidoRequest("retiro", null, null, totalVisto, formaDePago, vistos?.ToList()));

    internal static async Task<PedidoDto> PedidoAsync(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<PedidoDto>())!;
    }

    internal static async Task<JsonElement> ProblemaAsync(HttpResponseMessage respuesta, HttpStatusCode estado, string codigo)
    {
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == estado, $"{(int)respuesta.StatusCode}: {texto}");
        var problema = JsonDocument.Parse(texto).RootElement;
        Assert.Equal(codigo, problema.GetProperty("codigo").GetString());
        return problema;
    }

    /// <summary>409 que nombra al iPhone 13 y dice qué hacer.</summary>
    private static async Task AssertNoDisponibleAsync(HttpResponseMessage respuesta, Guid iphoneId)
    {
        var problema = await ProblemaAsync(respuesta, HttpStatusCode.Conflict, "celulares_no_disponibles");
        Assert.Equal(
            "El iPhone 13 128 GB Azul ya no está disponible. Sacalo del carrito para seguir.", problema.GetProperty("title").GetString());
        var celular = Assert.Single(problema.GetProperty("celulares").EnumerateArray());
        Assert.Equal(
            (iphoneId, "iPhone 13 128 GB Azul"),
            (celular.GetProperty("celularId").GetGuid(), celular.GetProperty("nombre").GetString()));
    }

    /// <summary>409 de una acción a mano sobre un celular que reservó ese pedido, con el pedido y qué hacer.</summary>
    private static async Task AssertReservadoPorPedidoAsync(HttpResponseMessage respuesta, PedidoDto pedido)
    {
        var problema = await ProblemaAsync(respuesta, HttpStatusCode.Conflict, "reservado_por_pedido");
        Assert.Equal(
            $"Está reservado por el pedido {pedido.Numero}: entregalo o cancelalo desde ese pedido.",
            problema.GetProperty("title").GetString());
        Assert.Equal(
            (pedido.Id, pedido.Numero),
            (problema.GetProperty("pedidoId").GetGuid(), problema.GetProperty("pedidoNumero").GetString()));
    }

    private static async Task<T> EnLaBaseAsync<T>(TestApi api, Func<PuntoIosDbContext, Task<T>> consulta)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>());
    }

    internal static async Task<(string Estado, Guid? PedidoId)> CelularEnLaBaseAsync(TestApi api, Guid id)
    {
        var celular = await EnLaBaseAsync(api, db => db.CelularesEnVenta.AsNoTracking().SingleAsync(c => c.Id == id));
        return (celular.Estado, celular.ReservadoPorPedidoId);
    }

    internal static Task<int> StockReservadoAsync(TestApi api, Guid varianteId) =>
        EnLaBaseAsync(api, db => db.VariantesProducto.Where(v => v.Id == varianteId).Select(v => v.StockReservado).SingleAsync());

    internal static Task<int> StockAsync(TestApi api, Guid varianteId) =>
        EnLaBaseAsync(api, db => db.VariantesProducto.Where(v => v.Id == varianteId).Select(v => v.StockActual).SingleAsync());

    private static Task<int> CantidadDePedidosAsync(TestApi api) => EnLaBaseAsync(api, db => db.PedidosTienda.CountAsync());

    /// <summary>Lo que le pasó al celular, en orden: la acción y sus cambios como "campo:anterior>nuevo".</summary>
    private static async Task<List<string>> AuditoriaDelCelularAsync(TestApi api, Guid celularId)
    {
        string[] acciones = ["reservado", "reserva_cancelada", "reserva_vencida"];
        var registros = await EnLaBaseAsync(api, db => db.Auditoria.AsNoTracking()
            .Where(r => r.Entidad == "celular" && r.EntidadId == celularId && acciones.Contains(r.Accion))
            .OrderBy(r => r.Fecha).ThenBy(r => r.Id)
            .ToListAsync());
        return registros
            .Select(r => $"{r.Accion} {string.Join(' ', r.Cambios.Select(c => $"{c.Campo}:{c.Anterior}>{c.Nuevo}"))}")
            .ToList();
    }

    /// <summary>Corre el vigilante de vencidos como si ya hubieran pasado las horas indicadas.</summary>
    private static async Task<int> VencerAsync(TestApi api, double horas)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await new VencerPedidosHandler(
            scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>(),
            scope.ServiceProvider.GetRequiredService<IAuditoriaRepositorio>(),
            new RelojAdelantado(TimeSpan.FromHours(horas))).HandleAsync(CancellationToken.None);
    }

    private sealed class RelojAdelantado(TimeSpan adelanto) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + adelanto;
    }

    private static Task ConElCelularBloqueadoAsync(TestApi api, Guid celularId, Func<Func<int, Task>, Task> lanzar) =>
        ConLaFilaBloqueadaAsync(api, "celulares_en_venta", celularId, lanzar);

    /// <summary>
    /// Bloquea la fila desde otra conexión mientras corre <paramref name="lanzar"/>, que recibe cómo esperar a que haya N
    /// operaciones trabadas; al terminar la suelta y entran en el orden en que llegaron.
    /// </summary>
    private static async Task ConLaFilaBloqueadaAsync(TestApi api, string tabla, Guid id, Func<Func<int, Task>, Task> lanzar)
    {
        var cadena = await EnLaBaseAsync(api, db => Task.FromResult(db.Database.GetConnectionString()!));
        await using var bloqueo = new NpgsqlConnection(cadena);
        await bloqueo.OpenAsync();
        await using var transaccion = await bloqueo.BeginTransactionAsync();
        await using (var bloquear = new NpgsqlCommand($"SELECT id FROM {tabla} WHERE id = $1 FOR UPDATE", bloqueo, transaccion))
        {
            bloquear.Parameters.Add(new NpgsqlParameter { Value = id });
            Assert.Equal(id, await bloquear.ExecuteScalarAsync());
        }

        await using var monitor = new NpgsqlConnection(cadena);
        await monitor.OpenAsync();
        await lanzar(async cantidad =>
        {
            await using var contar = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", monitor);
            var limite = DateTime.UtcNow.AddSeconds(30);
            while ((long)(await contar.ExecuteScalarAsync())! < cantidad)
            {
                Assert.True(DateTime.UtcNow < limite, $"No llegaron a esperar {cantidad} operaciones.");
                await Task.Delay(25);
            }
        });
        await transaccion.CommitAsync();
    }

    /// <summary>
    /// Lanza las acciones con el celular bloqueado, cada una cuando las anteriores ya esperan, así entran en ese orden pero
    /// todas empezaron antes de que ninguna terminara. Devuelve sus respuestas en el mismo orden.
    /// </summary>
    internal static async Task<HttpResponseMessage[]> ALaVezAsync(
        TestApi api, Guid celularId, params Func<Task<HttpResponseMessage>>[] acciones)
    {
        var tareas = new List<Task<HttpResponseMessage>>();
        await ConElCelularBloqueadoAsync(api, celularId, async esperarBloqueadas =>
        {
            foreach (var accion in acciones)
            {
                tareas.Add(accion());
                await esperarBloqueadas(tareas.Count);
            }
        });
        return await Task.WhenAll(tareas);
    }

    /// <summary>
    /// Trabas cruzadas que cortó PostgreSQL en la base de la prueba. Cada conexión informa lo suyo al cerrarse (las pruebas no
    /// usan pool), por eso se espera a que no quede ninguna otra.
    /// </summary>
    internal static async Task<long> TrabasCruzadasAsync(TestApi api)
    {
        var cadena = await EnLaBaseAsync(api, db => Task.FromResult(db.Database.GetConnectionString()!));
        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync();
        await using var otras = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND pid <> pg_backend_pid()", conexion);
        for (var intento = 0; intento < 200 && (long)(await otras.ExecuteScalarAsync())! > 0; intento++)
        {
            await Task.Delay(25);
        }

        await using var trabas = new NpgsqlCommand(
            "SELECT deadlocks FROM pg_stat_database WHERE datname = current_database()", conexion);
        return (long)(await trabas.ExecuteScalarAsync())!;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Dos_clientes_a_la_vez_por_el_mismo_iphone_uno_201_y_otro_409(bool primeroAna)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var (fundaDeAna, fundaDeBeto) = (await PublicarFundaAsync(admin), await PublicarFundaAsync(admin));
        var ana = await CompradorAsync(api, "uid-ana");
        var beto = await CompradorAsync(api, "uid-beto");
        await PonerEnElCarritoAsync(ana, [fundaDeAna], iphoneId);
        await PonerEnElCarritoAsync(beto, [fundaDeBeto], iphoneId);
        var (primero, segundo) = primeroAna ? (ana, beto) : (beto, ana);

        var respuestas = await ALaVezAsync(
            api, iphoneId, () => PedirAsync(primero, 875_000m, [iphoneId]), () => PedirAsync(segundo, 875_000m, [iphoneId]));

        var ganador = await PedidoAsync(respuestas[0]);
        await AssertNoDisponibleAsync(respuestas[1], iphoneId);
        Assert.Equal((875_000m, 2, iphoneId), (ganador.Total, ganador.CantidadDeUnidades, Assert.Single(ganador.Celulares).CelularId));
        Assert.Equal(1, await CantidadDePedidosAsync(api));
        Assert.Equal(("reservado", (Guid?)ganador.Id), await CelularEnLaBaseAsync(api, iphoneId));
        Assert.Single(await AuditoriaDelCelularAsync(api, iphoneId));

        // El que perdió no dejó nada reservado y conserva su carrito entero.
        Assert.Equal(
            primeroAna ? (1, 0) : (0, 1),
            (await StockReservadoAsync(api, fundaDeAna), await StockReservadoAsync(api, fundaDeBeto)));
        var carrito = (await segundo.GetFromJsonAsync<CarritoDto>(RutaCarrito))!;
        Assert.Equal((1, "no_disponible"), (carrito.Items.Count, Assert.Single(carrito.Celulares).Problema));
        var vacio = (await primero.GetFromJsonAsync<CarritoDto>(RutaCarrito))!;
        Assert.Equal((0, 0), (vacio.Items.Count, vacio.Celulares.Count));
    }

    [Fact]
    public async Task Seis_clientes_a_la_vez_por_el_mismo_iphone_dejan_un_solo_pedido()
    {
        using var api = await CrearApiAsync();
        var iphoneId = await PublicarIphoneAsync(api.ClienteAdministrador());
        var clientes = new List<HttpClient>();
        for (var i = 0; i < 6; i++)
        {
            clientes.Add(await CompradorAsync(api, $"uid-{i}", iphoneId));
        }

        Task<HttpResponseMessage>[] pedidos = [];
        await ConElCelularBloqueadoAsync(api, iphoneId, async esperarBloqueadas =>
        {
            pedidos = clientes.Select(c => PedirAsync(c, 850_000m, [iphoneId])).ToArray();
            await esperarBloqueadas(pedidos.Length);
        });
        var respuestas = await Task.WhenAll(pedidos);

        var ganador = await PedidoAsync(Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created));
        foreach (var respuesta in respuestas.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await AssertNoDisponibleAsync(respuesta, iphoneId);
        }

        Assert.Equal(1, await CantidadDePedidosAsync(api));
        Assert.Equal(("reservado", (Guid?)ganador.Id), await CelularEnLaBaseAsync(api, iphoneId));
    }

    /// <summary>
    /// Un cliente y alguien del local sobre el mismo celular: gana el que llegó primero y el otro no deja nada. Si ganó el
    /// cliente, la acción a mano recibe <c>reservado_por_pedido</c> con el número del pedido.
    /// </summary>
    [Theory]
    [InlineData("reservar", true)]
    [InlineData("reservar", false)]
    [InlineData("vender", true)]
    [InlineData("vender", false)]
    [InlineData("ocultar", true)]
    [InlineData("ocultar", false)]
    [InlineData("cambiar_precio", true)]
    [InlineData("cambiar_precio", false)]
    public async Task Un_pedido_a_la_vez_que_una_accion_a_mano_gana_el_primero(string accion, bool primeroElCliente)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var fundaId = await PublicarFundaAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [fundaId], iphoneId);
        var ficha = await admin.PostAsJsonAsync(
            "/api/v1/clientes", new CrearClienteRequest("Beto", "Gómez", "3498 111111", null, null, null));
        var clienteId = (await ficha.Content.ReadFromJsonAsync<ClienteDto>())!.Id;
        Func<Task<HttpResponseMessage>> pedir = () => PedirAsync(ana, 875_000m, [iphoneId]);
        Func<Task<HttpResponseMessage>> aMano = () => accion switch
        {
            "reservar" => admin.PostAsJsonAsync(
                $"{RutaCelulares}/{iphoneId}/reserva", new ReservarCelularRequest(clienteId, 100_000m, "efectivo")),
            "vender" => admin.PostAsJsonAsync(
                $"{RutaCelulares}/{iphoneId}/venta", new VenderCelularRequest(clienteId, null, "efectivo", "30_dias")),
            "ocultar" => admin.PostAsJsonAsync($"{RutaCelulares}/{iphoneId}/estado", new CambiarEstadoCelularRequest("oculto")),
            _ => admin.PutAsJsonAsync(
                $"{RutaCelulares}/{iphoneId}",
                new ActualizarCelularRequest("Apple", "iPhone 13", "128 GB", "Azul", "muy_bueno", 90, null, ["caja"], PrecioVenta: 900_000m)),
        };

        var respuestas = await (primeroElCliente ? ALaVezAsync(api, iphoneId, pedir, aMano) : ALaVezAsync(api, iphoneId, aMano, pedir));

        var (estado, pedidoId) = await CelularEnLaBaseAsync(api, iphoneId);
        var precio = await EnLaBaseAsync(api, db => db.CelularesEnVenta.Select(c => c.PrecioVenta).SingleAsync());
        var (reservas, ventas, cobros) = (
            await EnLaBaseAsync(api, db => db.ReservasCelular.CountAsync()),
            await EnLaBaseAsync(api, db => db.VentasCelular.CountAsync()),
            await EnLaBaseAsync(api, db => db.MovimientosDeDinero.CountAsync()));
        if (primeroElCliente)
        {
            var pedido = await PedidoAsync(respuestas[0]);
            await AssertReservadoPorPedidoAsync(respuestas[1], pedido);
            Assert.Equal(("reservado", (Guid?)pedido.Id, 850_000m), (estado, pedidoId, precio));
            Assert.Equal((0, 0, 0), (reservas, ventas, cobros));
            return;
        }

        Assert.True(respuestas[0].IsSuccessStatusCode, await respuestas[0].Content.ReadAsStringAsync());
        if (accion == "cambiar_precio")
        {
            var problema = await ProblemaAsync(respuestas[1], HttpStatusCode.Conflict, "precios_cambiaron");
            Assert.Equal(925_000m, problema.GetProperty("total").GetDecimal());
        }
        else
        {
            await AssertNoDisponibleAsync(respuestas[1], iphoneId);
        }

        var esperado = accion switch { "reservar" => "reservado", "vender" => "vendido", "ocultar" => "oculto", _ => "disponible" };
        Assert.Equal((esperado, (Guid?)null), (estado, pedidoId));
        Assert.Equal(
            (accion == "reservar" ? 1 : 0, accion == "vender" ? 1 : 0, accion is "reservar" or "vender" ? 1 : 0),
            (reservas, ventas, cobros));
        Assert.Equal((0, 0), (await CantidadDePedidosAsync(api), await StockReservadoAsync(api, fundaId)));
    }

    /// <summary>
    /// Todos los caminos a mano sobre un iPhone que reservó un pedido: ninguno cambia nada de la base. Los que lo reservan,
    /// venden, publican, ocultan, archivan o editan nombran el pedido; la reserva con seña y las fotos responden lo de
    /// siempre. El costo y los gastos se cargan igual.
    /// </summary>
    [Fact]
    public async Task Ningun_camino_a_mano_toca_un_iphone_reservado_por_un_pedido()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);
        var pedido = await PedidoAsync(await PedirAsync(ana, 850_000m, [iphoneId]));
        var ficha = await admin.PostAsJsonAsync(
            "/api/v1/clientes", new CrearClienteRequest("Beto", "Gómez", "3498 111111", null, null, null));
        var clienteId = (await ficha.Content.ReadFromJsonAsync<ClienteDto>())!.Id;
        var ruta = $"{RutaCelulares}/{iphoneId}";
        var fotoId = Assert.Single((await admin.GetFromJsonAsync<CelularDto>(ruta))!.Fotos).Id;
        var antes = await FotoDeLaBaseAsync(api);

        await AssertReservadoPorPedidoAsync(
            await admin.PostAsJsonAsync($"{ruta}/reserva", new ReservarCelularRequest(clienteId, 100_000m, "efectivo")), pedido);
        await AssertReservadoPorPedidoAsync(
            await admin.PostAsJsonAsync($"{ruta}/venta", new VenderCelularRequest(clienteId, null, "efectivo", "30_dias")), pedido);
        await AssertReservadoPorPedidoAsync(
            await admin.PutAsJsonAsync(
                ruta,
                new ActualizarCelularRequest("Apple", "iPhone 13", "128 GB", "Azul", "muy_bueno", 90, null, ["caja"], PrecioVenta: 900_000m)),
            pedido);
        foreach (var estado in new[] { "disponible", "oculto", "borrador", "archivado", "reservado", "vendido" })
        {
            await AssertReservadoPorPedidoAsync(
                await admin.PostAsJsonAsync($"{ruta}/estado", new CambiarEstadoCelularRequest(estado)), pedido);
        }

        await ProblemaAsync(
            await admin.PutAsJsonAsync($"{ruta}/reserva/vencimiento", new ExtenderReservaRequest(DateTimeOffset.UtcNow.AddDays(2))),
            HttpStatusCode.Conflict,
            "reserva_no_activa");
        await ProblemaAsync(
            await admin.PostAsJsonAsync($"{ruta}/reserva/cancelar", new CancelarReservaRequest("Se arrepintió")),
            HttpStatusCode.Conflict,
            "reserva_no_activa");
        using var contenido = new MultipartFormDataContent();
        contenido.Add(new ByteArrayContent(Jpeg), "foto", "foto.jpg");
        await ProblemaAsync(await admin.PostAsync($"{ruta}/fotos", contenido), HttpStatusCode.Conflict, "celular_no_editable");
        await ProblemaAsync(await admin.DeleteAsync($"{ruta}/fotos/{fotoId}"), HttpStatusCode.Conflict, "celular_no_editable");
        await ProblemaAsync(
            await admin.PutAsJsonAsync($"{ruta}/fotos/orden", new ReordenarFotosRequest([fotoId])),
            HttpStatusCode.Conflict,
            "celular_no_editable");
        Assert.Equal(antes, await FotoDeLaBaseAsync(api));

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{ruta}/costo", new CambiarCostoCompraRequest(500_000m))).StatusCode);
        Assert.True((await admin.PostAsJsonAsync($"{ruta}/gastos", new AgregarGastoRequest("Pantalla", 10_000m))).IsSuccessStatusCode);
        Assert.Equal(("reservado", (Guid?)pedido.Id), await CelularEnLaBaseAsync(api, iphoneId));
    }

    /// <summary>
    /// La ficha y la lista de ventas nombran el pedido con los campos que lee el panel (<c>reservadoPorPedido</c> y
    /// <c>pedido</c>, con <c>id</c> y <c>numero</c>), sin sumar el costo a quien no lo puede ver; a mano, van en null.
    /// </summary>
    [Fact]
    public async Task La_ficha_y_las_ventas_dicen_de_que_pedido_es_el_iphone()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var iphoneId = await PublicarIphoneAsync(admin);
        var aManoId = await PublicarIphoneAsync(admin, Imeis[1]);
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);
        var pedido = await PedidoAsync(await PedirAsync(ana, 850_000m, [iphoneId]));

        async Task<JsonElement> LeerAsync(string ruta) => JsonDocument.Parse(await recepcion.GetStringAsync(ruta)).RootElement;
        void AssertPedido(JsonElement campo) => Assert.Equal(
            [("id", pedido.Id.ToString()), ("numero", pedido.Numero)],
            campo.EnumerateObject().Select(p => (p.Name, p.Value.GetString()!)));

        var reservado = await LeerAsync($"{RutaCelulares}/{iphoneId}");
        AssertPedido(reservado.GetProperty("reservadoPorPedido"));
        Assert.Equal(JsonValueKind.Null, reservado.GetProperty("reservaActiva").ValueKind);
        Assert.Equal(JsonValueKind.Null, (await LeerAsync($"{RutaCelulares}/{aManoId}")).GetProperty("reservadoPorPedido").ValueKind);

        await AssertEntregadoAsync(await EntregarAsync(recepcion, pedido.Id, 850_000m, "efectivo", (iphoneId, "30_dias")));
        var aMano = await admin.PostAsJsonAsync(
            $"{RutaCelulares}/{aManoId}/venta", new VenderCelularRequest(null, null, "efectivo", "30_dias"));
        Assert.Equal(HttpStatusCode.Created, aMano.StatusCode);

        var vendido = await LeerAsync($"{RutaCelulares}/{iphoneId}");
        Assert.Equal(JsonValueKind.Null, vendido.GetProperty("reservadoPorPedido").ValueKind);
        AssertPedido(vendido.GetProperty("venta").GetProperty("pedido"));
        var ventas = (await LeerAsync($"{RutaCelulares}/ventas")).GetProperty("items").EnumerateArray()
            .ToDictionary(v => v.GetProperty("celularId").GetGuid());
        AssertPedido(ventas[iphoneId].GetProperty("pedido"));
        Assert.Equal(JsonValueKind.Null, ventas[aManoId].GetProperty("pedido").ValueKind);
        Assert.All(
            [vendido.GetProperty("venta"), ventas[iphoneId]],
            v => Assert.Equal(
                (JsonValueKind.Null, JsonValueKind.Null), (v.GetProperty("costoTotal").ValueKind, v.GetProperty("ganancia").ValueKind)));
    }

    /// <summary>
    /// Los mismos dos iPhones y las mismas dos fundas, puestos al revés: con el de id menor bloqueado, si cada pedido los
    /// tomara en el orden de su carrito quedarían esperándose uno al otro.
    /// </summary>
    [Fact]
    public async Task Carritos_cruzados_de_dos_iphones_no_se_traban()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        Guid[] iphones = [await PublicarIphoneAsync(admin, Imeis[0]), await PublicarIphoneAsync(admin, Imeis[1])];
        Guid[] fundas = [await PublicarFundaAsync(admin), await PublicarFundaAsync(admin)];
        var (a, b) = (iphones.Min(), iphones.Max());
        var ana = await CompradorAsync(api, "uid-ana");
        var beto = await CompradorAsync(api, "uid-beto");

        for (var ronda = 0; ronda < 5; ronda++)
        {
            await PonerEnElCarritoAsync(ana, [fundas[0], fundas[1]], a, b);
            await PonerEnElCarritoAsync(beto, [fundas[1], fundas[0]], b, a);
            var (primero, segundo) = ronda % 2 == 0 ? (ana, beto) : (beto, ana);

            var respuestas = await ALaVezAsync(
                api, a, () => PedirAsync(primero, 1_750_000m, [a, b]), () => PedirAsync(segundo, 1_750_000m, [b, a]));

            var ganador = await PedidoAsync(respuestas[0]);
            var problema = await ProblemaAsync(respuestas[1], HttpStatusCode.Conflict, "celulares_no_disponibles");
            Assert.Equal(2, problema.GetProperty("celulares").GetArrayLength());
            foreach (var id in iphones)
            {
                Assert.Equal(("reservado", (Guid?)ganador.Id), await CelularEnLaBaseAsync(api, id));
            }

            foreach (var id in fundas)
            {
                Assert.Equal(1, await StockReservadoAsync(api, id));
            }

            Assert.Equal(HttpStatusCode.OK, (await primero.PostAsync($"{RutaPedidos}/{ganador.Id}/cancelar", null)).StatusCode);
        }

        Assert.Equal(5, await CantidadDePedidosAsync(api));
        Assert.Equal(0, await TrabasCruzadasAsync(api));
    }

    /// <summary>Cada uno con su iPhone y las mismas fundas al revés: entran los dos, sin trabarse, y las reservas suman bien.</summary>
    [Fact]
    public async Task Dos_iphones_distintos_con_los_mismos_accesorios_cruzados_entran_los_dos()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (deAna, deBeto) = (await PublicarIphoneAsync(admin, Imeis[0]), await PublicarIphoneAsync(admin, Imeis[1]));
        Guid[] fundas = [await PublicarFundaAsync(admin), await PublicarFundaAsync(admin)];
        var ana = await CompradorAsync(api, "uid-ana");
        var beto = await CompradorAsync(api, "uid-beto");

        for (var ronda = 0; ronda < 5; ronda++)
        {
            await PonerEnElCarritoAsync(ana, [fundas[0], fundas[1]], deAna);
            await PonerEnElCarritoAsync(beto, [fundas[1], fundas[0]], deBeto);

            Task<HttpResponseMessage>[] pedidos = [];
            await ConLaFilaBloqueadaAsync(api, "variantes_producto", fundas.Min(), async esperarBloqueadas =>
            {
                pedidos = [PedirAsync(ana, 900_000m, [deAna]), PedirAsync(beto, 900_000m, [deBeto])];
                await esperarBloqueadas(2);
            });
            var respuestas = await Task.WhenAll(pedidos);

            var creados = new[] { await PedidoAsync(respuestas[0]), await PedidoAsync(respuestas[1]) };
            Assert.Equal((2, 2), (await StockReservadoAsync(api, fundas[0]), await StockReservadoAsync(api, fundas[1])));
            var cancelados = await Task.WhenAll(
                ana.PostAsync($"{RutaPedidos}/{creados[0].Id}/cancelar", null),
                beto.PostAsync($"{RutaPedidos}/{creados[1].Id}/cancelar", null));
            Assert.All(cancelados, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            Assert.Equal((0, 0), (await StockReservadoAsync(api, fundas[0]), await StockReservadoAsync(api, fundas[1])));
        }

        Assert.Equal(0, await TrabasCruzadasAsync(api));
    }

    /// <summary>
    /// Ana pide A y B (los bloquea en ese orden) mientras Beto guarda en su carrito B y A: la fila de su carrito apunta al
    /// celular y toma un bloqueo compartido sobre él. Ana ya espera A cuando Beto, con B tomado, llega a A. Van varias rondas
    /// porque el orden en que se insertan las filas del carrito depende de sus ids, que son al azar.
    /// </summary>
    [Theory]
    [InlineData("reemplazar")]
    [InlineData("fusionar")]
    public async Task Guardar_en_el_carrito_dos_iphones_que_otro_esta_pidiendo_no_se_traba(string accion)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        Guid[] iphones = [await PublicarIphoneAsync(admin, Imeis[0]), await PublicarIphoneAsync(admin, Imeis[1])];
        var (a, b) = (iphones.Min(), iphones.Max());
        var ana = await CompradorAsync(api, "uid-ana");
        var beto = await CompradorAsync(api, "uid-beto");
        var carrito = new CarritoRequest([], [b, a]);

        for (var ronda = 0; ronda < 6; ronda++)
        {
            await PonerEnElCarritoAsync(ana, [], a, b);
            await PonerEnElCarritoAsync(beto, []);

            var respuestas = await ALaVezAsync(
                api,
                a,
                () => PedirAsync(ana, 1_700_000m, [a, b]),
                () => accion == "fusionar"
                    ? beto.PostAsJsonAsync($"{RutaCarrito}/fusionar", carrito)
                    : beto.PutAsJsonAsync(RutaCarrito, carrito));

            var pedido = await PedidoAsync(respuestas[0]);
            Assert.Equal([b, a], (await CarritoAsync(respuestas[1])).Celulares.Select(c => c.CelularId));
            Assert.Equal([b, a], await GuardadosAsync(api));
            foreach (var id in iphones)
            {
                Assert.Equal(("reservado", (Guid?)pedido.Id), await CelularEnLaBaseAsync(api, id));
            }

            Assert.Equal(HttpStatusCode.OK, (await ana.PostAsync($"{RutaPedidos}/{pedido.Id}/cancelar", null)).StatusCode);
        }

        Assert.Equal(0, await TrabasCruzadasAsync(api));
    }

    /// <summary>Lo mismo con dos variantes de accesorios: la fila del carrito también apunta a la variante.</summary>
    [Theory]
    [InlineData("reemplazar")]
    [InlineData("fusionar")]
    public async Task Guardar_en_el_carrito_dos_accesorios_que_otro_esta_pidiendo_no_se_traba(string accion)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        Guid[] fundas = [await PublicarFundaAsync(admin), await PublicarFundaAsync(admin)];
        var (a, b) = (fundas.Min(), fundas.Max());
        var ana = await CompradorAsync(api, "uid-ana");
        var beto = await CompradorAsync(api, "uid-beto");
        var carrito = new CarritoRequest([new ItemDeCarritoRequest(b, 1), new ItemDeCarritoRequest(a, 1)]);

        for (var ronda = 0; ronda < 6; ronda++)
        {
            await PonerEnElCarritoAsync(ana, [a, b]);
            await PonerEnElCarritoAsync(beto, []);

            Task<HttpResponseMessage>? pedir = null;
            Task<HttpResponseMessage>? guardar = null;
            await ConLaFilaBloqueadaAsync(api, "variantes_producto", a, async esperarBloqueadas =>
            {
                pedir = PedirAsync(ana, 50_000m, []);
                await esperarBloqueadas(1);
                guardar = accion == "fusionar"
                    ? beto.PostAsJsonAsync($"{RutaCarrito}/fusionar", carrito)
                    : beto.PutAsJsonAsync(RutaCarrito, carrito);
                await esperarBloqueadas(2);
            });
            var respuestas = await Task.WhenAll(pedir!, guardar!);

            var pedido = await PedidoAsync(respuestas[0]);
            Assert.Equal([b, a], (await CarritoAsync(respuestas[1])).Items.Select(i => i.VarianteId));
            Assert.Equal((1, 1), (await StockReservadoAsync(api, a), await StockReservadoAsync(api, b)));
            Assert.Equal(HttpStatusCode.OK, (await ana.PostAsync($"{RutaPedidos}/{pedido.Id}/cancelar", null)).StatusCode);
        }

        Assert.Equal(0, await TrabasCruzadasAsync(api));
    }

    /// <summary>
    /// Lo mismo cuando quien mueve esas dos variantes es el local: una venta de mostrador, una compra a un proveedor o la
    /// anulación de cualquiera de las dos las bloquean por id mientras Beto las guarda en su carrito al revés.
    /// </summary>
    [Theory]
    [InlineData("venta")]
    [InlineData("anular_venta")]
    [InlineData("compra")]
    [InlineData("anular_compra")]
    public async Task Guardar_en_el_carrito_dos_accesorios_que_el_local_esta_moviendo_no_se_traba(string accion)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        Guid[] fundas = [await PublicarFundaAsync(admin), await PublicarFundaAsync(admin)];
        var (a, b) = (fundas.Min(), fundas.Max());
        var beto = await CompradorAsync(api, "uid-beto");
        var carrito = new CarritoRequest([new ItemDeCarritoRequest(b, 1), new ItemDeCarritoRequest(a, 1)]);
        var esVenta = accion.EndsWith("venta", StringComparison.Ordinal);
        var ruta = esVenta ? "/api/v1/mostrador/ventas" : AyudasCompras.RutaCompras;
        var proveedorId = esVenta ? Guid.Empty : await AyudasCompras.ProveedorAsync(admin);
        Task<HttpResponseMessage> RegistrarAsync() => esVenta
            ? admin.PostAsJsonAsync(
                ruta, new RegistrarVentaRequest([new ItemDeVentaRequest(a, 1, null), new ItemDeVentaRequest(b, 1, null)], "efectivo"))
            : AyudasCompras.ComprarAsync(admin, proveedorId, (a, 1, 100m), (b, 1, 100m));
        Task<HttpResponseMessage> AnularAsync(Guid id) =>
            admin.PostAsJsonAsync($"{ruta}/{id}/anular", new AnularVentaRequest("Se cargó mal"));
        async Task<Guid> RegistradaAsync(HttpResponseMessage respuesta)
        {
            Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
            return (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        for (var ronda = 0; ronda < 6; ronda++)
        {
            await PonerEnElCarritoAsync(beto, []);
            var anular = accion.StartsWith("anular", StringComparison.Ordinal);
            var anterior = anular ? await RegistradaAsync(await RegistrarAsync()) : Guid.Empty;

            Task<HttpResponseMessage>? mover = null;
            Task<HttpResponseMessage>? guardar = null;
            await ConLaFilaBloqueadaAsync(api, "variantes_producto", a, async esperarBloqueadas =>
            {
                mover = anular ? AnularAsync(anterior) : RegistrarAsync();
                await esperarBloqueadas(1);
                guardar = beto.PutAsJsonAsync(RutaCarrito, carrito);
                await esperarBloqueadas(2);
            });
            var respuestas = await Task.WhenAll(mover!, guardar!);

            Assert.Equal([b, a], (await CarritoAsync(respuestas[1])).Items.Select(i => i.VarianteId));
            if (anular)
            {
                Assert.True(respuestas[0].StatusCode == HttpStatusCode.OK, await respuestas[0].Content.ReadAsStringAsync());
            }
            else
            {
                var esperado = esVenta ? 4 : 6;
                var id = await RegistradaAsync(respuestas[0]);
                Assert.Equal((esperado, esperado), (await StockAsync(api, a), await StockAsync(api, b)));
                Assert.Equal(HttpStatusCode.OK, (await AnularAsync(id)).StatusCode);
            }

            Assert.Equal((5, 5), (await StockAsync(api, a), await StockAsync(api, b)));
        }

        Assert.Equal(0, await TrabasCruzadasAsync(api));
    }

    /// <summary>
    /// El primer pedido (con 2 iPhones) todavía no terminó cuando la misma cuenta, desde otra pestaña, cambia el carrito y
    /// pide un tercero: el segundo pedido espera y ve los dos reservados.
    /// </summary>
    [Fact]
    public async Task Dos_pedidos_a_la_vez_de_una_cuenta_no_pasan_el_tope_de_dos_iphones()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ids = new List<Guid>();
        foreach (var imei in Imeis)
        {
            ids.Add(await PublicarIphoneAsync(admin, imei));
        }

        var (a, b, c) = (ids[0], ids[1], ids[2]);
        var ana = await CompradorAsync(api, "uid-ana", a, b);

        var respuestas = await ALaVezAsync(
            api,
            a,
            () => PedirAsync(ana, 1_700_000m, [a, b]),
            () => ana.PutAsJsonAsync(RutaCarrito, new CarritoRequest([], [c])),
            () => PedirAsync(ana, 850_000m, [c]));

        var pedido = await PedidoAsync(respuestas[0]);
        Assert.Equal(c, Assert.Single((await CarritoAsync(respuestas[1])).Celulares).CelularId);
        var problema = await ProblemaAsync(respuestas[2], HttpStatusCode.Conflict, "demasiados_celulares");
        Assert.Equal(2, problema.GetProperty("maximo").GetInt32());
        Assert.Equal(1, await CantidadDePedidosAsync(api));
        Assert.Equal(("reservado", (Guid?)pedido.Id), await CelularEnLaBaseAsync(api, a));
        Assert.Equal(("reservado", (Guid?)pedido.Id), await CelularEnLaBaseAsync(api, b));
        Assert.Equal(("disponible", (Guid?)null), await CelularEnLaBaseAsync(api, c));
    }

    [Fact]
    public async Task Confirmar_cuatro_veces_a_la_vez_el_mismo_carrito_crea_un_solo_pedido()
    {
        using var api = await CrearApiAsync();
        var iphoneId = await PublicarIphoneAsync(api.ClienteAdministrador());
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);

        Task<HttpResponseMessage>[] pedidos = [];
        await ConElCelularBloqueadoAsync(api, iphoneId, async esperarBloqueadas =>
        {
            pedidos = Enumerable.Range(0, 4).Select(_ => PedirAsync(ana, 850_000m, [iphoneId])).ToArray();
            await esperarBloqueadas(4);
        });
        var respuestas = await Task.WhenAll(pedidos);

        var pedido = await PedidoAsync(Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created));
        foreach (var respuesta in respuestas.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await ProblemaAsync(respuesta, HttpStatusCode.Conflict, "carrito_vacio");
        }

        Assert.Equal(("reservado", (Guid?)pedido.Id), await CelularEnLaBaseAsync(api, iphoneId));
        Assert.Equal(1, await CantidadDePedidosAsync(api));
    }

    /// <summary>
    /// La subida del comprobante (dentro del plazo) y el vigilante (con el plazo cumplido) esperan el mismo pedido: nunca
    /// queda el pago informado con el iPhone en la tienda, ni cancelado con el iPhone reservado.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task La_subida_a_la_vez_que_el_vigilante_deja_el_pago_y_el_iphone_coherentes(bool primeroLaSubida)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var datos = await admin.PutAsJsonAsync(
            "/api/v1/tienda/datos-para-transferir",
            new DatosParaTransferirRequest("punto.ios", "2850590940090418135201", "Punto iOS SRL", "Macro", null));
        Assert.Equal(HttpStatusCode.OK, datos.StatusCode);
        var iphoneId = await PublicarIphoneAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);
        var id = (await PedidoAsync(await PedirAsync(ana, 850_000m, [iphoneId], "transferencia"))).Id;

        async Task<HttpResponseMessage> SubirAsync()
        {
            using var formulario = new MultipartFormDataContent { { new ByteArrayContent(Jpeg), "archivo", "comprobante.jpg" } };
            return await ana.PostAsync($"{RutaPedidos}/{id}/comprobante", formulario);
        }

        Task<HttpResponseMessage>? subida = null;
        Task<int>? vigilante = null;
        await ConLaFilaBloqueadaAsync(api, "pedidos_tienda", id, async esperarBloqueadas =>
        {
            for (var turno = 1; turno <= 2; turno++)
            {
                if ((turno == 1) == primeroLaSubida)
                {
                    subida = SubirAsync();
                }
                else
                {
                    vigilante = VencerAsync(api, horas: 13);
                }

                await esperarBloqueadas(turno);
            }
        });
        var respuesta = await subida!;
        var vencidos = await vigilante!;

        var pedido = await EnLaBaseAsync(api, db => db.PedidosTienda.AsNoTracking().SingleAsync());
        var celular = await CelularEnLaBaseAsync(api, iphoneId);
        if (primeroLaSubida)
        {
            Assert.Equal((HttpStatusCode.OK, 0), (respuesta.StatusCode, vencidos));
            Assert.Equal(("pendiente", "informado"), (pedido.Estado, pedido.EstadoDePago));
            Assert.Equal(("reservado", (Guid?)id), celular);
        }
        else
        {
            await ProblemaAsync(respuesta, HttpStatusCode.Conflict, "pago_no_admite_comprobante");
            Assert.Equal(1, vencidos);
            Assert.Equal(("cancelado", "sin_pagar"), (pedido.Estado, pedido.EstadoDePago));
            Assert.Equal(("disponible", (Guid?)null), celular);
        }
    }

    /// <summary>Ana cancela mientras Beto pide el mismo iPhone: nunca queda en los dos, y soltarlo no le saca el suyo a Beto.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancelar_a_la_vez_que_otro_cliente_lo_pide_nunca_lo_deja_en_los_dos(bool primeroLaCancelacion)
    {
        using var api = await CrearApiAsync();
        var iphoneId = await PublicarIphoneAsync(api.ClienteAdministrador());
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);
        var beto = await CompradorAsync(api, "uid-beto", iphoneId);
        var deAna = (await PedidoAsync(await PedirAsync(ana, 850_000m, [iphoneId]))).Id;
        Func<Task<HttpResponseMessage>> cancelar = () => ana.PostAsync($"{RutaPedidos}/{deAna}/cancelar", null);
        Func<Task<HttpResponseMessage>> pedir = () => PedirAsync(beto, 850_000m, [iphoneId]);

        var respuestas = await (primeroLaCancelacion
            ? ALaVezAsync(api, iphoneId, cancelar, pedir)
            : ALaVezAsync(api, iphoneId, pedir, cancelar));

        Assert.Equal(HttpStatusCode.OK, respuestas[primeroLaCancelacion ? 0 : 1].StatusCode);
        if (primeroLaCancelacion)
        {
            var deBeto = await PedidoAsync(respuestas[1]);
            Assert.Equal(("reservado", (Guid?)deBeto.Id), await CelularEnLaBaseAsync(api, iphoneId));
        }
        else
        {
            await AssertNoDisponibleAsync(respuestas[0], iphoneId);
            Assert.Equal(("disponible", (Guid?)null), await CelularEnLaBaseAsync(api, iphoneId));
        }
    }

    [Fact]
    public async Task Al_cancelarlo_el_local_la_ficha_queda_oculta_con_venta_caida()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);

        async Task<PedidoDto> PedirDeNuevoAsync()
        {
            await PonerEnElCarritoAsync(ana, [], iphoneId);
            return await PedidoAsync(await PedirAsync(ana, 850_000m, [iphoneId]));
        }

        async Task AssertFichaAsync(string estado, bool ventaCaida, string? enElCatalogo)
        {
            var ficha = (await admin.GetFromJsonAsync<CelularDto>($"{RutaCelulares}/{iphoneId}"))!;
            Assert.Equal((estado, ventaCaida), (ficha.Estado, ficha.VentaCaida));
            var catalogo = (await api.Cliente().GetFromJsonAsync<List<CelularPublicoDto>>("/api/v1/publico/celulares"))!;
            Assert.Equal(enElCatalogo, catalogo.SingleOrDefault()?.Estado);
        }

        // El local: oculto, para volver a publicarlo.
        var primero = await PedidoAsync(await PedirAsync(ana, 850_000m, [iphoneId]));
        await AssertFichaAsync("reservado", false, "reservado");
        var cancelado = await admin.PostAsJsonAsync(
            $"/api/v1/pedidos/{primero.Id}/estado", new CambiarEstadoPedidoRequest("cancelado", "Se le rompió la pantalla"));
        Assert.Equal(HttpStatusCode.OK, cancelado.StatusCode);
        await AssertFichaAsync("oculto", true, null);
        await EstadoAsync(admin, iphoneId, "disponible");
        await AssertFichaAsync("disponible", false, "disponible");

        // El cliente: vuelve solo a la tienda.
        var segundo = await PedirDeNuevoAsync();
        Assert.Equal(HttpStatusCode.OK, (await ana.PostAsync($"{RutaPedidos}/{segundo.Id}/cancelar", null)).StatusCode);
        await AssertFichaAsync("disponible", false, "disponible");

        // El vencimiento: también. Si después lo ocultan a mano, no es una venta caída.
        var tercero = await PedirDeNuevoAsync();
        Assert.Equal(0, await VencerAsync(api, horas: 11.9));
        Assert.Equal(1, await VencerAsync(api, horas: 12.1));
        await AssertFichaAsync("disponible", false, "disponible");

        Assert.Equal(
            [
                $"reservado pedido:>{primero.Numero} precio_acordado:>850000.00 estado:disponible>reservado",
                $"reserva_cancelada pedido:>{primero.Numero} estado:reservado>oculto",
                $"reservado pedido:>{segundo.Numero} precio_acordado:>850000.00 estado:disponible>reservado",
                $"reserva_cancelada pedido:>{segundo.Numero} estado:reservado>disponible",
                $"reservado pedido:>{tercero.Numero} precio_acordado:>850000.00 estado:disponible>reservado",
                $"reserva_vencida pedido:>{tercero.Numero} estado:reservado>disponible",
            ],
            await AuditoriaDelCelularAsync(api, iphoneId));
    }

    /// <summary>Un carrito mezclado cuyo iPhone ya no está nunca se convierte, sin avisar, en un pedido de la funda sola.</summary>
    [Fact]
    public async Task Un_carrito_mezclado_con_el_iphone_no_disponible_no_pide_solo_los_accesorios()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var fundaId = await PublicarFundaAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [fundaId], iphoneId);
        await EstadoAsync(admin, iphoneId, "oculto");

        foreach (var total in new[] { 25_000m, 875_000m })
        {
            await AssertNoDisponibleAsync(await PedirAsync(ana, total, [iphoneId]), iphoneId);

            // La página de antes no manda celularesVistos: el texto le dice qué hacer.
            var viejo = await EnviarAsync(
                ana, HttpMethod.Post, RutaPedidos, $$"""{ "entrega": "retiro", "totalVisto": {{total.ToString(CultureInfo.InvariantCulture)}} }""");
            var problema = await ProblemaAsync(viejo, HttpStatusCode.Conflict, "carrito_desactualizado");
            Assert.Equal(
                "Tu carrito cambió. Actualizá la página, revisalo y confirmá de nuevo.", problema.GetProperty("title").GetString());
        }

        Assert.Equal((0, 0), (await CantidadDePedidosAsync(api), await StockReservadoAsync(api, fundaId)));
        var carrito = (await ana.GetFromJsonAsync<CarritoDto>(RutaCarrito))!;
        Assert.Equal((1, 1), (carrito.Items.Count, carrito.Celulares.Count));

        // Lo saca y pide la funda, con el cuerpo de siempre.
        await PonerEnElCarritoAsync(ana, [fundaId]);
        var solo = await PedidoAsync(await EnviarAsync(
            ana, HttpMethod.Post, RutaPedidos, """{ "entrega": "retiro", "totalVisto": 25000 }"""));
        Assert.Equal((25_000m, 0), (solo.Total, solo.Celulares.Count));
    }

    [Fact]
    public async Task El_imei_y_los_costos_no_viajan_al_cliente_ni_a_la_api_publica()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);
        var publico = api.Cliente();
        var cuerpo = $$"""{ "celulares": ["{{iphoneId}}"] }""";

        var textos = new List<string>();
        async Task<string> LeerAsync(HttpResponseMessage respuesta)
        {
            Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}");
            var texto = await respuesta.Content.ReadAsStringAsync();
            Assert.Contains(iphoneId.ToString(), texto, StringComparison.Ordinal);
            textos.Add(texto);
            return texto;
        }

        await LeerAsync(await publico.GetAsync("/api/v1/publico/celulares"));
        await LeerAsync(await publico.GetAsync($"/api/v1/publico/celulares/{iphoneId}"));
        await LeerAsync(await EnviarAsync(publico, HttpMethod.Post, RutaCarritoPublico, cuerpo));
        await LeerAsync(await ana.GetAsync(RutaCarrito));
        var creado = JsonDocument.Parse(await LeerAsync(await PedirAsync(ana, 850_000m, [iphoneId]))).RootElement;
        var id = creado.GetProperty("id").GetGuid();
        await LeerAsync(await ana.GetAsync(RutaPedidos));
        await LeerAsync(await ana.GetAsync($"{RutaPedidos}/{id}"));
        await LeerAsync(await admin.GetAsync("/api/v1/pedidos"));
        await LeerAsync(await admin.GetAsync($"/api/v1/pedidos/{id}"));
        var columna = await EnLaBaseAsync(
            api, db => db.Database.SqlQuery<string>($"SELECT celulares::text AS \"Value\" FROM pedidos_tienda").SingleAsync());
        Assert.Contains(iphoneId.ToString(), columna, StringComparison.Ordinal);
        textos.Add(columna);

        // Beto lo quería también: el error tampoco cuenta nada.
        var beto = await CompradorAsync(api, "uid-beto", iphoneId);
        textos.Add(await (await PedirAsync(beto, 850_000m, [iphoneId])).Content.ReadAsStringAsync());

        foreach (var texto in textos)
        {
            foreach (var valor in new[] { Imei, Imei[^4..], Costo, Gasto, "638260.9", "211739.1" })
            {
                Assert.DoesNotContain(valor, SinIds(texto), StringComparison.Ordinal);
            }

            Assert.DoesNotContain(
                Propiedades(JsonDocument.Parse(texto).RootElement),
                p => new[] { "imei", "serie", "costo", "gasto", "ganancia" }.Any(x => p.StartsWith(x, StringComparison.OrdinalIgnoreCase)));
        }
    }

    /// <summary>El texto sin los ids ni las fechas, que pueden tener por casualidad los mismos dígitos que se buscan.</summary>
    private static string SinIds(string json) =>
        Regex.Replace(json, "\"[0-9a-f]{8}-[0-9a-f-]{27}\"|\"\\d{4}-\\d{2}-\\d{2}T[^\"]*\"", "\"\"");

    private static IEnumerable<string> Propiedades(JsonElement elemento) => elemento.ValueKind switch
    {
        JsonValueKind.Object => elemento.EnumerateObject().SelectMany(p => Propiedades(p.Value).Prepend(p.Name)),
        JsonValueKind.Array => elemento.EnumerateArray().SelectMany(Propiedades),
        _ => [],
    };

    [Fact]
    public async Task La_foto_la_ven_el_dueno_y_el_panel_tambien_despues_de_ocultarlo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);
        var beto = await CompradorAsync(api, "uid-beto");
        var pedido = await PedidoAsync(await PedirAsync(ana, 850_000m, [iphoneId]));
        Assert.True(Assert.Single(pedido.Celulares).TieneFoto);
        var cancelado = await admin.PostAsJsonAsync(
            $"/api/v1/pedidos/{pedido.Id}/estado", new CambiarEstadoPedidoRequest("cancelado", "Se le rompió la pantalla"));
        Assert.Equal(HttpStatusCode.OK, cancelado.StatusCode);
        Assert.Equal(("oculto", (Guid?)null), await CelularEnLaBaseAsync(api, iphoneId));
        var mia = $"{RutaPedidos}/{pedido.Id}/celulares/{iphoneId}/foto";
        var delPanel = $"/api/v1/pedidos/{pedido.Id}/celulares/{iphoneId}/foto";
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));

        foreach (var respuesta in new[] { await ana.GetAsync(mia), await admin.GetAsync(delPanel), await recepcion.GetAsync(delPanel) })
        {
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Equal("image/jpeg", respuesta.Content.Headers.ContentType!.MediaType);
            Assert.Equal("nosniff", Assert.Single(respuesta.Headers.GetValues("X-Content-Type-Options")));
            Assert.Equal((true, TimeSpan.FromHours(1)), (respuesta.Headers.CacheControl!.Private, respuesta.Headers.CacheControl.MaxAge));
            Assert.Equal(Jpeg, await respuesta.Content.ReadAsByteArrayAsync());
        }

        await ProblemaAsync(await beto.GetAsync(mia), HttpStatusCode.NotFound, "foto_inexistente");
        await ProblemaAsync(
            await ana.GetAsync($"{RutaPedidos}/{pedido.Id}/celulares/{Guid.NewGuid()}/foto"), HttpStatusCode.NotFound, "foto_inexistente");
        await ProblemaAsync(
            await admin.GetAsync($"/api/v1/pedidos/{Guid.NewGuid()}/celulares/{iphoneId}/foto"), HttpStatusCode.NotFound, "foto_inexistente");
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync(delPanel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ana.GetAsync(delPanel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(mia)).StatusCode);
    }

    private static Task<HttpResponseMessage> EntregarAsync(
        HttpClient http, Guid pedidoId, decimal cobrado, string metodo, params (Guid CelularId, string Garantia)[] garantias) =>
        http.PostAsJsonAsync(
            $"/api/v1/pedidos/{pedidoId}/estado",
            new CambiarEstadoPedidoRequest(
                "entregado", null, cobrado, metodo, garantias.Select(g => new GarantiaDeCelularRequest(g.CelularId, g.Garantia)).ToList()));

    private static async Task AssertEntregadoAsync(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        Assert.Equal("entregado", (await respuesta.Content.ReadFromJsonAsync<PedidoPanelDto>())!.Estado);
    }

    /// <summary>Todo el libro de dinero, en orden: el origen, el id del origen, el tipo y el monto.</summary>
    private static async Task<List<(string Origen, Guid OrigenId, string Tipo, decimal Monto)>> LibroAsync(TestApi api)
    {
        var movimientos = await EnLaBaseAsync(
            api, db => db.MovimientosDeDinero.AsNoTracking().OrderBy(m => m.Fecha).ThenBy(m => m.Id).ToListAsync());
        return movimientos.Select(m => (m.Origen, m.OrigenId, m.Tipo, m.Monto)).ToList();
    }

    /// <summary>El resumen de ayer a mañana de Argentina: no depende de cruzar la medianoche.</summary>
    private static async Task<ResumenFinancieroDto> ResumenAsync(HttpClient admin)
    {
        var hoy = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime);
        return (await admin.GetFromJsonAsync<ResumenFinancieroDto>(
            $"/api/v1/finanzas/resumen?desde={hoy.AddDays(-1):yyyy-MM-dd}&hasta={hoy.AddDays(1):yyyy-MM-dd}"))!;
    }

    [Fact]
    public async Task Un_pedido_con_iphone_cuenta_una_sola_vez_en_el_libro_y_en_el_resumen()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var aMano = await AyudasFinanzas.CelularDisponibleAsync(admin, Imeis[1]);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PutAsJsonAsync($"{RutaCelulares}/{aMano.Id}/costo", new CambiarCostoCompraRequest(500_000m))).StatusCode);
        var ventaAMano = await AyudasFinanzas.VenderCelularAsync(api, admin, aMano.Id, 900_000m, "efectivo");
        var iphoneId = await PublicarIphoneAsync(admin, costoDeCompra: "600000", gastoDeArreglo: "20000");
        var fundaId = await PublicarFundaAsync(admin, costo: 9_000m);
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [fundaId], iphoneId);
        var pedido = await PedidoAsync(await PedirAsync(ana, 875_000m, [iphoneId]));

        await AssertEntregadoAsync(await EntregarAsync(admin, pedido.Id, 875_000m, "transferencia_bancaria", (iphoneId, "30_dias")));

        // Un solo ingreso, por lo cobrado y a nombre del pedido: la venta del iPhone no escribe en el libro.
        Assert.Equal(
            [("venta_celular", ventaAMano, "ingreso", 900_000m), ("pedido_web", pedido.Id, "ingreso", 875_000m)],
            await LibroAsync(api));
        var venta = await EnLaBaseAsync(api, db => db.VentasCelular.AsNoTracking().SingleAsync(v => v.CelularId == iphoneId));
        Assert.Equal(((Guid?)pedido.Id, (Guid?)null, 850_000m), (venta.PedidoId, venta.ReservaId, venta.PrecioFinal));
        Assert.Equal(((decimal?)620_000m, (decimal?)230_000m), (venta.CostoTotalSnapshot, venta.GananciaSnapshot));
        Assert.Equal(("30_dias", (int?)30), (venta.Garantia, venta.GarantiaDias));
        Assert.Equal(("vendido", (Guid?)null), await CelularEnLaBaseAsync(api, iphoneId));
        var funda = await EnLaBaseAsync(api, db => db.VariantesProducto.AsNoTracking().SingleAsync(v => v.Id == fundaId));
        Assert.Equal((4, 0), (funda.StockActual, funda.StockReservado));

        var resumen = await ResumenAsync(admin);
        Assert.Equal(new MontosPorFuenteDto(0m, 900_000m, 0m, 875_000m, 1_775_000m), resumen.Ventas);
        Assert.Equal(new MontosPorFuenteDto(0m, 500_000m, 0m, 629_000m, 1_129_000m), resumen.CostoDeLoVendido);
        Assert.Equal((646_000m, 646_000m), (resumen.GananciaBruta, resumen.GananciaNeta));
        Assert.Equal(1_775_000m, resumen.Cuentas.Sum(c => c.Ingresos));
        Assert.Equal((1_775_000m, 646_000m), (resumen.SerieDiaria.Sum(d => d.Ventas), resumen.SerieDiaria.Sum(d => d.GananciaNeta)));
        Assert.Empty(resumen.Advertencias);
    }

    /// <summary>Dos iPhones y una funda por $ 1.725.000, cobrados $ 1.700.000: lo vendido es lo cobrado, no los precios.</summary>
    [Fact]
    public async Task Con_dos_iphones_y_un_descuento_hay_dos_ventas_un_ingreso_y_el_resumen_usa_lo_cobrado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var uno = await PublicarIphoneAsync(admin, Imeis[0], "600000", "20000");
        var otro = await PublicarIphoneAsync(admin, Imeis[1], "550000.50", null);
        var fundaId = await PublicarFundaAsync(admin, costo: 9_000m);
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [fundaId], uno, otro);
        var pedido = await PedidoAsync(await PedirAsync(ana, 1_725_000m, [uno, otro]));

        await AssertEntregadoAsync(
            await EntregarAsync(admin, pedido.Id, 1_700_000m, "mercado_pago", (otro, "sin_garantia"), (uno, "60_dias")));

        Assert.Equal([("pedido_web", pedido.Id, "ingreso", 1_700_000m)], await LibroAsync(api));
        var ventas = await EnLaBaseAsync(api, db => db.VentasCelular.AsNoTracking().ToDictionaryAsync(v => v.CelularId));
        Assert.Equal(2, ventas.Count);
        Assert.Equal((850_000m, (decimal?)620_000m, "60_dias"), (ventas[uno].PrecioFinal, ventas[uno].CostoTotalSnapshot, ventas[uno].Garantia));
        Assert.Equal(
            (850_000m, (decimal?)550_000.50m, "sin_garantia"), (ventas[otro].PrecioFinal, ventas[otro].CostoTotalSnapshot, ventas[otro].Garantia));
        var resumen = await ResumenAsync(admin);
        Assert.Equal(new MontosPorFuenteDto(0m, 0m, 0m, 1_700_000m, 1_700_000m), resumen.Ventas);
        Assert.Equal(new MontosPorFuenteDto(0m, 0m, 0m, 1_179_000.50m, 1_179_000.50m), resumen.CostoDeLoVendido);
        Assert.Equal(520_999.50m, resumen.GananciaBruta);
        Assert.Equal(1_700_000m, resumen.Cuentas.Sum(c => c.Ingresos));
        Assert.Empty(resumen.Advertencias);
    }

    /// <summary>Aunque tenga un gasto cargado: sin el costo de compra queda aparte, y la funda del pedido sí da ganancia.</summary>
    [Fact]
    public async Task Un_iphone_sin_costo_lo_advierte_en_pedido_web()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin, costoDeCompra: null);
        var fundaId = await PublicarFundaAsync(admin, costo: 9_000m);
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [fundaId], iphoneId);
        var pedido = await PedidoAsync(await PedirAsync(ana, 875_000m, [iphoneId]));

        await AssertEntregadoAsync(await EntregarAsync(admin, pedido.Id, 875_000m, "efectivo", (iphoneId, "30_dias")));

        var venta = await EnLaBaseAsync(api, db => db.VentasCelular.AsNoTracking().SingleAsync());
        Assert.Equal(((decimal?)null, (decimal?)null), (venta.CostoTotalSnapshot, venta.GananciaSnapshot));
        var resumen = await ResumenAsync(admin);
        Assert.Equal((875_000m, 9_000m), (resumen.Ventas.PedidosWeb, resumen.CostoDeLoVendido.PedidosWeb));
        Assert.Equal((new SinCostoDto(1, 850_000m), 850_000m, 16_000m), (resumen.SinCosto, resumen.SinCostoPorFuente.PedidosWeb, resumen.GananciaBruta));
        var advertencia = Assert.Single(resumen.Advertencias);
        Assert.Equal(("costo_faltante", "pedido_web", 1), (advertencia.Codigo, advertencia.Fuente, advertencia.Cantidad));
    }

    [Fact]
    public async Task Cobrar_en_efectivo_con_la_caja_abierta_suma_una_vez_a_lo_esperado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);
        var pedido = await PedidoAsync(await PedirAsync(ana, 850_000m, [iphoneId]));
        var abierta = await admin.PostAsJsonAsync("/api/v1/finanzas/caja/abrir", new AbrirCajaRequest(10_000m));
        Assert.True(abierta.IsSuccessStatusCode, await abierta.Content.ReadAsStringAsync());

        await AssertEntregadoAsync(await EntregarAsync(admin, pedido.Id, 850_000m, "efectivo", (iphoneId, "30_dias")));

        var caja = (await admin.GetFromJsonAsync<CajaActualDto>("/api/v1/finanzas/caja"))!;
        Assert.Equal(860_000m, caja.Caja!.Esperado);
        Assert.Equal(850_000m, Assert.Single(caja.Movimientos, m => m.Origen == "pedido_web").Monto);
        Assert.DoesNotContain(caja.Movimientos, m => m.Origen == "venta_celular");
    }

    /// <summary>Las dos esperan el mismo pedido, con otro monto y otra garantía: vale solo la primera.</summary>
    [Fact]
    public async Task Dos_entregas_simultaneas_dejan_una_venta_y_un_ingreso()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var fundaId = await PublicarFundaAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [fundaId], iphoneId);
        var pedido = await PedidoAsync(await PedirAsync(ana, 875_000m, [iphoneId]));

        Task<HttpResponseMessage>? primera = null;
        Task<HttpResponseMessage>? segunda = null;
        await ConLaFilaBloqueadaAsync(api, "pedidos_tienda", pedido.Id, async esperarBloqueadas =>
        {
            primera = EntregarAsync(admin, pedido.Id, 875_000m, "efectivo", (iphoneId, "30_dias"));
            await esperarBloqueadas(1);
            segunda = EntregarAsync(admin, pedido.Id, 870_000m, "mercado_pago", (iphoneId, "60_dias"));
            await esperarBloqueadas(2);
        });

        await AssertEntregadoAsync(await primera!);
        await ProblemaAsync(await segunda!, HttpStatusCode.Conflict, "transicion_invalida");
        Assert.Equal([("pedido_web", pedido.Id, "ingreso", 875_000m)], await LibroAsync(api));
        var venta = await EnLaBaseAsync(api, db => db.VentasCelular.AsNoTracking().SingleAsync());
        Assert.Equal((iphoneId, "30_dias", "efectivo"), (venta.CelularId, venta.Garantia, venta.MetodoPagoSaldo));
        var funda = await EnLaBaseAsync(api, db => db.VariantesProducto.AsNoTracking().SingleAsync());
        Assert.Equal((4, 0), (funda.StockActual, funda.StockReservado));
        Assert.Equal(1, await EnLaBaseAsync(api, db => db.MovimientosStock.CountAsync(m => m.Tipo == "venta")));
    }

    /// <summary>
    /// Entregarlo mientras el cliente o el local lo cancelan, o mientras se vence: gana el primero entero. O vendido y
    /// cobrado, o cancelado con todo liberado y sin plata.
    /// </summary>
    [Theory]
    [InlineData("local", true)]
    [InlineData("local", false)]
    [InlineData("cliente", true)]
    [InlineData("cliente", false)]
    [InlineData("vencimiento", true)]
    [InlineData("vencimiento", false)]
    public async Task Entregar_a_la_vez_que_se_cae_el_pedido_gana_el_primero_entero(string origen, bool primeroLaEntrega)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var fundaId = await PublicarFundaAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [fundaId], iphoneId);
        var id = (await PedidoAsync(await PedirAsync(ana, 875_000m, [iphoneId]))).Id;

        // Devuelve si lo canceló; si no, revisa que haya respondido 409 sin tocar nada.
        async Task<bool> CaerAsync()
        {
            if (origen == "vencimiento")
            {
                return await VencerAsync(api, horas: 13) == 1;
            }

            var respuesta = origen == "cliente"
                ? await ana.PostAsync($"{RutaPedidos}/{id}/cancelar", null)
                : await admin.PostAsJsonAsync($"/api/v1/pedidos/{id}/estado", new CambiarEstadoPedidoRequest("cancelado", "No vino"));
            if (respuesta.StatusCode != HttpStatusCode.OK)
            {
                await ProblemaAsync(respuesta, HttpStatusCode.Conflict, "transicion_invalida");
            }

            return respuesta.StatusCode == HttpStatusCode.OK;
        }

        Task<HttpResponseMessage>? entrega = null;
        Task<bool>? caida = null;
        await ConLaFilaBloqueadaAsync(api, "pedidos_tienda", id, async esperarBloqueadas =>
        {
            for (var turno = 1; turno <= 2; turno++)
            {
                if ((turno == 1) == primeroLaEntrega)
                {
                    entrega = EntregarAsync(admin, id, 875_000m, "efectivo", (iphoneId, "30_dias"));
                }
                else
                {
                    caida = CaerAsync();
                }

                await esperarBloqueadas(turno);
            }
        });
        var respuesta = await entrega!;
        Assert.Equal(!primeroLaEntrega, await caida!);

        var pedido = await EnLaBaseAsync(api, db => db.PedidosTienda.AsNoTracking().SingleAsync());
        var celular = await CelularEnLaBaseAsync(api, iphoneId);
        var funda = await EnLaBaseAsync(api, db => db.VariantesProducto.AsNoTracking().SingleAsync());
        var ventas = await EnLaBaseAsync(api, db => db.VentasCelular.CountAsync());
        if (primeroLaEntrega)
        {
            await AssertEntregadoAsync(respuesta);
            Assert.Equal(("entregado", "pagado", 1), (pedido.Estado, pedido.EstadoDePago, ventas));
            Assert.Equal(("vendido", (Guid?)null), celular);
            Assert.Equal((4, 0), (funda.StockActual, funda.StockReservado));
            Assert.Equal([("pedido_web", id, "ingreso", 875_000m)], await LibroAsync(api));
        }
        else
        {
            await ProblemaAsync(respuesta, HttpStatusCode.Conflict, "transicion_invalida");
            Assert.Equal(("cancelado", "sin_pagar", 0), (pedido.Estado, pedido.EstadoDePago, ventas));
            Assert.Equal((origen == "local" ? "oculto" : "disponible", (Guid?)null), celular);
            Assert.Equal((5, 0), (funda.StockActual, funda.StockReservado));
            Assert.Empty(await LibroAsync(api));
        }

        Assert.Equal(0, await TrabasCruzadasAsync(api));
    }

    /// <summary>Todas las filas de lo que toca una entrega o una acción a mano sobre un celular, tal como están guardadas.</summary>
    private static async Task<string> FotoDeLaBaseAsync(TestApi api)
    {
        string[] tablas =
        [
            "pedidos_tienda", "celulares_en_venta", "ventas_celular", "variantes_producto", "movimientos_stock",
            "movimientos_dinero", "auditoria", "notificaciones", "reservas_celular", "fotos_celular",
        ];
        var cadena = await EnLaBaseAsync(api, db => Task.FromResult(db.Database.GetConnectionString()!));
        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync();
        var foto = new StringBuilder();
        foreach (var tabla in tablas)
        {
            await using var leer = new NpgsqlCommand(
                $"SELECT coalesce(string_agg(t::text, chr(10) ORDER BY t::text), '') FROM {tabla} t", conexion);
            foto.Append(tabla).Append('\n').Append((string)(await leer.ExecuteScalarAsync())!).Append('\n');
        }

        return foto.ToString();
    }

    /// <summary>
    /// Cualquier falla deja la base exactamente igual. La última recién aparece al anotar el ingreso, con el stock ya
    /// descontado y los equipos ya vendidos en memoria.
    /// </summary>
    [Theory]
    [InlineData("sin_garantia_elegida", 409, "garantia_requerida")]
    [InlineData("garantia_que_no_existe", 400, "garantia_invalida")]
    [InlineData("reservado_por_otro_pedido", 409, "celular_no_reservado")]
    [InlineData("ya_no_esta_reservado", 409, "celular_no_reservado")]
    [InlineData("sin_stock_de_la_funda", 409, "stock_insuficiente")]
    [InlineData("metodo_sin_cuenta", 409, "cuenta_no_configurada")]
    public async Task Si_la_entrega_falla_no_cambia_nada(string caso, int estado, string codigo)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (uno, otro) = (await PublicarIphoneAsync(admin, Imeis[0]), await PublicarIphoneAsync(admin, Imeis[1]));
        var fundaId = await PublicarFundaAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [fundaId], uno, otro);
        var pedido = await PedidoAsync(await PedirAsync(ana, 1_725_000m, [uno, otro]));
        var garantias = new List<(Guid, string)> { (uno, "30_dias"), (otro, "30_dias") };
        switch (caso)
        {
            case "sin_garantia_elegida":
                garantias.RemoveAt(1);
                break;
            case "garantia_que_no_existe":
                garantias[1] = (otro, "90_dias");
                break;
            case "reservado_por_otro_pedido":
                var fundaDeBeto = await PublicarFundaAsync(admin);
                var beto = await CompradorAsync(api, "uid-beto");
                await PonerEnElCarritoAsync(beto, [fundaDeBeto]);
                var deBeto = (await PedidoAsync(await PedirAsync(beto, 25_000m, []))).Id;
                await EnLaBaseAsync(api, db => db.Database.ExecuteSqlAsync(
                    $"UPDATE celulares_en_venta SET reservado_por_pedido_id = {deBeto} WHERE id = {otro}"));
                break;
            case "ya_no_esta_reservado":
                await EnLaBaseAsync(api, db => db.Database.ExecuteSqlAsync(
                    $"UPDATE celulares_en_venta SET reservado_por_pedido_id = NULL, estado = 'disponible' WHERE id = {otro}"));
                break;
            case "sin_stock_de_la_funda":
                await EnLaBaseAsync(api, db => db.Database.ExecuteSqlAsync(
                    $"UPDATE variantes_producto SET stock_actual = 0, stock_reservado = 0 WHERE id = {fundaId}"));
                break;
            default:
                await EnLaBaseAsync(api, db => db.Database.ExecuteSqlAsync(
                    $"DELETE FROM cuentas_metodos_pago WHERE metodo_pago = 'mercado_pago'"));
                break;
        }

        var antes = await FotoDeLaBaseAsync(api);
        var problema = await ProblemaAsync(
            await EntregarAsync(admin, pedido.Id, 1_725_000m, "mercado_pago", [.. garantias]), (HttpStatusCode)estado, codigo);

        Assert.Equal(antes, await FotoDeLaBaseAsync(api));
        if (codigo == "garantia_requerida")
        {
            Assert.Equal(otro, Assert.Single(problema.GetProperty("celulares").EnumerateArray()).GetGuid());

            // El panel de antes no manda garantías: el texto le dice qué hacer.
            var viejo = await EnviarAsync(
                admin,
                HttpMethod.Post,
                $"/api/v1/pedidos/{pedido.Id}/estado",
                """{ "estado": "entregado", "montoCobrado": 1725000, "metodoPago": "efectivo" }""");
            Assert.Equal(
                "Elegí la garantía de cada iPhone para entregar el pedido. Si no ves la opción, actualizá la página.",
                (await ProblemaAsync(viejo, HttpStatusCode.Conflict, "garantia_requerida")).GetProperty("title").GetString());

            // Ni una lista con huecos rompe nada.
            var conHuecos = await EnviarAsync(
                admin,
                HttpMethod.Post,
                $"/api/v1/pedidos/{pedido.Id}/estado",
                """{ "estado": "entregado", "montoCobrado": 1725000, "metodoPago": "efectivo", "garantias": [null, {}, { "garantia": "30_dias" }] }""");
            await ProblemaAsync(conHuecos, HttpStatusCode.Conflict, "garantia_requerida");
            Assert.Equal(antes, await FotoDeLaBaseAsync(api));
        }
    }

    /// <summary>
    /// Recepción entrega (le alcanza con <c>pedidos.gestionar</c>) y ve la venta sin costo ni ganancia; el Administrador los
    /// ve. El cliente no recibe el IMEI ni nada de eso, tampoco después de la entrega.
    /// </summary>
    [Fact]
    public async Task Sin_ver_costos_la_venta_del_pedido_llega_sin_costo_ni_ganancia()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphoneId = await PublicarIphoneAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana", iphoneId);
        var pedido = await PedidoAsync(await PedirAsync(ana, 850_000m, [iphoneId]));
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));

        var entrega = await EntregarAsync(recepcion, pedido.Id, 850_000m, "efectivo", (iphoneId, "30_dias"));
        await AssertEntregadoAsync(entrega);

        var lista = Assert.Single((await recepcion.GetFromJsonAsync<PagedResult<VentaResumenDto>>($"{RutaCelulares}/ventas"))!.Items);
        Assert.Equal((iphoneId, 850_000m, "30_dias"), (lista.CelularId, lista.PrecioFinal, lista.Garantia));
        Assert.Equal(((decimal?)null, (decimal?)null), (lista.CostoTotal, lista.Ganancia));
        var ficha = (await recepcion.GetFromJsonAsync<CelularDto>($"{RutaCelulares}/{iphoneId}"))!;
        Assert.Null(ficha.Costos);
        Assert.Equal(("vendido", (decimal?)null, (decimal?)null), (ficha.Estado, ficha.Venta!.CostoTotal, ficha.Venta.Ganancia));

        var completa = Assert.Single((await admin.GetFromJsonAsync<PagedResult<VentaResumenDto>>($"{RutaCelulares}/ventas"))!.Items);
        Assert.Equal(((decimal?)638_260.90m, (decimal?)211_739.10m), (completa.CostoTotal, completa.Ganancia));
        var fichaCompleta = (await admin.GetFromJsonAsync<CelularDto>($"{RutaCelulares}/{iphoneId}"))!;
        Assert.Equal(((decimal?)638_260.90m, (decimal?)211_739.10m), (fichaCompleta.Venta!.CostoTotal, fichaCompleta.Venta.Ganancia));

        // Los valores, en ninguna respuesta de quien no los puede ver; el IMEI (ni sus últimos 4), en ninguna del cliente.
        string[] montos = [Costo, Gasto, "638260.9", "211739.1"];
        foreach (var ruta in new[] { $"{RutaCelulares}/ventas", $"{RutaCelulares}/{iphoneId}", "/api/v1/pedidos", $"/api/v1/pedidos/{pedido.Id}" })
        {
            var texto = await recepcion.GetStringAsync(ruta);
            Assert.All(montos, m => Assert.DoesNotContain(m, texto, StringComparison.Ordinal));
        }

        var delCliente = new List<string> { await entrega.Content.ReadAsStringAsync() };
        foreach (var ruta in new[] { RutaPedidos, $"{RutaPedidos}/{pedido.Id}", RutaCarrito })
        {
            delCliente.Add(await ana.GetStringAsync(ruta));
        }

        foreach (var texto in delCliente)
        {
            Assert.All([.. montos, Imei, Imei[^4..]], v => Assert.DoesNotContain(v, SinIds(texto), StringComparison.Ordinal));
            Assert.DoesNotContain(
                Propiedades(JsonDocument.Parse(texto).RootElement),
                p => new[] { "imei", "serie", "costo", "gasto", "ganancia" }.Any(x => p.StartsWith(x, StringComparison.OrdinalIgnoreCase)));
        }

        // Lo que quedó en la auditoría del equipo tampoco dice cuánto costó.
        var vendido = await EnLaBaseAsync(
            api, db => db.Auditoria.AsNoTracking().SingleAsync(r => r.EntidadId == iphoneId && r.Accion == "vendido"));
        Assert.Equal(["venta", "pedido", "precio_final", "garantia", "estado"], vendido.Cambios.Select(c => c.Campo));
    }

    /// <summary>Junta lo que registra la API, para revisar que no aparezca ningún dato sensible.</summary>
    private sealed class LogsCapturados : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Mensajes { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Mensajes.Enqueue($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
