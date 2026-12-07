using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.CatalogoPublico;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>S23: catálogo público anónimo (solo disponibles y reservados, sin IMEI ni costos, límite por IP).</summary>
public class CatalogoPublicoEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string RutaPrivada = "/api/v1/celulares";
    private const string RutaPublica = "/api/v1/publico/celulares";

    /// <summary>IMEI válidos (Luhn) y distintos: el IMEI es único por local entre los no archivados.</summary>
    private static readonly string[] Imeis =
    [
        "355260181590838",
        "350166131860913",
        "353909960308240",
        "356281948219932",
        "355181909378654",
        "357975432319483",
        "357574911862525",
        "357601895559791",
    ];

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    /// <summary>Únicas propiedades que puede tener un equipo en el JSON público.</summary>
    private static readonly string[] PropiedadesPublicas =
    [
        "id", "marca", "modelo", "almacenamiento", "color", "estadoFisico", "saludBateria", "defectos", "precioVenta",
        "estado", "fotoIds",
    ];

    private static async Task<CelularDto> CrearAsync(HttpClient http, string imei, string modelo = "iPhone 13")
    {
        var respuesta = await http.PostAsJsonAsync(
            RutaPrivada,
            new CrearCelularRequest(
                "Apple", modelo, "128 GB", "Azul", "muy_bueno", 92, imei, "Rayón leve en el marco", ["caja", "cable"],
                "Funda de regalo", 850_000m));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CelularDto>())!;
    }

    private static async Task<FotoCelularDto> SubirFotoAsync(HttpClient http, Guid celularId)
    {
        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "celular.jpg");
        var respuesta = await http.PostAsync($"{RutaPrivada}/{celularId}/fotos", contenido);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<FotoCelularDto>())!;
    }

    private static async Task CambiarEstadoAsync(HttpClient http, Guid celularId, string estado)
    {
        var respuesta = await http.PostAsJsonAsync($"{RutaPrivada}/{celularId}/estado", new CambiarEstadoCelularRequest(estado));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    /// <summary>Celular con una foto, publicado (disponible).</summary>
    private static async Task<(CelularDto Celular, FotoCelularDto Foto)> PublicarAsync(HttpClient http, string imei, string modelo = "iPhone 13")
    {
        var celular = await CrearAsync(http, imei, modelo);
        var foto = await SubirFotoAsync(http, celular.Id);
        await CambiarEstadoAsync(http, celular.Id, "disponible");
        return (celular, foto);
    }

    private static async Task SqlAsync(TestApi api, string sql, params object[] parametros)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        await db.Database.ExecuteSqlRawAsync(sql, parametros);
    }

    /// <summary>
    /// Reservado y vendido no tienen transición manual: acá se ponen directo en la base para probar solo el catálogo (el
    /// recorrido real con reserva y venta está en <c>ReservasYVentasCelularesEndpointTests</c>).
    /// </summary>
    private static Task ForzarEstadoAsync(TestApi api, Guid celularId, string estado) =>
        SqlAsync(api, "UPDATE celulares_en_venta SET estado = {0} WHERE id = {1}", estado, celularId);

    private static Task FijarCreadoEnAsync(TestApi api, Guid celularId, DateTimeOffset creadoEn) =>
        SqlAsync(api, "UPDATE celulares_en_venta SET creado_en = {0} WHERE id = {1}", creadoEn, celularId);

    private static async Task<List<CelularPublicoDto>> ListarAsync(HttpClient http)
    {
        var respuesta = await http.GetAsync(RutaPublica);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<List<CelularPublicoDto>>())!;
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    [Fact]
    public async Task Sin_cuenta_y_sin_equipos_publicados_devuelve_una_lista_vacia()
    {
        using var api = await TestApi.CrearAsync(postgres);

        var respuesta = await api.Cliente().GetAsync(RutaPublica);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("[]", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Lista_solo_disponibles_y_reservados_con_los_disponibles_primero_y_los_mas_nuevos_antes()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ahora = DateTimeOffset.UtcNow;

        var borrador = await CrearAsync(admin, Imeis[0]);
        var (disponibleViejo, _) = await PublicarAsync(admin, Imeis[1], "iPhone 12");
        var (disponibleNuevo, _) = await PublicarAsync(admin, Imeis[2], "iPhone 14");
        var (reservado, _) = await PublicarAsync(admin, Imeis[3], "iPhone 15");
        var (vendido, _) = await PublicarAsync(admin, Imeis[4]);
        var (oculto, _) = await PublicarAsync(admin, Imeis[5]);
        var archivado = await CrearAsync(admin, Imeis[6]);
        await ForzarEstadoAsync(api, reservado.Id, "reservado");
        await ForzarEstadoAsync(api, vendido.Id, "vendido");
        await CambiarEstadoAsync(admin, oculto.Id, "oculto");
        await CambiarEstadoAsync(admin, archivado.Id, "archivado");

        // El reservado es el más nuevo de todos: igual va después de los disponibles.
        await FijarCreadoEnAsync(api, disponibleViejo.Id, ahora.AddDays(-3));
        await FijarCreadoEnAsync(api, disponibleNuevo.Id, ahora.AddDays(-1));
        await FijarCreadoEnAsync(api, reservado.Id, ahora);

        var lista = await ListarAsync(api.Cliente());

        Assert.Equal([disponibleNuevo.Id, disponibleViejo.Id, reservado.Id], lista.Select(c => c.Id));
        Assert.Equal(["disponible", "disponible", "reservado"], lista.Select(c => c.Estado));
        Assert.DoesNotContain(lista, c => c.Id == borrador.Id || c.Id == vendido.Id || c.Id == oculto.Id || c.Id == archivado.Id);
    }

    [Fact]
    public async Task La_ficha_publica_trae_los_datos_de_venta_y_las_fotos_en_orden()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin, Imeis[0]);
        var primera = await SubirFotoAsync(admin, celular.Id);
        var segunda = await SubirFotoAsync(admin, celular.Id);
        var orden = await admin.PutAsJsonAsync(
            $"{RutaPrivada}/{celular.Id}/fotos/orden", new ReordenarFotosRequest([segunda.Id, primera.Id]));
        Assert.Equal(HttpStatusCode.OK, orden.StatusCode);
        await CambiarEstadoAsync(admin, celular.Id, "disponible");

        var respuesta = await api.Cliente().GetAsync($"{RutaPublica}/{celular.Id}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.Public);
        var ficha = (await respuesta.Content.ReadFromJsonAsync<CelularPublicoDto>())!;
        Assert.Equal(("Apple", "iPhone 13", "128 GB", "Azul"), (ficha.Marca, ficha.Modelo, ficha.Almacenamiento, ficha.Color));
        Assert.Equal(new EstadoFisicoPublicoDto("muy_bueno", "Muy bueno"), ficha.EstadoFisico);
        Assert.Equal(
            (92, "Rayón leve en el marco", 850_000m, "disponible"),
            (ficha.SaludBateria!.Value, ficha.Defectos!, ficha.PrecioVenta!.Value, ficha.Estado));
        Assert.Equal([segunda.Id, primera.Id], ficha.FotoIds);
    }

    [Fact]
    public async Task El_json_publico_no_lleva_imei_costos_gastos_ni_datos_internos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (celular, _) = await PublicarAsync(admin, Imeis[0]);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PutAsJsonAsync($"{RutaPrivada}/{celular.Id}/costo", new CambiarCostoCompraRequest(600_000m))).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{RutaPrivada}/{celular.Id}/gastos", new AgregarGastoRequest("Batería nueva", 45_000m))).StatusCode);
        var anonimo = api.Cliente();

        var lista = await anonimo.GetStringAsync(RutaPublica);
        var ficha = await anonimo.GetStringAsync($"{RutaPublica}/{celular.Id}");

        foreach (var json in new[] { lista, ficha })
        {
            Assert.DoesNotContain(Imeis[0], json);
            Assert.DoesNotContain("•", json);
            foreach (var prohibido in new[]
                     {
                         "imei", "costo", "gasto", "ganancia", "margen", "accesorios", "creado", "usuario", "editable",
                         "estadosDisponibles", "Batería nueva", "Funda de regalo",
                     })
            {
                Assert.DoesNotContain(prohibido, json, StringComparison.OrdinalIgnoreCase);
            }
        }

        using var documentoLista = JsonDocument.Parse(lista);
        using var documentoFicha = JsonDocument.Parse(ficha);
        var equipo = Assert.Single(documentoLista.RootElement.EnumerateArray());
        foreach (var elemento in new[] { equipo, documentoFicha.RootElement })
        {
            Assert.Equal(
                PropiedadesPublicas.Order(StringComparer.Ordinal),
                elemento.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            Assert.Equal(
                ["codigo", "nombre"],
                elemento.GetProperty("estadoFisico").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public async Task Ficha_y_fotos_de_equipos_no_visibles_responden_404()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var borrador = await CrearAsync(admin, Imeis[0]);
        var fotoBorrador = await SubirFotoAsync(admin, borrador.Id);
        var (vendido, fotoVendido) = await PublicarAsync(admin, Imeis[1]);
        await ForzarEstadoAsync(api, vendido.Id, "vendido");
        var (oculto, fotoOculto) = await PublicarAsync(admin, Imeis[2]);
        await CambiarEstadoAsync(admin, oculto.Id, "oculto");
        var archivado = await CrearAsync(admin, Imeis[3]);
        var fotoArchivado = await SubirFotoAsync(admin, archivado.Id);
        await CambiarEstadoAsync(admin, archivado.Id, "archivado");
        var anonimo = api.Cliente();

        foreach (var (celularId, fotoId) in new[]
                 {
                     (borrador.Id, fotoBorrador.Id),
                     (vendido.Id, fotoVendido.Id),
                     (oculto.Id, fotoOculto.Id),
                     (archivado.Id, fotoArchivado.Id),
                     (Guid.NewGuid(), Guid.NewGuid()),
                 })
        {
            var ficha = await anonimo.GetAsync($"{RutaPublica}/{celularId}");
            Assert.Equal(HttpStatusCode.NotFound, ficha.StatusCode);
            Assert.Equal(CatalogoPublicoErrores.EquipoNoDisponible, await CodigoAsync(ficha));

            var foto = await anonimo.GetAsync($"{RutaPublica}/{celularId}/fotos/{fotoId}");
            Assert.Equal(HttpStatusCode.NotFound, foto.StatusCode);
            Assert.Equal(CatalogoPublicoErrores.FotoInexistente, await CodigoAsync(foto));
        }
    }

    [Fact]
    public async Task La_foto_de_un_equipo_visible_se_sirve_con_cache_publica_y_un_reservado_tambien_se_ve()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (disponible, fotoDisponible) = await PublicarAsync(admin, Imeis[0]);
        var (reservado, fotoReservado) = await PublicarAsync(admin, Imeis[1]);
        await ForzarEstadoAsync(api, reservado.Id, "reservado");
        var anonimo = api.Cliente();

        foreach (var (celularId, fotoId) in new[] { (disponible.Id, fotoDisponible.Id), (reservado.Id, fotoReservado.Id) })
        {
            var foto = await anonimo.GetAsync($"{RutaPublica}/{celularId}/fotos/{fotoId}");

            Assert.Equal(HttpStatusCode.OK, foto.StatusCode);
            Assert.Equal("image/jpeg", foto.Content.Headers.ContentType?.MediaType);
            Assert.Equal(Jpeg, await foto.Content.ReadAsByteArrayAsync());
            Assert.True(foto.Headers.CacheControl?.Public);
            Assert.True(foto.Headers.CacheControl?.MaxAge > TimeSpan.Zero);
        }

        var ficha = await anonimo.GetFromJsonAsync<CelularPublicoDto>($"{RutaPublica}/{reservado.Id}");
        Assert.Equal("reservado", ficha!.Estado);
    }

    [Fact]
    public async Task Una_foto_quitada_o_de_otro_equipo_responde_404_y_no_figura_en_la_ficha()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (celular, primera) = await PublicarAsync(admin, Imeis[0]);
        var segunda = await SubirFotoAsync(admin, celular.Id);
        var (otro, fotoDelOtro) = await PublicarAsync(admin, Imeis[1]);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{RutaPrivada}/{celular.Id}/fotos/{primera.Id}")).StatusCode);
        var anonimo = api.Cliente();

        var quitada = await anonimo.GetAsync($"{RutaPublica}/{celular.Id}/fotos/{primera.Id}");
        var cruzada = await anonimo.GetAsync($"{RutaPublica}/{celular.Id}/fotos/{fotoDelOtro.Id}");
        var ficha = await anonimo.GetFromJsonAsync<CelularPublicoDto>($"{RutaPublica}/{celular.Id}");

        Assert.Equal(HttpStatusCode.NotFound, quitada.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, cruzada.StatusCode);
        Assert.Equal([segunda.Id], ficha!.FotoIds);
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync($"{RutaPublica}/{otro.Id}/fotos/{fotoDelOtro.Id}")).StatusCode);
    }

    [Fact]
    public async Task Los_equipos_de_otro_local_no_se_ven()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (propio, _) = await PublicarAsync(admin, Imeis[0]);
        var (ajeno, fotoAjena) = await PublicarAsync(admin, Imeis[1]);
        var otroLocal = Guid.NewGuid();
        await SqlAsync(api, "INSERT INTO locales (id, nombre) VALUES ({0}, 'Otro local')", otroLocal);
        await SqlAsync(api, "UPDATE celulares_en_venta SET local_id = {0} WHERE id = {1}", otroLocal, ajeno.Id);
        await SqlAsync(api, "UPDATE fotos_celular SET local_id = {0} WHERE celular_id = {1}", otroLocal, ajeno.Id);
        var anonimo = api.Cliente();

        var lista = await ListarAsync(anonimo);

        Assert.Equal([propio.Id], lista.Select(c => c.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync($"{RutaPublica}/{ajeno.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync($"{RutaPublica}/{ajeno.Id}/fotos/{fotoAjena.Id}")).StatusCode);
    }

    [Fact]
    public async Task Superar_el_cupo_por_ip_responde_429_con_retry_after_y_las_fotos_tienen_su_propio_cupo()
    {
        using var api = await TestApi.CrearAsync(
            postgres,
            new Dictionary<string, string?>
            {
                ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "2",
                ["CatalogoPublico:FotosPorMinutoPorIp"] = "1",
            });
        var admin = api.ClienteAdministrador();
        var (celular, foto) = await PublicarAsync(admin, Imeis[0]);
        var anonimo = api.Cliente();

        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync(RutaPublica)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync($"{RutaPublica}/{celular.Id}")).StatusCode);
        var tercera = await anonimo.GetAsync(RutaPublica);

        Assert.Equal(HttpStatusCode.TooManyRequests, tercera.StatusCode);
        Assert.Equal("demasiadas_consultas", await CodigoAsync(tercera));
        Assert.True(tercera.Headers.RetryAfter?.Delta > TimeSpan.Zero);

        // Las fotos no gastan el cupo de las consultas (ya agotado) pero tienen el suyo.
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync($"{RutaPublica}/{celular.Id}/fotos/{foto.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            (await anonimo.GetAsync($"{RutaPublica}/{celular.Id}/fotos/{foto.Id}")).StatusCode);
    }
}
