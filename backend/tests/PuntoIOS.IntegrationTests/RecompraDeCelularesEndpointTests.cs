using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Mostrador;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Un celular que se vendió y vuelve al local (recompra o canje) se carga con una ficha nueva y el mismo IMEI. En stock sigue
/// habiendo una sola ficha por IMEI, y anular la venta vieja no lo mete dos veces.
/// </summary>
public class RecompraDeCelularesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Celulares = AyudasFinanzas.RutaCelulares;
    private static readonly string Imei = CompraDeIphonesEndpointTests.Imeis[0];

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, CompraDeIphonesEndpointTests.LimitesAltos);

    private static Task<HttpResponseMessage> CargarAsync(HttpClient http) =>
        http.PostAsJsonAsync(
            Celulares, new CrearCelularRequest("Apple", "iPhone 13", "128 GB", "Azul", "bueno", 85, Imei, null, null, null, 600_000m));

    private static async Task<Guid> VenderAsync(HttpClient http, Guid celularId)
    {
        var venta = await http.PostAsJsonAsync(
            "/api/v1/mostrador/ventas",
            new RegistrarVentaRequest(null, "efectivo", Celulares: [new CelularDeVentaRequest(celularId, null, "30_dias")]));
        Assert.Equal(HttpStatusCode.Created, venta.StatusCode);
        return (await venta.Content.ReadFromJsonAsync<VentaDeMostradorDto>())!.Id;
    }

    private static Task<HttpResponseMessage> AnularAsync(HttpClient http, Guid ventaId) =>
        http.PostAsJsonAsync($"/api/v1/mostrador/ventas/{ventaId}/anular", new AnularVentaRequest("Se arrepintió"));

    private static async Task<JsonElement> FichaAsync(HttpResponseMessage respuesta, HttpStatusCode estado)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == estado, $"{(int)respuesta.StatusCode}: {cuerpo}");
        return JsonDocument.Parse(cuerpo).RootElement;
    }

    [Fact]
    public async Task Un_vendido_se_vuelve_a_cargar_y_la_ficha_nueva_avisa_que_ya_se_vendio()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var viejo = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        Assert.Equal(HttpStatusCode.Conflict, (await CargarAsync(admin)).StatusCode);
        await VenderAsync(admin, viejo);

        var nueva = await FichaAsync(await CargarAsync(admin), HttpStatusCode.Created);

        Assert.Equal("borrador", nueva.GetProperty("estado").GetString());
        Assert.Equal(viejo, nueva.GetProperty("ventaAnterior").GetProperty("celularId").GetGuid());
        var id = nueva.GetProperty("id").GetGuid();
        var releida = await admin.GetFromJsonAsync<JsonElement>($"{Celulares}/{id}");
        Assert.Equal(viejo, releida.GetProperty("ventaAnterior").GetProperty("celularId").GetGuid());
        Assert.True(releida.GetProperty("ventaAnterior").GetProperty("vendidoEn").GetDateTimeOffset() <= DateTimeOffset.UtcNow);
        Assert.Equal(JsonValueKind.Null, (await admin.GetFromJsonAsync<JsonElement>($"{Celulares}/{viejo}")).GetProperty("ventaAnterior").ValueKind);

        // En stock sigue habiendo uno solo por IMEI.
        var repetido = await CargarAsync(admin);
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Equal("imei_duplicado", await AyudasCompras.CodigoAsync(repetido));
    }

    [Fact]
    public async Task La_migracion_no_toca_las_fichas_que_ya_habia_y_solo_vuelve_atras_si_no_hay_repetidos()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        await VenderAsync(admin, await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin));
        await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, CompraDeIphonesEndpointTests.Imeis[1]);
        Task<int> MigrarAsync(string? hasta) => AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync(hasta);
            return await db.CelularesEnVenta.CountAsync();
        });

        Assert.Equal(2, await MigrarAsync("ComentariosDeClientes"));
        Assert.Equal(2, await MigrarAsync(null));

        await FichaAsync(await CargarAsync(admin), HttpStatusCode.Created);
        var error = await Assert.ThrowsAsync<PostgresException>(() => MigrarAsync("ComentariosDeClientes"));
        Assert.Contains("se volvieron a cargar con el mismo IMEI", error.MessageText);
    }

    [Fact]
    public async Task Dos_cargas_a_la_vez_del_mismo_imei_dejan_una_sola_ficha()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        await VenderAsync(admin, await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin));

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => CargarAsync(api.ClienteAdministrador())));

        Assert.Equal(1, respuestas.Count(r => r.StatusCode == HttpStatusCode.Created));
        foreach (var rechazada in respuestas.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            Assert.Equal((HttpStatusCode.Conflict, "imei_duplicado"), (rechazada.StatusCode, await AyudasCompras.CodigoAsync(rechazada)));
        }
    }

    [Fact]
    public async Task Anular_la_venta_vieja_se_rechaza_mientras_el_celular_tenga_una_ficha_nueva()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var viejo = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var venta = await VenderAsync(admin, viejo);
        var nuevo = (await FichaAsync(await CargarAsync(admin), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        var movimientos = (await AyudasFinanzas.MovimientosAsync(api)).Count;

        var rechazo = await FichaAsync(await AnularAsync(admin, venta), HttpStatusCode.Conflict);

        Assert.Equal("celular_recomprado", rechazo.GetProperty("codigo").GetString());
        Assert.Equal(viejo, Assert.Single(rechazo.GetProperty("celulares").EnumerateArray()).GetProperty("celularId").GetGuid());
        Assert.Contains("iPhone 13", rechazo.ToString());
        Assert.Equal(movimientos, (await AyudasFinanzas.MovimientosAsync(api)).Count);
        Assert.Equal(
            "vendido", await AyudasCompras.EnLaBaseAsync(api, db => db.CelularesEnVenta.Where(c => c.Id == viejo).Select(c => c.Estado).SingleAsync()));

        // Con la ficha nueva archivada (se cargó por error), la venta se anula y no quedan dos en stock.
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{Celulares}/{nuevo}/estado", new CambiarEstadoCelularRequest("archivado"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AnularAsync(admin, venta)).StatusCode);
        var restaurar = await admin.PostAsJsonAsync($"{Celulares}/{nuevo}/estado", new CambiarEstadoCelularRequest("borrador"));
        Assert.Equal((HttpStatusCode.Conflict, "imei_duplicado"), (restaurar.StatusCode, await AyudasCompras.CodigoAsync(restaurar)));
    }

    [Fact]
    public async Task Con_dos_ventas_del_mismo_celular_solo_se_anula_la_ultima()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var primera = await VenderAsync(admin, await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin));
        var segunda = await VenderAsync(admin, await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin));

        Assert.Equal("celular_recomprado", await AyudasCompras.CodigoAsync(await AnularAsync(admin, primera)));
        Assert.Equal(HttpStatusCode.OK, (await AnularAsync(admin, segunda)).StatusCode);
    }

    [Fact]
    public async Task Anular_la_venta_y_volver_a_cargarlo_a_la_vez_nunca_deja_dos_en_stock()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var venta = await VenderAsync(admin, await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin));

        var respuestas = await Task.WhenAll(AnularAsync(api.ClienteAdministrador(), venta), CargarAsync(api.ClienteAdministrador()));

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Single(respuestas, r => r.IsSuccessStatusCode);
        Assert.Equal(
            1,
            await AyudasCompras.EnLaBaseAsync(
                api, db => db.CelularesEnVenta.CountAsync(c => c.Imei == Imei && c.Estado != "vendido" && c.Estado != "archivado")));
    }
}
