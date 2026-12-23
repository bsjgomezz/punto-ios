using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Domain.Identidad;
using static PuntoIOS.IntegrationTests.CompraDeIphonesEndpointTests;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Los precios los pone Gestión: sin precios.definir, ninguna puerta deja vender, cargar, cotizar ni entregar a otro precio, y
/// un rechazo no cambia nada.
/// </summary>
public class PreciosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Celulares = "/api/v1/celulares";
    private const string Accesorios = "/api/v1/accesorios";
    private const decimal Precio = 850_000m;

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    private static async Task<HttpClient> RecepcionAsync(TestApi api) =>
        api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));

    private static async Task NoPuedeAsync(HttpResponseMessage respuesta, decimal? precio)
    {
        var problema = await ProblemaAsync(respuesta, HttpStatusCode.Forbidden, "precio_no_permitido");
        Assert.Equal(precio, problema.TryGetProperty("precio", out var p) ? p.GetDecimal() : null);
    }

    private static Task<HttpResponseMessage> VenderAsync(HttpClient http, Guid id, decimal? precio, string? metodo = "efectivo") =>
        http.PostAsJsonAsync($"{Celulares}/{id}/venta", new VenderCelularRequest(null, precio, metodo, "30_dias"));

    [Fact]
    public async Task Recepcion_vende_un_iphone_solo_al_precio_puesto()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var recepcion = await RecepcionAsync(api);
        var ids = new List<Guid>();
        foreach (var imei in Imeis)
        {
            ids.Add(await PublicarIphoneAsync(admin, imei));
        }

        // Por la ficha: ni menos ni más; el mismo número o ninguno, sí.
        await NoPuedeAsync(await VenderAsync(recepcion, ids[0], Precio - 1), Precio);
        await NoPuedeAsync(await VenderAsync(recepcion, ids[0], Precio + 1), Precio);
        Assert.Equal("disponible", (await CelularEnLaBaseAsync(api, ids[0])).Estado);
        Assert.Equal(HttpStatusCode.Created, (await VenderAsync(recepcion, ids[0], Precio)).StatusCode);

        // Por el mostrador, igual.
        var rechazo = await recepcion.PostAsJsonAsync(
            "/api/v1/mostrador/ventas",
            new RegistrarVentaRequest(null, "efectivo", Celulares: [new CelularDeVentaRequest(ids[1], Precio - 1, "30_dias")]));
        Assert.Equal(ids[1], (await ProblemaAsync(rechazo, HttpStatusCode.Forbidden, "precio_no_permitido")).GetProperty("celularId").GetGuid());
        Assert.Equal("disponible", (await CelularEnLaBaseAsync(api, ids[1])).Estado);
        Assert.Equal(
            HttpStatusCode.Created,
            (await recepcion.PostAsJsonAsync(
                "/api/v1/mostrador/ventas",
                new RegistrarVentaRequest(null, "efectivo", Celulares: [new CelularDeVentaRequest(ids[1], null, "30_dias")]))).StatusCode);

        // De una reserva: al precio acordado al reservar. La reserva guarda el suyo aunque alguien toque el del equipo.
        await AyudasFinanzas.ReservarAsync(recepcion, ids[2], 50_000m, "efectivo");
        await AyudasCompras.EnLaBaseAsync(
            api, db => db.Database.ExecuteSqlAsync($"UPDATE celulares_en_venta SET precio_venta = 990000 WHERE id = {ids[2]}"));
        await NoPuedeAsync(await VenderAsync(recepcion, ids[2], 990_000m), Precio);
        var vendido = await VenderAsync(recepcion, ids[2], null);
        Assert.Equal(HttpStatusCode.Created, vendido.StatusCode);
        var venta = (await vendido.Content.ReadFromJsonAsync<CelularDto>())!.Venta!;
        Assert.Equal((Precio, 800_000m), (venta.PrecioFinal, venta.Saldo));
    }

    [Fact]
    public async Task Quien_carga_celulares_sin_poner_precios_edita_lo_demas()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var id = await PublicarIphoneAsync(admin, Imeis[0]);
        var encargado = await AyudasCompras.UsuarioConPermisosAsync(
            api, "encargado@x.com", Permisos.CelularesVer, Permisos.CelularesGestionar);
        ActualizarCelularRequest Ficha(decimal? precio, string color) =>
            new("Apple", "iPhone 13", "128 GB", color, "muy_bueno", 90, null, ["caja"], null, false, null, precio);

        await NoPuedeAsync(await encargado.PutAsJsonAsync($"{Celulares}/{id}", Ficha(1m, "Rojo")), Precio);
        Assert.Equal("Azul", (await admin.GetFromJsonAsync<CelularDto>($"{Celulares}/{id}"))!.Color);

        // Sin mandar el precio queda el que está, aunque esté publicado; y con el mismo también se guarda.
        foreach (var (precio, color) in new[] { ((decimal?)null, "Rojo"), (Precio, "Verde") })
        {
            var guardado = await encargado.PutAsJsonAsync($"{Celulares}/{id}", Ficha(precio, color));
            Assert.Equal(HttpStatusCode.OK, guardado.StatusCode);
            var ficha = (await guardado.Content.ReadFromJsonAsync<CelularDto>())!;
            Assert.Equal((color, (decimal?)Precio), (ficha.Color, ficha.PrecioVenta));
        }

        // Alta: sin precio sí, con precio no.
        CrearCelularRequest Nuevo(decimal? precio) =>
            new("Apple", "iPhone 12", "64 GB", null, "bueno", 80, Imeis[1], PrecioVenta: precio);
        await NoPuedeAsync(await encargado.PostAsJsonAsync(Celulares, Nuevo(500_000m)), null);
        Assert.Equal(HttpStatusCode.Created, (await encargado.PostAsJsonAsync(Celulares, Nuevo(null))).StatusCode);
    }

    [Fact]
    public async Task Recepcion_edita_un_accesorio_y_mueve_stock_sin_tocar_el_precio()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var recepcion = await RecepcionAsync(api);
        var varianteId = await PublicarFundaAsync(admin);
        var lista = (await admin.GetFromJsonAsync<Application.Common.Pagination.PagedResult<ProductoResumenDto>>(Accesorios))!;
        var ruta = $"{Accesorios}/{lista.Items.Single().Id}/variantes";

        await NoPuedeAsync(await recepcion.PostAsJsonAsync(ruta, new AgregarVarianteRequest("Rojo", null, 1m)), null);
        await NoPuedeAsync(await recepcion.PostAsJsonAsync(ruta, new AgregarVarianteRequest("Rojo")), null);
        await NoPuedeAsync(
            await recepcion.PutAsJsonAsync($"{ruta}/{varianteId}", new ActualizarVarianteRequest("Negra", Precio: 24_999m)), 25_000m);

        var editada = await recepcion.PutAsJsonAsync($"{ruta}/{varianteId}", new ActualizarVarianteRequest("Negra"));
        Assert.Equal(HttpStatusCode.OK, editada.StatusCode);
        var variante = (await editada.Content.ReadFromJsonAsync<ProductoDto>())!.Variantes.Single();
        Assert.Equal(("Negra", 25_000m), (variante.Nombre, variante.Precio));
        Assert.True((await recepcion.PostAsJsonAsync(
            $"{ruta}/{varianteId}/movimientos", new RegistrarMovimientoRequest("ingreso", 2))).IsSuccessStatusCode);

        // Para quien pone precios, el precio sigue siendo obligatorio.
        await ProblemaAsync(
            await admin.PutAsJsonAsync($"{ruta}/{varianteId}", new ActualizarVarianteRequest("Negra")), HttpStatusCode.BadRequest, "precio_invalido");
    }

    [Fact]
    public async Task Recepcion_no_cotiza_canjes()
    {
        using var api = await CrearApiAsync();
        var recepcion = await RecepcionAsync(api);

        await NoPuedeAsync(
            await recepcion.PostAsJsonAsync($"/api/v1/canjes/{Guid.NewGuid()}/ofertas", new OfertaCanjeRequest(100_000m, null, "2030-01-01")), null);
        Assert.Equal(HttpStatusCode.OK, (await recepcion.GetAsync("/api/v1/canjes")).StatusCode);
        await ProblemaAsync(
            await recepcion.PostAsJsonAsync($"/api/v1/canjes/{Guid.NewGuid()}/cerrar", new CerrarCanjeRequest("sin_acuerdo", null)),
            HttpStatusCode.NotFound, "canje_inexistente");
    }

    [Fact]
    public async Task Recepcion_entrega_un_pedido_solo_por_el_total()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var recepcion = await RecepcionAsync(api);
        var iphone = await PublicarIphoneAsync(admin);
        var ana = await CompradorAsync(api, "uid-ana", iphone);
        var pedido = await PedidoAsync(await PedirAsync(ana, Precio, [iphone]));
        var antes = await FotoDeLaBaseAsync(api);

        await NoPuedeAsync(await EntregarAsync(recepcion, pedido.Id, Precio - 1, "efectivo", (iphone, "30_dias")), Precio);
        Assert.Equal(antes, await FotoDeLaBaseAsync(api));
        await AssertEntregadoAsync(await EntregarAsync(recepcion, pedido.Id, Precio, "efectivo", (iphone, "30_dias")));
    }

    [Fact]
    public async Task Recepcion_entrega_una_reparacion_solo_por_el_presupuesto_aprobado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var recepcion = await RecepcionAsync(api);
        var reparada = (await AyudasOrdenes.OrdenAsync(admin)).Id;
        await AyudasOrdenes.LlevarAsync(admin, reparada, "listo_para_retirar"); // presupuesto de $ 8.000 aprobado

        await NoPuedeAsync(await AyudasOrdenes.EntregarAsync(recepcion, reparada, "30_dias", 7_000m), 8_000m);
        Assert.Empty(await LibroAsync(api));
        await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.EntregarAsync(recepcion, reparada, "30_dias", 8_000m));

        // Una devolución sin reparar no tiene presupuesto aprobado: se cobra lo que corresponda, como siempre.
        var devuelta = (await AyudasOrdenes.OrdenAsync(admin)).Id;
        await AyudasOrdenes.LlevarAsync(admin, devuelta, "devolucion_sin_reparar");
        await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.EntregarAsync(recepcion, devuelta, null, 1_500m));

        // Quien define precios cobra otro monto.
        var otra = (await AyudasOrdenes.OrdenAsync(admin)).Id;
        await AyudasOrdenes.LlevarAsync(admin, otra, "listo_para_retirar");
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.EntregarAsync(gestion, otra, "30_dias", 7_000m));
    }
}
