using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.TiendaPublica;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// S23.9: tienda pública de accesorios (solo publicados con variantes activas, sin SKU, costos ni stock exacto; filtro por
/// modelo con los universales; 404 uniforme).
/// </summary>
public class TiendaPublicaEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string RutaPrivada = "/api/v1/accesorios";
    private const string RutaPublica = "/api/v1/publico/accesorios";

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    /// <summary>Únicas propiedades que puede tener un accesorio en el listado público.</summary>
    private static readonly string[] PropiedadesDelListado =
    [
        "id", "tipo", "tipoNombre", "nombre", "marca", "modelosCompatibles", "fotos", "precioDesde", "precioHasta",
        "disponibilidad",
    ];

    /// <summary>Límites altos: todas las solicitudes de la prueba salen de la misma "IP".</summary>
    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["CatalogoPublico:FotosPorMinutoPorIp"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    private static async Task<ProductoDto> CrearAsync(
        HttpClient http, string nombre, List<string> modelos, string tipo = "funda", string? marca = "Apple")
    {
        var respuesta = await http.PostAsJsonAsync(RutaPrivada, new ProductoRequest(tipo, nombre, marca, "Descripción pública.", modelos));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ProductoDto>())!;
    }

    private static async Task<ProductoDto> AgregarVarianteAsync(
        HttpClient http, Guid productoId, string nombre, decimal precio, int stockInicial)
    {
        var respuesta = await http.PostAsJsonAsync(
            $"{RutaPrivada}/{productoId}/variantes",
            new AgregarVarianteRequest(nombre, $"SKU-{Guid.NewGuid():N}"[..20], precio, 4_321.09m, 1, stockInicial));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ProductoDto>())!;
    }

    private static async Task<FotoProductoDto> SubirFotoAsync(HttpClient http, Guid productoId)
    {
        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "accesorio.jpg");
        var respuesta = await http.PostAsync($"{RutaPrivada}/{productoId}/fotos", contenido);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<FotoProductoDto>())!;
    }

    private static async Task CambiarEstadoAsync(HttpClient http, Guid productoId, string estado)
    {
        var respuesta = await http.PostAsJsonAsync($"{RutaPrivada}/{productoId}/estado", new CambiarEstadoProductoRequest(estado));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    /// <summary>Producto con una foto y una variante (con el stock indicado), publicado.</summary>
    private static async Task<(ProductoDto Producto, FotoProductoDto Foto)> PublicarAsync(
        HttpClient http, string nombre, List<string>? modelos = null, int stock = 10, string tipo = "funda")
    {
        var producto = await CrearAsync(http, nombre, modelos ?? [], tipo);
        await AgregarVarianteAsync(http, producto.Id, "Negro", 15_000m, stock);
        var foto = await SubirFotoAsync(http, producto.Id);
        await CambiarEstadoAsync(http, producto.Id, "publicado");
        return (producto, foto);
    }

    private static async Task SqlAsync(TestApi api, string sql, params object[] parametros)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        await db.Database.ExecuteSqlRawAsync(sql, parametros);
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static async Task<List<string>> NombresAsync(HttpClient anonimo, string consulta = "") =>
        (await anonimo.GetFromJsonAsync<List<ProductoPublicoResumenDto>>($"{RutaPublica}{consulta}"))!.Select(p => p.Nombre).ToList();

    [Fact]
    public async Task Sin_productos_publicados_devuelve_listas_vacias()
    {
        using var api = await CrearApiAsync();
        await CrearAsync(api.ClienteAdministrador(), "Funda en borrador", ["iPhone 13"]);
        var anonimo = api.Cliente();

        var respuesta = await anonimo.GetAsync(RutaPublica);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromSeconds(30), respuesta.Headers.CacheControl!.MaxAge);
        Assert.Empty((await respuesta.Content.ReadFromJsonAsync<List<ProductoPublicoResumenDto>>())!);
        Assert.Empty((await anonimo.GetFromJsonAsync<List<string>>($"{RutaPublica}/modelos"))!);
    }

    [Fact]
    public async Task Lista_los_publicados_con_stock_primero_y_por_nombre_y_filtra_por_tipo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        await PublicarAsync(admin, "Funda Zeta", stock: 5);
        await PublicarAsync(admin, "Funda Alfa", stock: 0);
        await PublicarAsync(admin, "Cargador 20 W", stock: 2, tipo: "cargador");
        var oculto = await PublicarAsync(admin, "Funda oculta");
        await CambiarEstadoAsync(admin, oculto.Producto.Id, "oculto");
        await CrearAsync(admin, "Funda borrador", []);
        var anonimo = api.Cliente();

        Assert.Equal(["Cargador 20 W", "Funda Zeta", "Funda Alfa"], await NombresAsync(anonimo));
        Assert.Equal(["Cargador 20 W"], await NombresAsync(anonimo, "?tipo=cargador"));
        Assert.Equal(HttpStatusCode.BadRequest, (await anonimo.GetAsync($"{RutaPublica}?tipo=parlante")).StatusCode);

        var lista = (await anonimo.GetFromJsonAsync<List<ProductoPublicoResumenDto>>(RutaPublica))!;
        Assert.Equal(
            ["ultimas_unidades", "disponible", "sin_stock"],
            lista.Select(p => p.Disponibilidad));
        Assert.Equal((15_000m, 15_000m), (lista[0].PrecioDesde, lista[0].PrecioHasta));
        Assert.Equal("Cargador", lista[0].TipoNombre);
    }

    [Fact]
    public async Task Con_modelo_incluye_los_compatibles_y_los_universales_y_los_modelos_salen_ordenados()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        await PublicarAsync(admin, "Funda iPhone 13", ["iPhone 13", "iPhone 13 Pro"]);
        await PublicarAsync(admin, "Funda iPhone 8", ["iPhone 8"]);
        await PublicarAsync(admin, "Cable universal", [], tipo: "cable");
        var oculto = await PublicarAsync(admin, "Funda iPhone 15", ["iPhone 15"]);
        await CambiarEstadoAsync(admin, oculto.Producto.Id, "oculto");
        var anonimo = api.Cliente();

        Assert.Equal(["Cable universal", "Funda iPhone 13"], await NombresAsync(anonimo, "?modelo=iPhone%2013"));
        Assert.Equal(["Cable universal"], await NombresAsync(anonimo, "?modelo=iPhone%2015"));
        Assert.Equal(["Cable universal"], await NombresAsync(anonimo, "?modelo=iPhone%2013&tipo=cable"));
        Assert.Equal(3, (await NombresAsync(anonimo)).Count);

        var modelos = await anonimo.GetFromJsonAsync<List<string>>($"{RutaPublica}/modelos");
        Assert.Equal(["iPhone 8", "iPhone 13", "iPhone 13 Pro"], modelos);
    }

    [Fact]
    public async Task La_ficha_publica_trae_descripcion_y_variantes_activas_sin_datos_internos()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var producto = await CrearAsync(admin, "Funda de silicona", ["iPhone 15"]);
        await AgregarVarianteAsync(admin, producto.Id, "Negro", 15_000m, 10);
        await AgregarVarianteAsync(admin, producto.Id, "Lila", 16_500m, 2);
        var ficha = await AgregarVarianteAsync(admin, producto.Id, "Rojo", 14_000m, 0);
        var inactiva = await AgregarVarianteAsync(admin, producto.Id, "Verde", 1_000m, 9);
        var verde = inactiva.Variantes.Single(v => v.Nombre == "Verde");
        var desactivar = await admin.PutAsJsonAsync(
            $"{RutaPrivada}/{producto.Id}/variantes/{verde.Id}", new ActualizarVarianteRequest("Verde", Precio: 1_000m, Activa: false));
        Assert.Equal(HttpStatusCode.OK, desactivar.StatusCode);
        var foto = await SubirFotoAsync(admin, producto.Id);
        await CambiarEstadoAsync(admin, producto.Id, "publicado");
        var anonimo = api.Cliente();

        var respuesta = await anonimo.GetAsync($"{RutaPublica}/{producto.Id}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var json = await respuesta.Content.ReadAsStringAsync();
        var publico = JsonSerializer.Deserialize<ProductoPublicoDto>(json, JsonSerializerOptions.Web)!;

        Assert.Equal("Descripción pública.", publico.Descripcion);
        Assert.Equal(["iPhone 15"], publico.ModelosCompatibles);
        Assert.Equal([foto.Id], publico.Fotos.Select(f => f.Id));
        Assert.Equal((14_000m, 16_500m, "disponible"), (publico.PrecioDesde, publico.PrecioHasta, publico.Disponibilidad));
        Assert.Equal(
            [("Negro", "disponible"), ("Lila", "ultimas_unidades"), ("Rojo", "sin_stock")],
            publico.Variantes.Select(v => (v.Nombre, v.Disponibilidad)));

        // Nunca SKU, costos, stock exacto, mínimos, movimientos, estado ni fechas.
        using var documento = JsonDocument.Parse(json);
        string[] permitidas = [.. PropiedadesDelListado, "descripcion", "variantes"];
        Assert.Equal(permitidas.Order(), documento.RootElement.EnumerateObject().Select(p => p.Name).Order());
        Assert.All(
            documento.RootElement.GetProperty("variantes").EnumerateArray(),
            v => Assert.Equal(
                new[] { "cantidadMaxima", "disponibilidad", "id", "nombre", "precio" },
                v.EnumerateObject().Select(p => p.Name).Order()));
        foreach (var prohibido in new[] { "sku", "costo", "stockActual", "stockMinimo", "movimientos", "4321.09", "estado" })
        {
            Assert.DoesNotContain(prohibido, json, StringComparison.OrdinalIgnoreCase);
        }

        var listado = await anonimo.GetStringAsync(RutaPublica);
        using var documentoListado = JsonDocument.Parse(listado);
        Assert.Equal(
            PropiedadesDelListado.Order(),
            documentoListado.RootElement[0].EnumerateObject().Select(p => p.Name).Order());
        Assert.DoesNotContain("sku", listado, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(ficha.Variantes[0].Id.ToString(), json);
    }

    [Fact]
    public async Task Borrador_oculto_archivado_inexistente_y_otro_local_dan_el_mismo_404()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var borrador = await CrearAsync(admin, "Funda en borrador", []);
        var oculto = await PublicarAsync(admin, "Funda oculta");
        await CambiarEstadoAsync(admin, oculto.Producto.Id, "oculto");
        var archivado = await PublicarAsync(admin, "Funda archivada");
        await CambiarEstadoAsync(admin, archivado.Producto.Id, "archivado");
        var sinVariantes = await PublicarAsync(admin, "Funda sin variantes activas");
        await SqlAsync(api, "UPDATE variantes_producto SET activa = false WHERE producto_id = {0}", sinVariantes.Producto.Id);
        var ajeno = await PublicarAsync(admin, "Funda de otro local");
        var otroLocal = Guid.NewGuid();
        await SqlAsync(api, "INSERT INTO locales (id, nombre) VALUES ({0}, 'Otro local')", otroLocal);
        await SqlAsync(api, "UPDATE productos SET local_id = {0} WHERE id = {1}", otroLocal, ajeno.Producto.Id);
        await SqlAsync(api, "UPDATE variantes_producto SET local_id = {0} WHERE producto_id = {1}", otroLocal, ajeno.Producto.Id);
        await SqlAsync(api, "UPDATE fotos_producto SET local_id = {0} WHERE producto_id = {1}", otroLocal, ajeno.Producto.Id);
        var visible = await PublicarAsync(admin, "Funda visible");
        var anonimo = api.Cliente();

        foreach (var id in new[] { borrador.Id, oculto.Producto.Id, archivado.Producto.Id, sinVariantes.Producto.Id, ajeno.Producto.Id, Guid.NewGuid() })
        {
            var respuesta = await anonimo.GetAsync($"{RutaPublica}/{id}");
            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
            Assert.Equal(TiendaPublicaErrores.ProductoNoDisponible, await CodigoAsync(respuesta));
        }

        foreach (var (productoId, fotoId) in new[]
                 {
                     (oculto.Producto.Id, oculto.Foto.Id), (archivado.Producto.Id, archivado.Foto.Id),
                     (sinVariantes.Producto.Id, sinVariantes.Foto.Id), (ajeno.Producto.Id, ajeno.Foto.Id),
                     (visible.Producto.Id, oculto.Foto.Id),
                 })
        {
            var foto = await anonimo.GetAsync($"{RutaPublica}/{productoId}/fotos/{fotoId}");
            Assert.Equal(HttpStatusCode.NotFound, foto.StatusCode);
            Assert.Equal(TiendaPublicaErrores.FotoInexistente, await CodigoAsync(foto));
        }

        Assert.Equal(["Funda visible"], await NombresAsync(anonimo));
    }

    [Fact]
    public async Task Un_repuesto_publicado_sin_foto_nunca_se_ve_en_la_tienda_publica()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        // S29a: un repuesto se publica sin foto (no la exige) y aun así nunca sale en la tienda pública.
        var repuesto = await CrearAsync(admin, "Módulo de pantalla iPhone 13", ["iPhone 13"], tipo: "repuesto", marca: null);
        await AgregarVarianteAsync(admin, repuesto.Id, "OLED", 90_000m, 4);
        await CambiarEstadoAsync(admin, repuesto.Id, "publicado");
        var conFoto = await CrearAsync(admin, "Batería iPhone 12", ["iPhone 12"], tipo: "repuesto", marca: null);
        await AgregarVarianteAsync(admin, conFoto.Id, "Original", 30_000m, 2);
        var foto = await SubirFotoAsync(admin, conFoto.Id);
        await CambiarEstadoAsync(admin, conFoto.Id, "publicado");
        await PublicarAsync(admin, "Funda visible", ["iPhone 13"]);
        var anonimo = api.Cliente();

        Assert.Equal(["Funda visible"], await NombresAsync(anonimo));
        Assert.Equal(["Funda visible"], await NombresAsync(anonimo, "?modelo=iPhone%2013"));
        Assert.Empty(await NombresAsync(anonimo, "?tipo=repuesto"));
        Assert.Equal(["iPhone 13"], (await anonimo.GetFromJsonAsync<List<string>>($"{RutaPublica}/modelos"))!);

        foreach (var id in new[] { repuesto.Id, conFoto.Id })
        {
            var respuesta = await anonimo.GetAsync($"{RutaPublica}/{id}");
            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
            Assert.Equal(TiendaPublicaErrores.ProductoNoDisponible, await CodigoAsync(respuesta));
        }

        var fotoPublica = await anonimo.GetAsync($"{RutaPublica}/{conFoto.Id}/fotos/{foto.Id}");
        Assert.Equal(HttpStatusCode.NotFound, fotoPublica.StatusCode);

        // En el panel sigue publicado y visible.
        var enElPanel = (await admin.GetFromJsonAsync<ProductoDto>($"{RutaPrivada}/{repuesto.Id}"))!;
        Assert.Equal(("publicado", "Repuesto"), (enElPanel.Estado, enElPanel.TipoNombre));
    }

    [Fact]
    public async Task La_foto_de_un_accesorio_visible_se_sirve_con_cache_publica()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (producto, foto) = await PublicarAsync(admin, "Funda con foto");

        var respuesta = await api.Cliente().GetAsync($"{RutaPublica}/{producto.Id}/fotos/{foto.Id}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromHours(1), respuesta.Headers.CacheControl!.MaxAge);
        Assert.Equal("image/jpeg", respuesta.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Jpeg, await respuesta.Content.ReadAsByteArrayAsync());
    }
}
