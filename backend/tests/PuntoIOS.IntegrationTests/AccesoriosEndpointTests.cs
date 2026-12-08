using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>S23.9: accesorios del panel (productos, variantes, movimientos de stock, fotos, permisos y concurrencia).</summary>
public class AccesoriosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/accesorios";

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    private static ProductoRequest Producto(string nombre = "Funda de silicona MagSafe", List<string>? modelos = null) =>
        new("funda", nombre, "Apple", "Silicona suave al tacto.", modelos ?? ["iPhone 15", "iPhone 15 Pro"]);

    private static async Task<ProductoDto> CrearAsync(HttpClient http, string nombre = "Funda de silicona MagSafe")
    {
        var respuesta = await http.PostAsJsonAsync(Ruta, Producto(nombre));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ProductoDto>())!;
    }

    private static async Task<ProductoDto> AgregarVarianteAsync(
        HttpClient http, Guid productoId, string nombre = "Negro", string? sku = null, int stockInicial = 0, int stockMinimo = 0,
        decimal? costo = null)
    {
        var respuesta = await http.PostAsJsonAsync(
            $"{Ruta}/{productoId}/variantes",
            new AgregarVarianteRequest(nombre, sku, 15_000m, costo, stockMinimo, stockInicial));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ProductoDto>())!;
    }

    private static Task<HttpResponseMessage> MoverAsync(
        HttpClient http, Guid productoId, Guid varianteId, string tipo, int cantidad, string? motivo = null, decimal? costoUnitario = null) =>
        http.PostAsJsonAsync(
            $"{Ruta}/{productoId}/variantes/{varianteId}/movimientos",
            new RegistrarMovimientoRequest(tipo, cantidad, motivo, costoUnitario));

    private static async Task<HttpResponseMessage> SubirFotoAsync(HttpClient http, Guid productoId)
    {
        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "funda.jpg");
        return await http.PostAsync($"{Ruta}/{productoId}/fotos", contenido);
    }

    private static Task<HttpResponseMessage> CambiarEstadoAsync(HttpClient http, Guid productoId, string estado) =>
        http.PostAsJsonAsync($"{Ruta}/{productoId}/estado", new CambiarEstadoProductoRequest(estado));

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static async Task<T> EnLaBaseAsync<T>(TestApi api, Func<PuntoIosDbContext, Task<T>> consulta)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>());
    }

    [Fact]
    public async Task Alta_ficha_edicion_y_listado_con_la_forma_acordada()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var creado = await CrearAsync(admin);
        Assert.Equal(("borrador", "Funda", 0), (creado.Estado, creado.TipoNombre, creado.Variantes.Count));

        var editado = await admin.PutAsJsonAsync($"{Ruta}/{creado.Id}", Producto("Funda transparente", []));
        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);
        var ficha = await admin.GetFromJsonAsync<ProductoDto>($"{Ruta}/{creado.Id}");
        Assert.Equal("Funda transparente", ficha!.Nombre);
        Assert.Empty(ficha.ModelosCompatibles);

        await AgregarVarianteAsync(admin, creado.Id, "Negro", stockInicial: 5, stockMinimo: 1);
        var conDos = await AgregarVarianteAsync(admin, creado.Id, "Lila", sku: "fun-lila", stockMinimo: 1);
        Assert.Equal(["Negro", "Lila"], conDos.Variantes.Select(v => v.Nombre));
        Assert.Matches("^ACC-\\d{6}$", conDos.Variantes[0].Sku);
        Assert.Equal("FUN-LILA", conDos.Variantes[1].Sku);

        var json = await admin.GetStringAsync($"{Ruta}/{creado.Id}");
        using (var documento = JsonDocument.Parse(json))
        {
            var raiz = documento.RootElement;
            string[] propiedades =
            [
                "id", "tipo", "tipoNombre", "nombre", "marca", "descripcion", "modelosCompatibles", "estado", "fotos",
                "variantes", "creadoEn",
            ];
            Assert.Equal(propiedades.Order(), raiz.EnumerateObject().Select(p => p.Name).Order());
            string[] deVariante =
                [
                    "id", "nombre", "sku", "precio", "costo", "stockActual", "stockMinimo", "activa", "stockBajo",
                    "stockReservado", "disponible",
                ];
            Assert.Equal(deVariante.Order(), raiz.GetProperty("variantes")[0].EnumerateObject().Select(p => p.Name).Order());
        }

        var pagina = await admin.GetFromJsonAsync<PagedResult<ProductoResumenDto>>(Ruta);
        var fila = Assert.Single(pagina!.Items);
        Assert.Equal((2, 5, 15_000m, true), (fila.CantidadVariantes, fila.StockTotal, fila.PrecioDesde!.Value, fila.StockBajo));

        var tipos = await admin.GetFromJsonAsync<List<TipoDeAccesorioDto>>($"{Ruta}/tipos");
        Assert.Equal(9, tipos!.Count);
        Assert.Contains(new TipoDeAccesorioDto("repuesto", "Repuesto"), tipos);
        Assert.Contains(new TipoDeAccesorioDto("vidrio", "Vidrio templado"), tipos);
    }

    [Fact]
    public async Task La_busqueda_no_distingue_tildes_y_encuentra_por_sku_y_los_filtros_se_combinan()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var bateria = await CrearAsync(admin, "Batería MagSafe");
        await AgregarVarianteAsync(admin, bateria.Id, "5000 mAh", sku: "BAT-5000", stockInicial: 10, stockMinimo: 2);
        var funda = await CrearAsync(admin, "Funda de silicona");
        await AgregarVarianteAsync(admin, funda.Id, "Negro", stockMinimo: 3, stockInicial: 1);

        async Task<List<Guid>> BuscarAsync(string consulta) =>
            (await admin.GetFromJsonAsync<PagedResult<ProductoResumenDto>>($"{Ruta}?{consulta}"))!.Items.Select(p => p.Id).ToList();

        Assert.Equal([bateria.Id], await BuscarAsync("buscar=BATERIA"));
        Assert.Equal([bateria.Id], await BuscarAsync("buscar=bat-50"));
        Assert.Equal([funda.Id], await BuscarAsync("buscar=iphone%2015%20silicona"));
        Assert.Equal([funda.Id], await BuscarAsync("stockBajo=true"));
        Assert.Empty(await BuscarAsync("tipo=cable"));
        Assert.Equal(2, (await BuscarAsync("estado=borrador")).Count);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"{Ruta}?estado=vendido")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"{Ruta}?tipo=parlante")).StatusCode);
    }

    [Fact]
    public async Task Validaciones_y_recursos_inexistentes()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var producto = await CrearAsync(admin);

        var sinTipo = await admin.PostAsJsonAsync(Ruta, new ProductoRequest(null, "Funda"));
        var nombreCorto = await admin.PostAsJsonAsync(Ruta, new ProductoRequest("funda", "F"));
        var modeloCorto = await admin.PostAsJsonAsync(Ruta, new ProductoRequest("funda", "Funda", ModelosCompatibles: ["X"]));
        Assert.Equal(HttpStatusCode.BadRequest, sinTipo.StatusCode);
        Assert.Equal("tipo_invalido", await CodigoAsync(sinTipo));
        Assert.Equal("nombre_invalido", await CodigoAsync(nombreCorto));
        Assert.Equal("modelos_invalidos", await CodigoAsync(modeloCorto));

        var precio = await admin.PostAsJsonAsync($"{Ruta}/{producto.Id}/variantes", new AgregarVarianteRequest("Negro", Precio: 0m));
        var sku = await admin.PostAsJsonAsync($"{Ruta}/{producto.Id}/variantes", new AgregarVarianteRequest("Negro", "con espacio", 1m));
        Assert.Equal("precio_invalido", await CodigoAsync(precio));
        Assert.Equal("sku_invalido", await CodigoAsync(sku));

        var inexistente = $"{Ruta}/{Guid.NewGuid()}";
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(inexistente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(inexistente, Producto())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CambiarEstadoAsync(admin, Guid.NewGuid(), "publicado")).StatusCode);
        var variante = await admin.PutAsJsonAsync(
            $"{Ruta}/{producto.Id}/variantes/{Guid.NewGuid()}", new ActualizarVarianteRequest("Negro", Precio: 1m));
        Assert.Equal(HttpStatusCode.NotFound, variante.StatusCode);
        Assert.Equal("variante_inexistente", await CodigoAsync(variante));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Ruta}/{producto.Id}/variantes/{Guid.NewGuid()}/movimientos")).StatusCode);
    }

    [Fact]
    public async Task Sku_y_nombre_de_variante_repetidos_responden_409()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var uno = await CrearAsync(admin);
        var otro = await CrearAsync(admin, "Funda transparente");
        await AgregarVarianteAsync(admin, uno.Id, "Negro", sku: "FUN-NEGRO");

        var skuRepetido = await admin.PostAsJsonAsync(
            $"{Ruta}/{otro.Id}/variantes", new AgregarVarianteRequest("Negro", "fun-negro", 1m));
        var nombreRepetido = await admin.PostAsJsonAsync(
            $"{Ruta}/{uno.Id}/variantes", new AgregarVarianteRequest("NEGRO", null, 1m));

        Assert.Equal(HttpStatusCode.Conflict, skuRepetido.StatusCode);
        Assert.Equal("sku_duplicado", await CodigoAsync(skuRepetido));
        Assert.Equal(HttpStatusCode.Conflict, nombreRepetido.StatusCode);
        Assert.Equal("variante_duplicada", await CodigoAsync(nombreRepetido));
    }

    [Fact]
    public async Task Publicar_exige_foto_y_variante_y_archivado_es_terminal()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var producto = await CrearAsync(admin);

        var sinFoto = await CambiarEstadoAsync(admin, producto.Id, "publicado");
        Assert.Equal(HttpStatusCode.Conflict, sinFoto.StatusCode);
        Assert.Equal("faltan_fotos", await CodigoAsync(sinFoto));

        var foto = (await (await SubirFotoAsync(admin, producto.Id)).Content.ReadFromJsonAsync<FotoProductoDto>())!;
        Assert.Equal(0, foto.Orden);
        var sinVariante = await CambiarEstadoAsync(admin, producto.Id, "publicado");
        Assert.Equal("faltan_variantes", await CodigoAsync(sinVariante));

        var conVariante = await AgregarVarianteAsync(admin, producto.Id);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, producto.Id, "publicado")).StatusCode);

        // Publicado: no se queda sin fotos ni sin variantes activas.
        var quitarFoto = await admin.DeleteAsync($"{Ruta}/{producto.Id}/fotos/{foto.Id}");
        Assert.Equal("faltan_fotos", await CodigoAsync(quitarFoto));
        var desactivar = await admin.PutAsJsonAsync(
            $"{Ruta}/{producto.Id}/variantes/{conVariante.Variantes[0].Id}",
            new ActualizarVarianteRequest("Negro", Precio: 15_000m, Activa: false));
        Assert.Equal("faltan_variantes", await CodigoAsync(desactivar));

        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, producto.Id, "oculto")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, producto.Id, "archivado")).StatusCode);
        var restaurar = await CambiarEstadoAsync(admin, producto.Id, "borrador");
        Assert.Equal("transicion_invalida", await CodigoAsync(restaurar));
        var editar = await admin.PutAsJsonAsync($"{Ruta}/{producto.Id}", Producto());
        Assert.Equal(HttpStatusCode.Conflict, editar.StatusCode);
        Assert.Equal("producto_no_editable", await CodigoAsync(editar));
        Assert.Equal(HttpStatusCode.Conflict, (await SubirFotoAsync(admin, producto.Id)).StatusCode);
    }

    [Fact]
    public async Task Las_fotos_se_suben_ordenan_sirven_y_quitan_como_las_de_celulares()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var producto = await CrearAsync(admin);
        var primera = (await (await SubirFotoAsync(admin, producto.Id)).Content.ReadFromJsonAsync<FotoProductoDto>())!;
        var segunda = (await (await SubirFotoAsync(admin, producto.Id)).Content.ReadFromJsonAsync<FotoProductoDto>())!;

        var reordenadas = await admin.PutAsJsonAsync(
            $"{Ruta}/{producto.Id}/fotos/orden", new ReordenarFotosProductoRequest([segunda.Id, primera.Id]));
        Assert.Equal(HttpStatusCode.OK, reordenadas.StatusCode);
        var ficha = await admin.GetFromJsonAsync<ProductoDto>($"{Ruta}/{producto.Id}");
        Assert.Equal([segunda.Id, primera.Id], ficha!.Fotos.Select(f => f.Id));
        var invalido = await admin.PutAsJsonAsync(
            $"{Ruta}/{producto.Id}/fotos/orden", new ReordenarFotosProductoRequest([segunda.Id]));
        Assert.Equal("orden_de_fotos_invalido", await CodigoAsync(invalido));

        var archivo = await admin.GetAsync($"{Ruta}/{producto.Id}/fotos/{primera.Id}");
        Assert.Equal(HttpStatusCode.OK, archivo.StatusCode);
        Assert.Equal("image/jpeg", archivo.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Jpeg, await archivo.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Ruta}/{producto.Id}/fotos/{primera.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Ruta}/{producto.Id}/fotos/{primera.Id}")).StatusCode);
        var fotos = await admin.GetFromJsonAsync<List<FotoProductoDto>>($"{Ruta}/{producto.Id}/fotos");
        Assert.Equal([segunda.Id], fotos!.Select(f => f.Id));

        using var texto = new MultipartFormDataContent();
        var falso = new ByteArrayContent("no soy una imagen"u8.ToArray());
        falso.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        texto.Add(falso, "foto", "falsa.jpg");
        var rechazada = await admin.PostAsync($"{Ruta}/{producto.Id}/fotos", texto);
        Assert.Equal("formato_no_admitido", await CodigoAsync(rechazada));
    }

    [Fact]
    public async Task Los_movimientos_cambian_el_stock_y_quedan_en_su_historial()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var producto = await CrearAsync(admin);
        var varianteId = (await AgregarVarianteAsync(admin, producto.Id, stockInicial: 3)).Variantes[0].Id;

        var ingreso = await MoverAsync(admin, producto.Id, varianteId, "ingreso", 5, costoUnitario: 9_000m);
        Assert.Equal(HttpStatusCode.Created, ingreso.StatusCode);
        Assert.Equal(8, (await ingreso.Content.ReadFromJsonAsync<ProductoDto>())!.Variantes[0].StockActual);

        var insuficiente = await MoverAsync(admin, producto.Id, varianteId, "ajuste_negativo", 9, "Rotura");
        Assert.Equal(HttpStatusCode.Conflict, insuficiente.StatusCode);
        Assert.Equal("stock_insuficiente", await CodigoAsync(insuficiente));
        Assert.Equal("motivo_obligatorio", await CodigoAsync(await MoverAsync(admin, producto.Id, varianteId, "ajuste_negativo", 1)));
        Assert.Equal("tipo_invalido", await CodigoAsync(await MoverAsync(admin, producto.Id, varianteId, "venta", 1)));
        Assert.Equal(
            HttpStatusCode.Created, (await MoverAsync(admin, producto.Id, varianteId, "ajuste_negativo", 2, "Rotura en vidriera")).StatusCode);

        var movimientos = await admin.GetFromJsonAsync<PagedResult<MovimientoDto>>(
            $"{Ruta}/{producto.Id}/variantes/{varianteId}/movimientos?page=1");
        Assert.Equal(3, movimientos!.TotalCount);
        Assert.Equal(["ajuste_negativo", "ingreso", "ingreso"], movimientos.Items.Select(m => m.Tipo));
        Assert.Equal([6, 8, 3], movimientos.Items.Select(m => m.StockResultante));
        Assert.Equal("Rotura en vidriera", movimientos.Items[0].Motivo);
        Assert.Equal("Stock inicial", movimientos.Items[2].Motivo);
        Assert.Equal(9_000m, movimientos.Items[1].CostoUnitario);
        Assert.NotNull(movimientos.Items[0].Usuario);

        // El stock de la base es la suma de los movimientos, y el PUT de la variante no lo toca.
        await admin.PutAsJsonAsync(
            $"{Ruta}/{producto.Id}/variantes/{varianteId}", new ActualizarVarianteRequest("Negro", Precio: 16_000m));
        var stock = await EnLaBaseAsync(api, db => db.VariantesProducto.Where(v => v.Id == varianteId).Select(v => v.StockActual).SingleAsync());
        Assert.Equal(6, stock);
    }

    [Fact]
    public async Task Dos_bajas_simultaneas_nunca_dejan_el_stock_negativo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        for (var ronda = 0; ronda < 4; ronda++)
        {
            var producto = await CrearAsync(admin, $"Cable USB-C {ronda}");
            var varianteId = (await AgregarVarianteAsync(admin, producto.Id, stockInicial: 3)).Variantes[0].Id;

            var respuestas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
                MoverAsync(admin, producto.Id, varianteId, "ajuste_negativo", 1, "Venta de mostrador")));

            Assert.DoesNotContain(respuestas, r => r.StatusCode == HttpStatusCode.InternalServerError);
            Assert.Equal(3, respuestas.Count(r => r.StatusCode == HttpStatusCode.Created));
            Assert.Equal(3, respuestas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
            var (stock, movimientos) = await EnLaBaseAsync(api, async db => (
                await db.VariantesProducto.Where(v => v.Id == varianteId).Select(v => v.StockActual).SingleAsync(),
                await db.MovimientosStock.CountAsync(m => m.VarianteId == varianteId)));
            Assert.Equal(0, stock);
            Assert.Equal(4, movimientos); // stock inicial + 3 bajas
        }
    }

    [Fact]
    public async Task Cruzar_el_minimo_avisa_una_sola_vez_a_quienes_gestionan_accesorios()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var producto = await CrearAsync(admin);
        var varianteId = (await AgregarVarianteAsync(admin, producto.Id, stockInicial: 3, stockMinimo: 1)).Variantes[0].Id;

        await MoverAsync(admin, producto.Id, varianteId, "ajuste_negativo", 2, "Venta de mostrador"); // 3 → 1: cruza
        await MoverAsync(admin, producto.Id, varianteId, "ajuste_negativo", 1, "Venta de mostrador"); // 1 → 0: ya avisó

        async Task<int> AvisosAsync(HttpClient http) =>
            (await http.GetFromJsonAsync<JsonElement>("/api/v1/notificaciones?page=1")).GetProperty("items")
                .EnumerateArray().Count(n => n.GetProperty("tipo").GetString() == TiposDeNotificacion.StockBajo);

        Assert.Equal(1, await AvisosAsync(admin));
        Assert.Equal(1, await AvisosAsync(recepcion));
        Assert.Equal(0, await AvisosAsync(tecnico));
        var aviso = await EnLaBaseAsync(api, db => db.Notificaciones.FirstAsync(n => n.Tipo == TiposDeNotificacion.StockBajo));
        Assert.Equal($"/accesorios/{producto.Id}", aviso.Enlace);
    }

    [Fact]
    public async Task Permisos_por_rol_y_costos_solo_con_ver_costos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var producto = await CrearAsync(admin);
        var ficha = await AgregarVarianteAsync(admin, producto.Id, costo: 8_000m);
        var varianteId = ficha.Variantes[0].Id;
        Assert.Equal(8_000m, ficha.Variantes[0].Costo);

        // Técnico: solo ver.
        Assert.Equal(HttpStatusCode.OK, (await tecnico.GetAsync($"{Ruta}/{producto.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.PostAsJsonAsync(Ruta, Producto())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await MoverAsync(tecnico, producto.Id, varianteId, "ingreso", 1)).StatusCode);

        // Recepción: carga y mueve stock, pero no ve ni carga costos.
        var vista = await recepcion.GetFromJsonAsync<ProductoDto>($"{Ruta}/{producto.Id}");
        Assert.Null(vista!.Variantes[0].Costo);
        Assert.Equal(HttpStatusCode.Created, (await recepcion.PostAsJsonAsync(Ruta, Producto("Vidrio templado"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await MoverAsync(recepcion, producto.Id, varianteId, "ingreso", 2)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await MoverAsync(recepcion, producto.Id, varianteId, "ingreso", 2, costoUnitario: 1m)).StatusCode);
        var conCosto = await recepcion.PostAsJsonAsync(
            $"{Ruta}/{producto.Id}/variantes", new AgregarVarianteRequest("Lila", null, 1m, Costo: 1m));
        Assert.Equal(HttpStatusCode.Forbidden, conCosto.StatusCode);
        Assert.Equal("sin_permiso_costos", await CodigoAsync(conCosto));

        // Editar sin ver costos no pisa el costo.
        var editada = await recepcion.PutAsJsonAsync(
            $"{Ruta}/{producto.Id}/variantes/{varianteId}", new ActualizarVarianteRequest("Negro", Precio: 17_000m));
        Assert.Equal(HttpStatusCode.OK, editada.StatusCode);
        var costo = await EnLaBaseAsync(api, db => db.VariantesProducto.Where(v => v.Id == varianteId).Select(v => v.Costo).SingleAsync());
        Assert.Equal(8_000m, costo);

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(Ruta)).StatusCode);
    }
}
