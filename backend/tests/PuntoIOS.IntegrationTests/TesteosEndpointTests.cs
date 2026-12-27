using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Testeos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Testeos;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>Testeo rápido del equipo contra PostgreSQL real (requiere la migración <c>Testeos</c>).</summary>
public class TesteosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string RutaPublica = "/api/v1/publico/testeos";

    private static readonly Dictionary<string, string?> LimitesAltos = new() { ["Testeos:PedidosPorMinutoPorIp"] = "10000" };

    private static readonly ResultadoDePrueba[] Resultados =
        [new("camara_trasera", "falla"), new("microfono", "anda"), new("senal", "sin_probar")];

    private static async Task<TesteoIniciadoDto> IniciarAsync(HttpClient http, string ruta)
    {
        var respuesta = await http.PostAsync(ruta, null);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<TesteoIniciadoDto>())!;
    }

    private static Task<HttpResponseMessage> CompletarAsync(
        HttpClient http, string? codigo, IReadOnlyList<ResultadoDePrueba?>? resultados, string? notas = null) =>
        http.PostAsJsonAsync($"{RutaPublica}/resultado", new CompletarTesteoRequest(codigo, resultados, notas));

    private static Task<HttpResponseMessage> ConsultarAsync(HttpClient http, string? codigo) =>
        http.PostAsJsonAsync($"{RutaPublica}/consulta", new ConsultaTesteoRequest(codigo));

    private static async Task<string?> RechazoAsync(HttpResponseMessage respuesta, HttpStatusCode estado)
    {
        Assert.Equal(estado, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();
    }

    [Fact]
    public async Task De_punta_a_punta_en_una_orden_el_resultado_queda_en_la_ficha_y_en_el_historial()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var iphone = api.Cliente();
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        var ruta = $"{AyudasOrdenes.Ruta}/{orden.Id}/testeos";

        var iniciado = await IniciarAsync(admin, ruta);
        var consulta = await ConsultarAsync(iphone, iniciado.Codigo);
        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        Assert.Equal("no-store", consulta.Headers.CacheControl?.ToString());
        var publico = await consulta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Apple iPhone 13", publico.GetProperty("equipo").GetString());
        // Nada más que el modelo y el vencimiento: ni cliente, ni IMEI.
        Assert.Equal(["equipo", "venceEn"], publico.EnumerateObject().Select(p => p.Name));
        Assert.Empty((await admin.GetFromJsonAsync<PagedResult<TesteoDto>>(ruta))!.Items);

        Assert.Equal(HttpStatusCode.OK, (await CompletarAsync(iphone, iniciado.Codigo, Resultados, "  Lente rayado ")).StatusCode);

        var testeo = Assert.Single((await admin.GetFromJsonAsync<PagedResult<TesteoDto>>(ruta))!.Items);
        Assert.Equal((iniciado.Id, "Lente rayado"), (testeo.Id, testeo.Notas));
        Assert.NotNull(testeo.IniciadoPor);
        Assert.Equal(PruebasDeTesteo.Catalogo.Count, testeo.Pruebas.Count);
        Assert.Equal("falla", testeo.Pruebas.Single(p => p.Nombre == "Cámara trasera").Resultado);
        Assert.Equal("sin_probar", testeo.Pruebas.Single(p => p.Codigo == "tactil").Resultado);

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var registro = await db.Auditoria.AsNoTracking().SingleAsync(r => r.Accion == AccionesAuditadas.TesteoCompletado);
        Assert.Equal((EntidadesAuditadas.Reparacion, orden.Id), (registro.Entidad, registro.EntidadId));
        Assert.Equal("Cámara trasera", registro.Cambios.Single(c => c.Campo == "falla").Nuevo);
        // El código no queda guardado.
        Assert.NotEqual(iniciado.Codigo, (await db.Testeos.AsNoTracking().SingleAsync()).Huella);

        // Una sola vez.
        Assert.Equal("testeo_ya_guardado", await RechazoAsync(await CompletarAsync(iphone, iniciado.Codigo, Resultados), HttpStatusCode.Conflict));
        Assert.Equal("testeo_ya_guardado", await RechazoAsync(await ConsultarAsync(iphone, iniciado.Codigo), HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Pedir_otro_codigo_anula_el_pendiente_y_un_vencido_no_sirve()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        var ruta = $"{AyudasOrdenes.Ruta}/{orden.Id}/testeos";

        var primero = await IniciarAsync(admin, ruta);
        var segundo = await IniciarAsync(admin, ruta);
        Assert.Equal("testeo_no_disponible", await RechazoAsync(await ConsultarAsync(api.Cliente(), primero.Codigo), HttpStatusCode.NotFound));
        Assert.Equal(HttpStatusCode.OK, (await ConsultarAsync(api.Cliente(), segundo.Codigo)).StatusCode);

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        await db.Testeos.ExecuteUpdateAsync(s => s.SetProperty(t => t.VenceEn, DateTimeOffset.UtcNow.AddSeconds(-1)));
        Assert.Equal("testeo_no_disponible", await RechazoAsync(await ConsultarAsync(api.Cliente(), segundo.Codigo), HttpStatusCode.NotFound));
        Assert.Equal("testeo_no_disponible", await RechazoAsync(await CompletarAsync(api.Cliente(), segundo.Codigo, Resultados), HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Dos_envios_a_la_vez_guardan_uno_solo()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        var iniciado = await IniciarAsync(admin, $"{AyudasOrdenes.Ruta}/{orden.Id}/testeos");

        var respuestas = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => CompletarAsync(api.Cliente(), iniciado.Codigo, Resultados)));

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(3, respuestas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Rechaza_resultados_que_no_sirven_sin_gastar_el_codigo()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        var codigo = (await IniciarAsync(admin, $"{AyudasOrdenes.Ruta}/{orden.Id}/testeos")).Codigo;
        var iphone = api.Cliente();

        ResultadoDePrueba?[][] invalidos =
        [
            [new("no_existe", "anda")],
            [new("tactil", "mas_o_menos")],
            [new("tactil", "anda"), new("tactil", "falla")],
            [null],
        ];
        foreach (var resultados in invalidos)
        {
            Assert.Equal("resultados_invalidos", await RechazoAsync(await CompletarAsync(iphone, codigo, resultados), HttpStatusCode.BadRequest));
        }

        Assert.Equal("testeo_vacio", await RechazoAsync(await CompletarAsync(iphone, codigo, null), HttpStatusCode.BadRequest));
        Assert.Equal("testeo_vacio", await RechazoAsync(await CompletarAsync(iphone, codigo, [new("tactil", "sin_probar")]), HttpStatusCode.BadRequest));
        Assert.Equal("notas_invalidas", await RechazoAsync(await CompletarAsync(iphone, codigo, Resultados, new string('x', 501)), HttpStatusCode.BadRequest));
        Assert.Equal("testeo_no_disponible", await RechazoAsync(await CompletarAsync(iphone, "ABC", Resultados), HttpStatusCode.NotFound));
        Assert.Equal(HttpStatusCode.OK, (await CompletarAsync(iphone, codigo, Resultados)).StatusCode);
    }

    [Fact]
    public async Task Cada_ficha_pide_sus_permisos()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var id = Guid.NewGuid();
        string[] rutas = [$"/api/v1/reparaciones/{id}/testeos", $"/api/v1/canjes/{id}/testeos", $"/api/v1/celulares/{id}/testeos"];
        var admin = api.ClienteAdministrador();
        var cliente = api.Cliente(TestApi.CrearToken("uid-cliente", "cliente@x.com"));
        foreach (var ruta in rutas)
        {
            Assert.Equal("ficha_inexistente", await RechazoAsync(await admin.PostAsync(ruta, null), HttpStatusCode.NotFound));
            Assert.Equal("ficha_inexistente", await RechazoAsync(await admin.GetAsync(ruta), HttpStatusCode.NotFound));
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().PostAsync(ruta, null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsync(ruta, null)).StatusCode);
        }

        // Quien solo repara testea los equipos del taller, pero no los de la venta.
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        Assert.Equal(HttpStatusCode.NotFound, (await tecnico.PostAsync(rutas[0], null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.PostAsync(rutas[2], null)).StatusCode);
    }

    [Fact]
    public async Task Tambien_sirve_para_un_celular_en_venta_y_para_un_canje()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();

        var alta = await admin.PostAsJsonAsync(
            "/api/v1/celulares", new CrearCelularRequest("Apple", "iPhone 15", "256 GB", null, "excelente", 90, "490154203237518"));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var celular = (await alta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var dueno = api.Cliente(TestApi.CrearToken("uid-canje", "canje@x.com"));
        await dueno.GetAsync("/api/v1/sesion");
        await dueno.PutAsJsonAsync("/api/v1/mi-cuenta/perfil", new PerfilRequest("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe"));
        using var formulario = new MultipartFormDataContent
        {
            { new StringContent("iphone_13"), "modelo" },
            { new StringContent("128 GB"), "almacenamiento" },
            { new StringContent("87"), "porcentajeBateria" },
            { new StringContent("356938035643809"), "imei" },
            { new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0]), "captura", "h.jpg" },
        };
        var pedido = await dueno.PostAsync("/api/v1/mi-cuenta/canjes", formulario);
        Assert.Equal(HttpStatusCode.Created, pedido.StatusCode);
        var canje = (await pedido.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        foreach (var (ruta, equipo) in new[]
        {
            ($"/api/v1/celulares/{celular}/testeos", "Apple iPhone 15 256 GB"),
            ($"/api/v1/canjes/{canje}/testeos", "iPhone 13 128 GB"),
        })
        {
            var codigo = (await IniciarAsync(admin, ruta)).Codigo;
            var abierto = (await (await ConsultarAsync(api.Cliente(), codigo)).Content.ReadFromJsonAsync<TesteoPublicoDto>())!;
            Assert.Equal(equipo, abierto.Equipo);
            Assert.Equal(HttpStatusCode.OK, (await CompletarAsync(api.Cliente(), codigo, Resultados)).StatusCode);
            Assert.Single((await admin.GetFromJsonAsync<PagedResult<TesteoDto>>(ruta))!.Items);
        }
    }

    [Fact]
    public async Task Pasado_el_limite_por_ip_responde_429()
    {
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?> { ["Testeos:PedidosPorMinutoPorIp"] = "2" });
        var iphone = api.Cliente();

        await ConsultarAsync(iphone, "ABCDEFGHJK");
        await ConsultarAsync(iphone, "ABCDEFGHJK");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await ConsultarAsync(iphone, "ABCDEFGHJK")).StatusCode);
    }
}
