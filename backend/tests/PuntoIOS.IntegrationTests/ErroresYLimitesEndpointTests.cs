using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Canjes.Modelos;

namespace PuntoIOS.IntegrationTests;

/// <summary>Lo que la API muestra cuando algo falla, qué textos y qué tamaños acepta, y desde qué IP cuenta cada pedido.</summary>
public class ErroresYLimitesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Secreto = "clave-interna-que-no-se-tiene-que-ver";
    private const string Carrito = "/api/v1/publico/accesorios/carrito";
    private const string Consulta = "/api/v1/portal/consulta";

    [Theory]
    [InlineData("Development", "text/html")]
    [InlineData("Development", "application/json")]
    [InlineData("Production", "text/html")]
    [InlineData("Testing", "application/json")]
    public async Task Un_error_500_no_muestra_el_detalle_en_ningun_entorno_y_queda_en_el_registro(string entorno, string acepta)
    {
        var registro = new RegistroEnMemoria();
        using var api = await TestApi.CrearAsync(postgres, entorno: entorno, servicios: s =>
        {
            s.AddSingleton<ILoggerProvider>(registro);
            s.AddSingleton<ListarModelosDeIphoneHandler>(_ => throw new InvalidOperationException(Secreto));
        });
        var cliente = api.Cliente();
        cliente.DefaultRequestHeaders.Accept.ParseAdd(acepta);
        cliente.DefaultRequestHeaders.Add("Origin", "http://localhost:3000");

        var respuesta = await cliente.GetAsync("/api/v1/publico/canjes/modelos");
        var cuerpo = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(Secreto, cuerpo);
        Assert.DoesNotContain("Exception", cuerpo);
        Assert.DoesNotContain("PuntoIOS", cuerpo);
        Assert.Equal("error_interno", JsonDocument.Parse(cuerpo).RootElement.GetProperty("codigo").GetString());
        Assert.Contains(registro.Lineas, l => l.Contains(Secreto, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task El_mapa_de_la_api_esta_apagado_salvo_que_se_pida(string entorno)
    {
        using var apagado = await TestApi.CrearAsync(postgres, entorno: entorno);
        Assert.Equal(HttpStatusCode.NotFound, (await apagado.Cliente().GetAsync("/openapi/v1.json")).StatusCode);

        using var prendido = await TestApi.CrearAsync(
            postgres, new Dictionary<string, string?> { ["OpenApi:Habilitado"] = "true" }, entorno);
        Assert.Equal(HttpStatusCode.OK, (await prendido.Cliente().GetAsync("/openapi/v1.json")).StatusCode);
    }

    [Fact]
    public async Task Los_caracteres_nulos_o_de_control_responden_400()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var anonimo = api.Cliente();
        var admin = api.ClienteAdministrador();
        var clienteWeb = api.Cliente(TestApi.CrearToken("uid-web", "web@x.com"));
        Assert.Equal(HttpStatusCode.OK, (await clienteWeb.GetAsync("/api/v1/sesion")).StatusCode);

        // Filtros, públicos y del panel.
        foreach (var malo in new[] { "%00", "a%01b", "%7F", "%C2%80" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await anonimo.GetAsync($"/api/v1/publico/accesorios?modelo={malo}")).StatusCode);
            var panel = await admin.GetAsync($"/api/v1/clientes?buscar={malo}");
            Assert.Equal(HttpStatusCode.BadRequest, panel.StatusCode);
            Assert.Equal("texto_invalido", await CodigoAsync(panel));
        }

        // Cuerpos JSON: textos y claves.
        var solicitud = """{"nombre":"Ana","apellido":"P\u0000z","telefono":"3498400000","modelo":"iPhone 13","problema":"No carga la bateria","abiertoHaceMs":9000}""";
        Assert.Equal(HttpStatusCode.BadRequest, (await EnviarAsync(anonimo, "/api/v1/publico/solicitudes-reparacion", solicitud)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EnviarAsync(admin, "/api/v1/roles", """{"nombre":"Rol\u0007","descripcion":"","permisos":[]}""")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EnviarAsync(admin, "/api/v1/roles", """{"nombre":"Rol","descripcion":"","permisos":["\u0000"]}""")).StatusCode);

        // Formularios con archivos.
        using var formulario = new MultipartFormDataContent { { new StringContent("iphone\0"), "modelo" } };
        var canje = await clienteWeb.PostAsync("/api/v1/mi-cuenta/canjes", formulario);
        Assert.Equal(HttpStatusCode.BadRequest, canje.StatusCode);
        Assert.Equal("texto_invalido", await CodigoAsync(canje));

        // El nombre que informa Firebase no pasa por ningún formulario: se limpia y la persona entra igual.
        var token = TestApi.CrearToken("uid-raro", "raro@x.com", nombre: "Ana\0 Pérez");
        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(token).GetAsync("/api/v1/sesion")).StatusCode);
    }

    [Fact]
    public async Task Los_textos_normales_siguen_pasando_con_tildes_emojis_y_varios_renglones()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        const string notas = "Señora muy amable 👍\r\n\tVuelve el martes";

        var alta = await admin.PostAsJsonAsync(
            "/api/v1/clientes", new { nombre = "Ñandú", apellido = "Pérez", telefono = "3498 111111", observaciones = notas });

        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        Assert.Equal(notas, (await alta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("observaciones").GetString());
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/clientes?buscar=%C3%B1and%C3%BA%20p%C3%A9rez")).StatusCode);
    }

    [Fact]
    public async Task El_cuerpo_tiene_tope_en_las_rutas_publicas_y_en_las_del_panel_y_las_subidas_conservan_el_suyo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var anonimo = api.Cliente();
        var admin = api.ClienteAdministrador();
        const int kb = 1024;

        // Públicas: 64 KB.
        Assert.Equal(HttpStatusCode.OK, (await EnviarAsync(anonimo, Carrito, Relleno("""{"items":[]}""", 64 * kb))).StatusCode);
        foreach (var ruta in new[] { Carrito, Consulta, "/api/v1/publico/solicitudes-reparacion", "/api/v1/portal/presupuesto/respuesta" })
        {
            var grande = await EnviarAsync(anonimo, ruta, Relleno("{}", 64 * kb + 1));
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, grande.StatusCode);
            Assert.Equal("cuerpo_muy_grande", await CodigoAsync(grande));
        }

        // El resto: 1 MB.
        const string rol = """{"nombre":"Rol nuevo","descripcion":"","permisos":[]}""";
        Assert.Equal(HttpStatusCode.Created, (await EnviarAsync(admin, "/api/v1/roles", Relleno(rol, kb * kb))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await EnviarAsync(admin, "/api/v1/roles", Relleno(rol, kb * kb + 1))).StatusCode);

        // Una foto de 3 MB sigue entrando.
        var celular = await admin.PostAsJsonAsync("/api/v1/celulares", new CrearCelularRequest(
            "Apple", "iPhone 13", "128 GB", null, "excelente", null, "490154203237518", PrecioVenta: 450_000m));
        Assert.Equal(HttpStatusCode.Created, celular.StatusCode);
        var id = (await celular.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var foto = new byte[3 * kb * kb];
        new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }.CopyTo(foto, 0);
        using var formulario = new MultipartFormDataContent { { new ByteArrayContent(foto), "foto", "foto.jpg" } };
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/v1/celulares/{id}/fotos", formulario)).StatusCode);
    }

    [Fact]
    public async Task Dos_personas_detras_del_mismo_proxy_tienen_cada_una_su_cupo_y_no_se_puede_falsear()
    {
        const string proxy = "10.20.7.9";
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?>
        {
            ["Proxy:ConfiarEnEncabezadosReenviados"] = "true",
            ["Proxy:RedesConfiables"] = "10.20.0.0/16, fd00:1::/48, esto-no-es-una-red",
            ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "2",
        });

        // Agotar el cupo de una persona no le quita el suyo a la otra.
        Assert.Equal("200 200 429", await PedirAsync(api, 3, proxy, "1.1.1.1"));
        Assert.Equal("200 200 429", await PedirAsync(api, 3, proxy, "2.2.2.2"));

        // Escribir otra IP adelante no sirve: vale la que agregó el proxy.
        Assert.Equal("429", await PedirAsync(api, 1, proxy, "9.9.9.9, 1.1.1.1"));

        // Y quien llega sin pasar por el proxy no puede decir que es otro.
        Assert.Equal("200 200 429", await PedirAsync(api, 3, "8.8.8.8", "3.3.3.3"));
        Assert.Equal("429", await PedirAsync(api, 1, "8.8.8.8", "4.4.4.4"));

        // También con el proxy en IPv6.
        Assert.Equal("200 200 429", await PedirAsync(api, 3, "fd00:1::5", "5.5.5.5"));
        Assert.Equal("200", await PedirAsync(api, 1, "fd00:1::5", "6.6.6.6"));
    }

    [Fact]
    public async Task Con_el_proxy_local_por_defecto_cada_persona_tiene_su_cupo()
    {
        // Como en la notebook: Tailscale llega desde 127.0.0.1 y no hay ninguna red configurada.
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?>
        {
            ["Proxy:ConfiarEnEncabezadosReenviados"] = "true",
            ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "1",
        });

        Assert.Equal("200 429", await PedirAsync(api, 2, "127.0.0.1", "1.1.1.1"));
        Assert.Equal("200 429", await PedirAsync(api, 2, "::1", "2.2.2.2"));
        Assert.Equal("200", await PedirAsync(api, 1, "::ffff:127.0.0.1", "3.3.3.3"));
    }

    [Fact]
    public async Task Las_ipv6_de_una_misma_casa_comparten_el_cupo()
    {
        using var api = await TestApi.CrearAsync(
            postgres, new Dictionary<string, string?> { ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "2" });

        Assert.Equal("200", await PedirAsync(api, 1, "2800:810:4a1:22::1"));
        Assert.Equal("200 429", await PedirAsync(api, 2, "2800:810:4a1:22:aaaa:bbbb:cccc:dddd"));
        Assert.Equal("200", await PedirAsync(api, 1, "2800:810:4a1:23::1"));
    }

    [Theory]
    [InlineData("Production", "false", true)]
    [InlineData("Production", "true", false)]
    [InlineData("Development", "false", false)]
    public async Task Avisa_al_arrancar_en_produccion_si_no_se_leen_los_encabezados_del_proxy(string entorno, string confiar, bool avisa)
    {
        var registro = new RegistroEnMemoria();
        using var api = await TestApi.CrearAsync(
            postgres,
            new Dictionary<string, string?> { ["Proxy:ConfiarEnEncabezadosReenviados"] = confiar },
            entorno,
            s => s.AddSingleton<ILoggerProvider>(registro));
        _ = api.Cliente();

        Assert.Equal(avisa, registro.Lineas.Any(l => l.Contains("Proxy:ConfiarEnEncabezadosReenviados", StringComparison.Ordinal)));
    }

    /// <summary>Los estados de cada respuesta, separados por espacios ("200 200 429").</summary>
    private static async Task<string> PedirAsync(TestApi api, int veces, string desde, string? reenviadoPor = null)
    {
        var estados = new List<int>();
        for (var i = 0; i < veces; i++)
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Get, "/api/v1/publico/celulares");
            pedido.Headers.Add(TestApi.EncabezadoIp, desde);
            if (reenviadoPor is not null)
            {
                pedido.Headers.Add("X-Forwarded-For", reenviadoPor);
            }

            estados.Add((int)(await api.Cliente().SendAsync(pedido)).StatusCode);
        }

        return string.Join(' ', estados);
    }

    /// <summary>El mismo JSON con espacios al final hasta llegar a ese tamaño.</summary>
    private static string Relleno(string json, int tamano) => json.PadRight(tamano);

    private static Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, string ruta, string json) =>
        cliente.PostAsync(ruta, new StringContent(json, Encoding.UTF8, new MediaTypeHeaderValue("application/json")));

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    /// <summary>Guarda lo que la API escribe en su registro, con el detalle de los errores.</summary>
    private sealed class RegistroEnMemoria : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Lineas { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                Lineas.Enqueue($"{formatter(state, exception)} {exception}");
            }
        }

        public void Dispose()
        {
        }
    }
}
