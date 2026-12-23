using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// S29b: sección Repuestos y autorización por tipo de producto (cada sección es de su rol; los costos de repuestos con
/// repuestos.ver_costos; un producto no cambia entre repuesto y accesorio).
/// </summary>
public class RepuestosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Accesorios = AyudasCompras.RutaAccesorios;
    private const string Repuestos = AyudasCompras.RutaRepuestos;

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    private static ProductoRequest Datos(string tipo, string nombre) => new(tipo, nombre, null, null, ["iPhone 13"]);

    private static async Task<HttpResponseMessage> SubirFotoAsync(HttpClient http, Guid productoId)
    {
        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "pieza.jpg");
        return await http.PostAsync($"{Accesorios}/{productoId}/fotos", contenido);
    }

    [Fact]
    public async Task El_listado_de_accesorios_nunca_trae_repuestos_y_el_de_repuestos_solo_repuestos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (fundaId, _) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda transparente");
        var (pantallaId, _) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla OLED iPhone 13", "repuesto", stockInicial: 1, stockMinimo: 2);
        var (bateriaId, _) = await AyudasCompras.ProductoConVarianteAsync(admin, "Batería iPhone 12", "repuesto", stockInicial: 9, stockMinimo: 2);

        async Task<List<Guid>> Ids(string ruta) =>
            (await admin.GetFromJsonAsync<PagedResult<ProductoResumenDto>>(ruta))!.Items.Select(p => p.Id).ToList();

        Assert.Equal([fundaId], await Ids(Accesorios));
        Assert.Empty(await Ids($"{Accesorios}?tipo=repuesto"));
        Assert.Empty(await Ids($"{Accesorios}?buscar=pantalla"));
        Assert.Equal([bateriaId, pantallaId], await Ids(Repuestos));
        Assert.Equal([pantallaId], await Ids($"{Repuestos}?buscar=OLED"));
        Assert.Equal([pantallaId], await Ids($"{Repuestos}?stockBajo=true"));
        Assert.Equal([bateriaId, pantallaId], await Ids($"{Repuestos}?tipo=funda")); // el tipo no aplica en Repuestos
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"{Repuestos}?estado=vendido")).StatusCode);

        // Por id: la sección Repuestos no muestra accesorios; desde Accesorios un repuesto se ve con repuestos.ver.
        var noEsRepuesto = await admin.GetAsync($"{Repuestos}/{fundaId}");
        Assert.Equal(HttpStatusCode.NotFound, noEsRepuesto.StatusCode);
        Assert.Equal("producto_inexistente", await AyudasCompras.CodigoAsync(noEsRepuesto));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{Accesorios}/{pantallaId}")).StatusCode);
    }

    [Fact]
    public async Task Accesorios_gestionar_no_alcanza_para_un_repuesto_y_repuestos_gestionar_si()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var gestor = await AyudasCompras.UsuarioConPermisosAsync(
            api, "repuestos@x.com", Permisos.RepuestosVer, Permisos.RepuestosGestionar, Permisos.PreciosDefinir);
        var (fundaId, fundaVariante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda");
        var (repuestoId, varianteId) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 5);

        // Recepción (accesorios.gestionar y accesorios.stock): nada sobre el repuesto, 403 sin_permiso_repuestos.
        var respuestas = new[]
        {
            await recepcion.PostAsJsonAsync(Accesorios, Datos("repuesto", "Flex de carga")),
            await recepcion.PutAsJsonAsync($"{Accesorios}/{repuestoId}", Datos("repuesto", "Pantalla OLED")),
            await recepcion.PostAsJsonAsync($"{Accesorios}/{repuestoId}/estado", new CambiarEstadoProductoRequest("publicado")),
            await recepcion.PostAsJsonAsync($"{Accesorios}/{repuestoId}/variantes", new AgregarVarianteRequest("Incell", Precio: 1m)),
            await recepcion.PutAsJsonAsync(
                $"{Accesorios}/{repuestoId}/variantes/{varianteId}", new ActualizarVarianteRequest("Única", Precio: 2m)),
            await recepcion.PostAsJsonAsync(
                $"{Accesorios}/{repuestoId}/variantes/{varianteId}/movimientos", new RegistrarMovimientoRequest("ingreso", 1)),
            await SubirFotoAsync(recepcion, repuestoId),
            await recepcion.GetAsync($"{Accesorios}/{repuestoId}"),
            await recepcion.GetAsync($"{Accesorios}/{repuestoId}/fotos"),
            await recepcion.GetAsync($"{Accesorios}/{repuestoId}/variantes/{varianteId}/movimientos"),
        };
        foreach (var respuesta in respuestas)
        {
            Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
            Assert.Equal("sin_permiso_repuestos", await AyudasCompras.CodigoAsync(respuesta));
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await recepcion.GetAsync(Repuestos)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await recepcion.PutAsJsonAsync($"{Accesorios}/{fundaId}", Datos("funda", "Funda lila"))).StatusCode);

        // Gestor de repuestos (repuestos.ver y repuestos.gestionar, sin accesorios.*): todo sobre el repuesto.
        var creado = await gestor.PostAsJsonAsync(Accesorios, Datos("repuesto", "Flex de carga"));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var flexId = (await creado.Content.ReadFromJsonAsync<ProductoDto>())!.Id;
        Assert.Equal(HttpStatusCode.OK, (await gestor.PutAsJsonAsync($"{Accesorios}/{repuestoId}", Datos("repuesto", "Pantalla OLED"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestor.PostAsJsonAsync(
            $"{Accesorios}/{flexId}/variantes", new AgregarVarianteRequest("Original", Precio: 5_000m, StockInicial: 2))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await gestor.PostAsJsonAsync(
            $"{Accesorios}/{repuestoId}/variantes/{varianteId}/movimientos",
            new RegistrarMovimientoRequest("ajuste_negativo", 1, "Se rompió al instalar"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SubirFotoAsync(gestor, repuestoId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestor.PostAsJsonAsync(
            $"{Accesorios}/{repuestoId}/estado", new CambiarEstadoProductoRequest("publicado"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestor.GetAsync($"{Repuestos}/{repuestoId}")).StatusCode);

        // …pero no ve ni carga costos de repuestos (sin repuestos.ver_costos) y no toca accesorios.
        var conCosto = await gestor.PostAsJsonAsync(
            $"{Accesorios}/{flexId}/variantes", new AgregarVarianteRequest("Genérico", Precio: 1m, Costo: 1m));
        Assert.Equal(HttpStatusCode.Forbidden, conCosto.StatusCode);
        Assert.Equal("sin_permiso_costos", await AyudasCompras.CodigoAsync(conCosto));
        var sobreFunda = await gestor.PutAsJsonAsync($"{Accesorios}/{fundaId}", Datos("funda", "Funda roja"));
        Assert.Equal(HttpStatusCode.Forbidden, sobreFunda.StatusCode);
        Assert.Equal("sin_permiso_accesorios", await AyudasCompras.CodigoAsync(sobreFunda));
        Assert.Equal("sin_permiso_accesorios", await AyudasCompras.CodigoAsync(await gestor.PostAsJsonAsync(
            $"{Accesorios}/{fundaId}/variantes/{fundaVariante}/movimientos", new RegistrarMovimientoRequest("ingreso", 1))));
        Assert.Equal("sin_permiso_accesorios", await AyudasCompras.CodigoAsync(
            await gestor.PostAsJsonAsync(Accesorios, Datos("funda", "Funda nueva"))));
        Assert.Equal(HttpStatusCode.Forbidden, (await gestor.GetAsync(Accesorios)).StatusCode);

        var stock = await AyudasCompras.StockAsync(api, varianteId);
        Assert.Equal((4, 4), (stock.Stock, stock.SumaMovimientos));
    }

    [Fact]
    public async Task Un_producto_no_cambia_entre_repuesto_y_accesorio()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (repuestoId, _) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto");
        var (fundaId, _) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda");

        // Un repuesto publicado sin foto no puede pasar a ser un accesorio visible en la tienda.
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync(
            $"{Accesorios}/{repuestoId}/estado", new CambiarEstadoProductoRequest("publicado"))).StatusCode);
        var aFunda = await admin.PutAsJsonAsync($"{Accesorios}/{repuestoId}", Datos("funda", "Pantalla iPhone 13"));
        Assert.Equal(HttpStatusCode.Conflict, aFunda.StatusCode);
        Assert.Equal("cambio_de_tipo_no_permitido", await AyudasCompras.CodigoAsync(aFunda));
        var aRepuesto = await admin.PutAsJsonAsync($"{Accesorios}/{fundaId}", Datos("repuesto", "Funda"));
        Assert.Equal("cambio_de_tipo_no_permitido", await AyudasCompras.CodigoAsync(aRepuesto));

        // Entre tipos de accesorio sí se puede.
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Accesorios}/{fundaId}", Datos("vidrio", "Vidrio"))).StatusCode);
        Assert.Equal("repuesto", (await admin.GetFromJsonAsync<ProductoDto>($"{Repuestos}/{repuestoId}"))!.Tipo);
        Assert.Empty((await api.Cliente().GetFromJsonAsync<JsonElement>("/api/v1/publico/accesorios")).EnumerateArray());
    }

    [Fact]
    public async Task El_tecnico_consulta_repuestos_sin_costos_y_no_los_mueve()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var consultaConCostos = await AyudasCompras.UsuarioConPermisosAsync(
            api, "costos@x.com", Permisos.RepuestosVer, Permisos.RepuestosVerCostos);
        var (repuestoId, varianteId) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", costo: 40_000m);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(
            $"{Accesorios}/{repuestoId}/variantes/{varianteId}/movimientos",
            new RegistrarMovimientoRequest("ingreso", 3, CostoUnitario: 41_000m))).StatusCode);
        var (fundaId, _) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", costo: 100m);

        var listado = await tecnico.GetFromJsonAsync<PagedResult<ProductoResumenDto>>(Repuestos);
        Assert.Equal(3, Assert.Single(listado!.Items).StockTotal);
        var ficha = await tecnico.GetFromJsonAsync<ProductoDto>($"{Repuestos}/{repuestoId}");
        Assert.Null(ficha!.Variantes.Single().Costo);
        Assert.Equal(3, ficha.Variantes.Single().StockActual);
        var movimientos = await tecnico.GetFromJsonAsync<PagedResult<MovimientoDto>>(
            $"{Repuestos}/{repuestoId}/variantes/{varianteId}/movimientos");
        Assert.Null(Assert.Single(movimientos!.Items).CostoUnitario);
        Assert.Null((await tecnico.GetFromJsonAsync<ProductoDto>($"{Accesorios}/{repuestoId}"))!.Variantes.Single().Costo);

        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.PostAsJsonAsync(
            $"{Accesorios}/{repuestoId}/variantes/{varianteId}/movimientos", new RegistrarMovimientoRequest("ingreso", 1))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.PutAsJsonAsync(
            $"{Accesorios}/{repuestoId}", Datos("repuesto", "Otra"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tecnico.GetAsync($"{Repuestos}/{fundaId}")).StatusCode);

        // Con repuestos.ver_costos sí ve el costo del repuesto (y accesorios.ver_costos no cuenta para repuestos).
        var conCostos = await consultaConCostos.GetFromJsonAsync<ProductoDto>($"{Repuestos}/{repuestoId}");
        Assert.Equal(40_000m, conCostos!.Variantes.Single().Costo);
        var movimientosConCosto = await consultaConCostos.GetFromJsonAsync<PagedResult<MovimientoDto>>(
            $"{Repuestos}/{repuestoId}/variantes/{varianteId}/movimientos");
        Assert.Equal(41_000m, movimientosConCosto!.Items.Single().CostoUnitario);
        var soloAccesorios = await AyudasCompras.UsuarioConPermisosAsync(
            api, "accesorios@x.com", Permisos.AccesoriosVer, Permisos.AccesoriosVerCostos, Permisos.RepuestosVer);
        Assert.Null((await soloAccesorios.GetFromJsonAsync<ProductoDto>($"{Repuestos}/{repuestoId}"))!.Variantes.Single().Costo);
        Assert.Equal(100m, (await soloAccesorios.GetFromJsonAsync<ProductoDto>($"{Accesorios}/{fundaId}"))!.Variantes.Single().Costo);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(Repuestos)).StatusCode);
    }

    [Fact]
    public async Task El_stock_bajo_de_un_repuesto_avisa_a_quienes_gestionan_repuestos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var (repuestoId, varianteId) = await AyudasCompras.ProductoConVarianteAsync(
            admin, "Pantalla iPhone 13", "repuesto", stockInicial: 3, stockMinimo: 1);

        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(
            $"{Accesorios}/{repuestoId}/variantes/{varianteId}/movimientos",
            new RegistrarMovimientoRequest("ajuste_negativo", 2, "Usado en reparación"))).StatusCode);

        async Task<int> AvisosAsync(HttpClient http) =>
            (await http.GetFromJsonAsync<JsonElement>("/api/v1/notificaciones?page=1")).GetProperty("items")
                .EnumerateArray().Count(n => n.GetProperty("tipo").GetString() == TiposDeNotificacion.StockBajo);

        Assert.Equal(1, await AvisosAsync(admin));
        Assert.Equal(0, await AvisosAsync(recepcion));
        var aviso = await AyudasCompras.EnLaBaseAsync(api, db => db.Notificaciones.FirstAsync(n => n.Tipo == TiposDeNotificacion.StockBajo));
        Assert.Equal($"/repuestos/{repuestoId}", aviso.Enlace);
    }
}
