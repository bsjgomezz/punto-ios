using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PuntoIOS.Api.Controllers;
using static PuntoIOS.IntegrationTests.CompraDeIphonesEndpointTests;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Cada pedido aparta un iPhone por horas: abrir cuentas nuevas no alcanza para apartarlos todo el día, porque hay un tope
/// por teléfono y otro por conexión. Los accesorios no cuentan.
/// </summary>
public class TopeDiarioDePedidosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const decimal Precio = 850_000m;

    private Task<TestApi> CrearApiAsync(int porTelefono, int porIp) =>
        TestApi.CrearAsync(postgres, new Dictionary<string, string?>(LimitesAltos)
        {
            ["Pedidos:PedidosConCelularPorDiaPorTelefono"] = $"{porTelefono}",
            ["Pedidos:PedidosConCelularPorDiaPorIp"] = $"{porIp}",
        });

    [Fact]
    public async Task Un_mismo_telefono_no_aparta_iphones_todo_el_dia_con_cuentas_distintas()
    {
        using var api = await CrearApiAsync(porTelefono: 2, porIp: 100);
        var admin = api.ClienteAdministrador();
        var iphone = await PublicarIphoneAsync(admin);
        var funda = await PublicarFundaAsync(admin);

        // Pedir y cancelar también cuenta: el equipo igual estuvo apartado.
        await PedirYCancelarAsync(await CuentaAsync(api, "a", "3498 12-3456", iphone), iphone);
        await PedirYCancelarAsync(await CuentaAsync(api, "b", "+54 9 3498 123456", iphone), iphone);

        var tercera = await CuentaAsync(api, "c", "3498123456", iphone);
        await EsRechazoAsync(await PedirAsync(tercera, Precio, [iphone]));

        // Otra persona sí puede, y la misma puede llevarse accesorios.
        await PonerEnElCarritoAsync(tercera, [funda]);
        await PedidoAsync(await PedirAsync(tercera, 25_000m, []));
        await PedidoAsync(await PedirAsync(await CuentaAsync(api, "d", "3498 999999", iphone), Precio, [iphone]));
    }

    [Fact]
    public async Task Una_misma_conexion_no_aparta_iphones_todo_el_dia_con_telefonos_distintos()
    {
        using var api = await CrearApiAsync(porTelefono: 100, porIp: 2);
        var iphone = await PublicarIphoneAsync(api.ClienteAdministrador());

        // Un pedido que no se llega a hacer no gasta cupo.
        var primera = await CuentaAsync(api, "a", "3498 111111", iphone);
        Assert.Equal(HttpStatusCode.Conflict, (await PedirAsync(primera, 1m, [iphone])).StatusCode);

        await PedirYCancelarAsync(primera, iphone);
        await PedirYCancelarAsync(await CuentaAsync(api, "b", "3498 222222", iphone), iphone);
        var tercera = await CuentaAsync(api, "c", "3498 333333", iphone);
        await EsRechazoAsync(await PedirAsync(tercera, Precio, [iphone]));

        // Desde otra conexión, la misma persona puede.
        tercera.DefaultRequestHeaders.Remove(TestApi.EncabezadoIp);
        tercera.DefaultRequestHeaders.Add(TestApi.EncabezadoIp, "2.2.2.2");
        await PedidoAsync(await PedirAsync(tercera, Precio, [iphone]));
    }

    [Fact]
    public async Task Dos_cuentas_con_el_mismo_telefono_a_la_vez_no_pasan_el_tope_entre_las_dos()
    {
        using var api = await CrearApiAsync(porTelefono: 1, porIp: 100);
        var admin = api.ClienteAdministrador();
        var uno = await PublicarIphoneAsync(admin, Imeis[0]);
        var otro = await PublicarIphoneAsync(admin, Imeis[1]);
        var a = await CuentaAsync(api, "a", "3498 123456", uno);
        var b = await CuentaAsync(api, "b", "3498 123456", otro);

        var respuestas = await Task.WhenAll(PedirAsync(a, Precio, [uno]), PedirAsync(b, Precio, [otro]));

        Assert.Equal([201, 429], respuestas.Select(r => (int)r.StatusCode).Order());
    }

    private static async Task<HttpClient> CuentaAsync(TestApi api, string uid, string telefono, Guid iphone)
    {
        var http = api.Cliente(TestApi.CrearToken(uid, $"{uid}@x.com"));
        http.DefaultRequestHeaders.Add(TestApi.EncabezadoIp, "1.1.1.1");
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        var perfil = await http.PutAsJsonAsync(
            "/api/v1/mi-cuenta/perfil", new PerfilRequest("Ana", "Pérez", telefono, "San Justo", "santa_fe"));
        Assert.Equal(HttpStatusCode.OK, perfil.StatusCode);
        await PonerEnElCarritoAsync(http, [], iphone);
        return http;
    }

    private static async Task PedirYCancelarAsync(HttpClient cuenta, Guid iphone)
    {
        var pedido = await PedidoAsync(await PedirAsync(cuenta, Precio, [iphone]));
        var cancelado = await cuenta.PostAsJsonAsync($"/api/v1/mi-cuenta/pedidos/{pedido.Id}/cancelar", new CancelarPedidoRequest());
        Assert.Equal(HttpStatusCode.OK, cancelado.StatusCode);
    }

    private static async Task EsRechazoAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("demasiados_pedidos_de_celulares", cuerpo.GetProperty("codigo").GetString());
        Assert.InRange(cuerpo.GetProperty("reintentarEnSegundos").GetInt32(), 23 * 3600, 24 * 3600);
        Assert.NotNull(respuesta.Headers.RetryAfter);
    }
}
