using System.Net;
using System.Net.Http.Json;
using PuntoIOS.Api.Controllers;

namespace PuntoIOS.IntegrationTests;

/// <summary>Editar una variante sin tocar el costo no pisa el costo promedio que dejó una compra.</summary>
public class CostoDeVarianteEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Guardar_otro_dato_despues_de_una_compra_conserva_el_costo_promedio()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (producto, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", "funda", 10, 1_000m);
        var proveedor = await AyudasCompras.ProveedorAsync(admin);

        // La pantalla se abrió con costo 1.000; mientras tanto entró una compra que lo llevó a 1.500.
        Assert.Equal(HttpStatusCode.Created, (await AyudasCompras.ComprarAsync(admin, proveedor, (variante, 10, 2_000m))).StatusCode);
        var ruta = $"{AyudasCompras.RutaAccesorios}/{producto}/variantes/{variante}";
        var sinTocarElCosto = await admin.PutAsJsonAsync(
            ruta, new { nombre = "Única", precio = 12_000m, costo = 1_000m, activa = true, actualizarCosto = false });
        Assert.Equal(HttpStatusCode.OK, sinTocarElCosto.StatusCode);
        Assert.Equal(1_500m, (await AyudasCompras.StockAsync(api, variante)).Costo);

        var tocandoElCosto = await admin.PutAsJsonAsync(
            ruta, new { nombre = "Única", precio = 12_000m, costo = 1_800m, activa = true, actualizarCosto = true });
        Assert.Equal(HttpStatusCode.OK, tocandoElCosto.StatusCode);
        Assert.Equal(1_800m, (await AyudasCompras.StockAsync(api, variante)).Costo);

        // Sin el campo (la versión anterior de la página) sigue como siempre: el costo que viene reemplaza al que había.
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(ruta, new ActualizarVarianteRequest("Única", null, 12_000m))).StatusCode);
        Assert.Null((await AyudasCompras.StockAsync(api, variante)).Costo);
    }
}
