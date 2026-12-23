using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Pago por transferencia contra PostgreSQL real (requiere la migración <c>PagoPorTransferencia</c>): los datos bancarios
/// del local, que solo configuran Administrador y Admin2, las formas de pago que ve el cliente, y el comprobante que sube:
/// privado, reconocido por su contenido y sin carreras con otra subida ni con el vigilante de vencidos. En el panel, el
/// local lo confirma o lo rechaza, registra pagos y devoluciones, y entrega o cancela según el pago, también sin carreras.
/// </summary>
public class PagoPorTransferenciaEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string RutaDatos = "/api/v1/tienda/datos-para-transferir";
    private const string RutaOpciones = "/api/v1/mi-cuenta/opciones-de-pago";
    private const string RutaCuenta = "/api/v1/mi-cuenta";
    private const string RutaPedidos = "/api/v1/mi-cuenta/pedidos";
    private const string RutaPanel = "/api/v1/pedidos";
    private const string RutaAccesorios = "/api/v1/accesorios";

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 1, 2, 3, 4, 5, 6];
    private static readonly byte[] Webp = [.. "RIFF"u8, 4, 0, 0, 0, .. "WEBP"u8, 1, 2];
    private static readonly byte[] Heic = [0, 0, 0, 0x18, .. "ftypheic"u8, 0, 0, 0, 0];
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7\ncomprobante");

    private static readonly DatosParaTransferirRequest Validos =
        new("punto.ios", "285 0590 9400 9041 8135 201", "Punto iOS SRL", "Macro", "20-12345678-6");

    private static readonly DatosParaTransferirRequest Vacios = new(null, null, null, null, null);

    /// <summary>Límites altos: todas las solicitudes de la prueba salen de la misma "IP".</summary>
    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["CatalogoPublico:FotosPorMinutoPorIp"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
        ["Pedidos:PedidosPorMinutoPorIp"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    /// <summary>Cuenta de cliente (como al ingresar: GET /sesion).</summary>
    private static async Task<HttpClient> ClienteAsync(TestApi api)
    {
        var http = api.Cliente(TestApi.CrearToken("uid-ana", "uid-ana@x.com"));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        return http;
    }

    [Fact]
    public async Task Solo_administrador_y_admin2_configuran_los_datos()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));

        foreach (var permitido in new[] { admin, admin2 })
        {
            var guardado = await permitido.PutAsJsonAsync(RutaDatos, Validos);
            Assert.Equal(HttpStatusCode.OK, guardado.StatusCode);
            var esperado = new DatosParaTransferirDto(
                "punto.ios", "2850590940090418135201", "Punto iOS SRL", "Macro", "20123456786");
            Assert.Equal(esperado, await guardado.Content.ReadFromJsonAsync<DatosParaTransferirDto>());
            Assert.Equal(esperado, await permitido.GetFromJsonAsync<DatosParaTransferirDto>(RutaDatos));
        }

        var invalido = await admin.PutAsJsonAsync(RutaDatos, Validos with { Cbu = "2850590940090418135202" });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        var problema = await invalido.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("datos_para_transferir_invalidos", problema.GetProperty("codigo").GetString());
        Assert.Equal(["cbu"], problema.GetProperty("campos").EnumerateArray().Select(c => c.GetString()));

        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        foreach (var prohibido in new[] { gestion, recepcion, await ClienteAsync(api) })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await prohibido.GetAsync(RutaDatos)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await prohibido.PutAsJsonAsync(RutaDatos, Vacios)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(RutaDatos)).StatusCode);
        Assert.Equal("punto.ios", (await admin.GetFromJsonAsync<DatosParaTransferirDto>(RutaDatos))!.Alias);
    }

    [Fact]
    public async Task Las_opciones_de_pago_del_cliente_siguen_a_los_datos_del_local()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var cliente = await ClienteAsync(api);

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(RutaDatos, Vacios)).StatusCode);
        var sinDatos = await cliente.GetFromJsonAsync<JsonElement>(RutaOpciones);
        Assert.False(sinDatos.GetProperty("transferenciaDisponible").GetBoolean());
        Assert.Equal(12, sinDatos.GetProperty("horasDeReserva").GetInt32());

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(RutaDatos, Validos)).StatusCode);
        Assert.Equal(new OpcionesDePagoDto(true, 12), await cliente.GetFromJsonAsync<OpcionesDePagoDto>(RutaOpciones));

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(RutaDatos, Vacios)).StatusCode);
        Assert.Equal(new OpcionesDePagoDto(false, 12), await cliente.GetFromJsonAsync<OpcionesDePagoDto>(RutaOpciones));

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(RutaOpciones)).StatusCode);
    }

    /// <summary>API con los datos bancarios cargados y un accesorio de $25.000 con 5 en stock.</summary>
    private async Task<(TestApi Api, Guid VarianteId)> CrearTiendaAsync()
    {
        var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(RutaDatos, Validos)).StatusCode);

        var creado = await admin.PostAsJsonAsync(RutaAccesorios, new ProductoRequest("funda", "Funda MagSafe", "Apple", null, []));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var producto = (await creado.Content.ReadFromJsonAsync<ProductoDto>())!;
        var conVariante = await admin.PostAsJsonAsync(
            $"{RutaAccesorios}/{producto.Id}/variantes", new AgregarVarianteRequest("Negro", null, 25_000m, null, 0, 5));
        Assert.Equal(HttpStatusCode.OK, conVariante.StatusCode);
        var varianteId = (await conVariante.Content.ReadFromJsonAsync<ProductoDto>())!.Variantes.Single().Id;
        using var foto = Formulario(Jpeg, "funda.jpg", "image/jpeg", "foto");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{RutaAccesorios}/{producto.Id}/fotos", foto)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{RutaAccesorios}/{producto.Id}/estado", new CambiarEstadoProductoRequest("publicado"))).StatusCode);
        return (api, varianteId);
    }

    private static async Task<HttpClient> ClienteConPerfilAsync(TestApi api, string uid = "uid-ana")
    {
        var http = api.Cliente(TestApi.CrearToken(uid, $"{uid}@x.com"));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        var perfil = await http.PutAsJsonAsync(
            $"{RutaCuenta}/perfil", new PerfilRequest("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe"));
        Assert.Equal(HttpStatusCode.OK, perfil.StatusCode);
        return http;
    }

    private static async Task<HttpResponseMessage> PedirAsync(HttpClient http, Guid varianteId, string? formaDePago)
    {
        var carrito = await http.PutAsJsonAsync(
            $"{RutaCuenta}/carrito", new CarritoRequest([new ItemDeCarritoRequest(varianteId, 1)]));
        Assert.Equal(HttpStatusCode.OK, carrito.StatusCode);
        return await http.PostAsJsonAsync(RutaPedidos, new CrearPedidoRequest("retiro", null, null, 25_000m, formaDePago));
    }

    private static async Task<PedidoDto> PedidoAsync(HttpClient http, Guid varianteId, string? formaDePago = "transferencia")
    {
        var respuesta = await PedirAsync(http, varianteId, formaDePago);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<PedidoDto>())!;
    }

    private static MultipartFormDataContent Formulario(byte[] bytes, string nombre, string tipoDeclarado, string campo = "archivo")
    {
        var archivo = new ByteArrayContent(bytes);
        archivo.Headers.ContentType = new MediaTypeHeaderValue(tipoDeclarado);
        return new MultipartFormDataContent { { archivo, campo, nombre } };
    }

    private static async Task<HttpResponseMessage> SubirAsync(
        HttpClient http, Guid pedidoId, byte[] bytes, string nombre = "comprobante.png", string tipoDeclarado = "image/png")
    {
        using var formulario = Formulario(bytes, nombre, tipoDeclarado);
        return await http.PostAsync($"{RutaPedidos}/{pedidoId}/comprobante", formulario);
    }

    [Fact]
    public async Task Si_la_base_falla_el_comprobante_no_queda_guardado()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);
        var pedido = await PedidoAsync(cliente, varianteId);
        await AyudasArchivos.RomperAsync(api, AccionesAuditadas.PagoInformado);

        await AyudasArchivos.FallaSinDejarArchivosAsync(api, () => SubirAsync(cliente, pedido.Id, Png));
    }

    private static async Task AssertProblemaAsync(HttpResponseMessage respuesta, HttpStatusCode estado, string codigo)
    {
        Assert.Equal((estado, codigo), (respuesta.StatusCode, await CodigoAsync(respuesta)));
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static async Task<T> EnLaBaseAsync<T>(TestApi api, Func<PuntoIosDbContext, Task<T>> consulta)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>());
    }

    private static Task<PedidoDeTienda> PedidoEnLaBaseAsync(TestApi api, Guid id) =>
        EnLaBaseAsync(api, db => db.PedidosTienda.AsNoTracking().SingleAsync(p => p.Id == id));

    /// <summary>Los comprobantes que quedaron en el almacén en disco de la prueba.</summary>
    private static string[] ArchivosDelPedido(TestApi api, Guid pedidoId)
    {
        var raiz = api.Servicios.GetRequiredService<IConfiguration>()["Archivos:Carpeta"]!;
        var carpeta = Path.Combine(raiz, "pedidos", pedidoId.ToString(), "comprobantes");
        return Directory.Exists(carpeta) ? Directory.GetFiles(carpeta) : [];
    }

    /// <summary>Corre el vigilante de vencidos como si ya hubieran pasado las horas indicadas.</summary>
    private static async Task<int> VencerAsync(TestApi api, double horas)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await new VencerPedidosHandler(
            scope.ServiceProvider.GetRequiredService<IPedidoRepositorio>(),
            scope.ServiceProvider.GetRequiredService<IAuditoriaRepositorio>(),
            new RelojAdelantado(TimeSpan.FromHours(horas))).HandleAsync(CancellationToken.None);
    }

    private sealed class RelojAdelantado(TimeSpan adelanto) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + adelanto;
    }

    [Fact]
    public async Task Flujo_cliente_transferencia_comprobante_y_vista()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);

        var creado = await PedirAsync(cliente, varianteId, "transferencia");
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var json = await creado.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2850590940090418135201", json.GetProperty("datosParaTransferir").GetProperty("cbu").GetString());
        Assert.Equal("sin_pagar", json.GetProperty("estadoDePago").GetString());
        Assert.Equal("transferencia", json.GetProperty("formaDePago").GetString());
        Assert.Equal(
            TimeSpan.FromHours(12), json.GetProperty("venceEn").GetDateTimeOffset() - json.GetProperty("creadoEn").GetDateTimeOffset());
        var id = json.GetProperty("id").GetGuid();

        var subido = await SubirAsync(cliente, id, Png);
        Assert.Equal(HttpStatusCode.OK, subido.StatusCode);
        var pedido = (await subido.Content.ReadFromJsonAsync<PedidoDto>())!;
        Assert.Equal("informado", pedido.EstadoDePago);
        Assert.Null(pedido.DatosParaTransferir);
        var comprobante = Assert.Single(pedido.Comprobantes);

        var visto = await cliente.GetAsync($"{RutaPedidos}/{id}/comprobantes/{comprobante.Id}");
        Assert.Equal(HttpStatusCode.OK, visto.StatusCode);
        Assert.Equal("image/png", visto.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await visto.Content.ReadAsByteArrayAsync());

        var resumen = Assert.Single((await cliente.GetFromJsonAsync<PagedResult<PedidoResumenDto>>(RutaPedidos))!.Items);
        Assert.Equal(("transferencia", "informado"), (resumen.FormaDePago, resumen.EstadoDePago));
        var ficha = (await api.ClienteAdministrador().GetFromJsonAsync<PedidoPanelDto>($"/api/v1/pedidos/{id}"))!;
        Assert.Equal(("informado", comprobante.Id), (ficha.EstadoDePago, Assert.Single(ficha.Comprobantes).Id));
        var aviso = await EnLaBaseAsync(api, db => db.Notificaciones.SingleAsync(n => n.Tipo == TiposDeNotificacion.PagoInformado));
        Assert.Equal($"/pedidos/{id}", aviso.Enlace);
    }

    [Fact]
    public async Task El_comprobante_es_privado_y_uno_ajeno_responde_igual_que_uno_inexistente()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);
        var otro = await ClienteConPerfilAsync(api, "uid-beto");
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        var subido = await SubirAsync(cliente, id, Png);
        var comprobanteId = (await subido.Content.ReadFromJsonAsync<PedidoDto>())!.Comprobantes.Single().Id;
        var ruta = $"{RutaPedidos}/{id}/comprobantes/{comprobanteId}";

        async Task<string> CuerpoDel404Async(HttpClient http, string url)
        {
            var respuesta = await http.GetAsync(url);
            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
            var problema = await respuesta.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>();
            problema!.Remove("traceId"); // cambia en cada solicitud
            return JsonSerializer.Serialize(problema);
        }

        var ajeno = await CuerpoDel404Async(otro, ruta);
        Assert.Contains("\"comprobante_inexistente\"", ajeno, StringComparison.Ordinal);
        Assert.Equal(await CuerpoDel404Async(cliente, $"{RutaPedidos}/{id}/comprobantes/{Guid.NewGuid()}"), ajeno);
        Assert.Equal(await CuerpoDel404Async(otro, $"{RutaPedidos}/{Guid.NewGuid()}/comprobantes/{comprobanteId}"), ajeno);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(ruta)).StatusCode);

        await AssertProblemaAsync(await SubirAsync(otro, id, Png), HttpStatusCode.NotFound, "pedido_inexistente");
        Assert.Single(ArchivosDelPedido(api, id));
    }

    [Fact]
    public async Task El_tipo_sale_del_contenido_y_el_archivo_viaja_con_nosniff_y_cache_privada()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;

        await AssertProblemaAsync(
            await SubirAsync(cliente, id, "<script>alert(1)</script>"u8.ToArray(), "comprobante.pdf", "application/pdf"),
            HttpStatusCode.BadRequest,
            "comprobante_invalido");
        await AssertProblemaAsync(await SubirAsync(cliente, id, Heic), HttpStatusCode.BadRequest, "comprobante_invalido");
        await AssertProblemaAsync(await SubirAsync(cliente, id, []), HttpStatusCode.BadRequest, "comprobante_invalido");
        using (var otroCampo = Formulario(Png, "a.png", "image/png", "foto"))
        {
            await AssertProblemaAsync(
                await cliente.PostAsync($"{RutaPedidos}/{id}/comprobante", otroCampo), HttpStatusCode.BadRequest, "comprobante_invalido");
        }

        var grande = new byte[(10 * 1024 * 1024) + 1];
        Pdf.CopyTo(grande, 0);
        await AssertProblemaAsync(await SubirAsync(cliente, id, grande), HttpStatusCode.BadRequest, "comprobante_muy_grande");
        Assert.Empty(ArchivosDelPedido(api, id));

        foreach (var (bytes, tipo, extension) in new[]
        {
            (Pdf, "application/pdf", ".pdf"), (Jpeg, "image/jpeg", ".jpg"), (Webp, "image/webp", ".webp"),
        })
        {
            // El nombre y el tipo declarado mienten a propósito.
            var subido = await SubirAsync(cliente, id, bytes, "../../pagina.html", "text/html");
            Assert.Equal(HttpStatusCode.OK, subido.StatusCode);
            var comprobante = (await subido.Content.ReadFromJsonAsync<PedidoDto>())!.Comprobantes[^1];
            Assert.Equal(tipo, comprobante.TipoContenido);
            Assert.Contains(ArchivosDelPedido(api, id), a => Path.GetFileName(a) == $"{comprobante.Id}{extension}");

            var visto = await cliente.GetAsync($"{RutaPedidos}/{id}/comprobantes/{comprobante.Id}");
            Assert.Equal(tipo, visto.Content.Headers.ContentType!.MediaType);
            Assert.Equal("nosniff", Assert.Single(visto.Headers.GetValues("X-Content-Type-Options")));
            Assert.True(visto.Headers.CacheControl!.Private);
            Assert.False(visto.Headers.CacheControl.Public);
            Assert.Equal(TimeSpan.FromHours(1), visto.Headers.CacheControl.MaxAge);
            Assert.Equal(bytes, await visto.Content.ReadAsByteArrayAsync());

            await EnLaBaseAsync(api, async db =>
            {
                (await db.PedidosTienda.SingleAsync(p => p.Id == id)).RechazarComprobante("No se lee", null, DateTimeOffset.UtcNow);
                return await db.SaveChangesAsync();
            });
        }
    }

    [Fact]
    public async Task Un_pedido_por_whatsapp_pasa_a_transferencia_al_subir_el_comprobante()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);
        var pedido = await PedidoAsync(cliente, varianteId, formaDePago: null);
        Assert.Equal("whatsapp", pedido.FormaDePago);

        var subido = await SubirAsync(cliente, pedido.Id, Pdf, "comprobante.pdf", "application/pdf");

        Assert.Equal(HttpStatusCode.OK, subido.StatusCode);
        Assert.Equal("transferencia", (await subido.Content.ReadFromJsonAsync<PedidoDto>())!.FormaDePago);
    }

    [Fact]
    public async Task Crear_con_una_forma_de_pago_desconocida_o_sin_datos_del_local_no_crea_el_pedido()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);

        await AssertProblemaAsync(
            await PedirAsync(cliente, varianteId, "mercado_pago"), HttpStatusCode.BadRequest, "forma_de_pago_invalida");
        Assert.Equal(HttpStatusCode.OK, (await api.ClienteAdministrador().PutAsJsonAsync(RutaDatos, Vacios)).StatusCode);
        await AssertProblemaAsync(
            await PedirAsync(cliente, varianteId, "transferencia"), HttpStatusCode.Conflict, "transferencia_no_disponible");
        Assert.False(await EnLaBaseAsync(api, db => db.PedidosTienda.AnyAsync()));

        var porWhatsapp = await PedidoAsync(cliente, varianteId, "whatsapp");
        Assert.Null(porWhatsapp.DatosParaTransferir);
        await AssertProblemaAsync(
            await SubirAsync(cliente, porWhatsapp.Id, Png), HttpStatusCode.Conflict, "transferencia_no_disponible");
    }

    [Fact]
    public async Task Cancelar_con_pago_informado_responde_409_pago_en_curso()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        Assert.Equal(HttpStatusCode.OK, (await SubirAsync(cliente, id, Png)).StatusCode);

        var cancelado = await cliente.PostAsJsonAsync($"{RutaPedidos}/{id}/cancelar", new CancelarPedidoRequest());

        await AssertProblemaAsync(cancelado, HttpStatusCode.Conflict, "pago_en_curso");
        Assert.Equal(EstadosDePedido.Pendiente, (await PedidoEnLaBaseAsync(api, id)).Estado);
        Assert.Equal(1, await EnLaBaseAsync(api, db => db.VariantesProducto.Select(v => v.StockReservado).SingleAsync()));
    }

    [Fact]
    public async Task Un_pedido_con_comprobantes_null_en_la_base_se_lee_y_recibe_su_primer_comprobante()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId, formaDePago: null)).Id;
        Assert.Equal(1, await EnLaBaseAsync(
            api, db => db.Database.ExecuteSqlAsync($"UPDATE pedidos_tienda SET comprobantes = NULL WHERE id = {id}")));

        var leido = (await cliente.GetFromJsonAsync<PedidoDto>($"{RutaPedidos}/{id}"))!;
        Assert.Empty(leido.Comprobantes);
        Assert.NotNull(leido.DatosParaTransferir);
        Assert.Single((await cliente.GetFromJsonAsync<PagedResult<PedidoResumenDto>>(RutaPedidos))!.Items);
        Assert.Empty((await api.ClienteAdministrador().GetFromJsonAsync<PedidoPanelDto>($"/api/v1/pedidos/{id}"))!.Comprobantes);

        var subido = await SubirAsync(cliente, id, Pdf);

        Assert.Equal(HttpStatusCode.OK, subido.StatusCode);
        var comprobanteId = Assert.Single((await subido.Content.ReadFromJsonAsync<PedidoDto>())!.Comprobantes).Id;
        Assert.Equal(comprobanteId, Assert.Single((await PedidoEnLaBaseAsync(api, id)).Comprobantes).Id);
        Assert.Equal(
            HttpStatusCode.OK, (await cliente.GetAsync($"{RutaPedidos}/{id}/comprobantes/{comprobanteId}")).StatusCode);
    }

    [Fact]
    public async Task Con_la_reserva_vencida_responde_pedido_vencido_y_el_vigilante_lo_cancela_igual()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        var recienVencido = DateTimeOffset.UtcNow.AddSeconds(-1);
        await EnLaBaseAsync(
            api, db => db.Database.ExecuteSqlAsync($"UPDATE pedidos_tienda SET vence_en = {recienVencido} WHERE id = {id}"));

        await AssertProblemaAsync(await SubirAsync(cliente, id, Png), HttpStatusCode.Conflict, "pedido_vencido");

        Assert.Empty(ArchivosDelPedido(api, id));
        Assert.Equal(1, await VencerAsync(api, horas: 0));
        var pedido = await PedidoEnLaBaseAsync(api, id);
        Assert.Equal((EstadosDePedido.Cancelado, EstadosDePago.SinPagar), (pedido.Estado, pedido.EstadoDePago));
        await AssertProblemaAsync(await SubirAsync(cliente, id, Png), HttpStatusCode.Conflict, "pago_no_admite_comprobante");
    }

    [Fact]
    public async Task Dos_subidas_simultaneas_dejan_un_solo_comprobante()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;

        Task<HttpResponseMessage>[] subidas = [];
        await ConElPedidoBloqueadoAsync(api, id, async esperarBloqueadas =>
        {
            subidas = [SubirAsync(cliente, id, Png), SubirAsync(cliente, id, Pdf)];
            await esperarBloqueadas(2);
        });
        var respuestas = await Task.WhenAll(subidas);

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
        await AssertProblemaAsync(
            respuestas.Single(r => r.StatusCode != HttpStatusCode.OK), HttpStatusCode.Conflict, "pago_no_admite_comprobante");
        Assert.Single((await PedidoEnLaBaseAsync(api, id)).Comprobantes);
        Assert.Single(ArchivosDelPedido(api, id));
        Assert.Equal(1, await EnLaBaseAsync(api, db => db.Notificaciones.CountAsync(n => n.Tipo == TiposDeNotificacion.PagoInformado)));
    }

    /// <summary>
    /// La subida (dentro del plazo) y el vigilante (con el reloj ya pasado del plazo) esperan el mismo pedido bloqueado y
    /// entran en los dos órdenes: gana la primera y la otra se da cuenta. Nunca queda cancelado e informado a la vez.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Una_subida_a_la_vez_que_el_vigilante_nunca_deja_un_pedido_cancelado_e_informado(bool primeroLaSubida)
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;

        Task<HttpResponseMessage>? subida = null;
        Task<int>? vigilante = null;
        await ConElPedidoBloqueadoAsync(api, id, async esperarBloqueadas =>
        {
            for (var turno = 1; turno <= 2; turno++)
            {
                if ((turno == 1) == primeroLaSubida)
                {
                    subida = SubirAsync(cliente, id, Png);
                }
                else
                {
                    vigilante = VencerAsync(api, horas: 13);
                }

                await esperarBloqueadas(turno);
            }
        });
        var respuesta = await subida!;
        var vencidos = await vigilante!;

        var pedido = await PedidoEnLaBaseAsync(api, id);
        var reservado = await EnLaBaseAsync(api, db => db.VariantesProducto.Select(v => v.StockReservado).SingleAsync());
        if (primeroLaSubida)
        {
            Assert.Equal((HttpStatusCode.OK, 0), (respuesta.StatusCode, vencidos));
            Assert.Equal(
                (EstadosDePedido.Pendiente, EstadosDePago.Informado, 1), (pedido.Estado, pedido.EstadoDePago, reservado));
            Assert.Single(ArchivosDelPedido(api, id));
        }
        else
        {
            await AssertProblemaAsync(respuesta, HttpStatusCode.Conflict, "pago_no_admite_comprobante");
            Assert.Equal(1, vencidos);
            Assert.Equal(
                (EstadosDePedido.Cancelado, EstadosDePago.SinPagar, 0), (pedido.Estado, pedido.EstadoDePago, reservado));
            Assert.Empty(ArchivosDelPedido(api, id));
        }
    }

    private static Task<HttpResponseMessage> ConfirmarAsync(HttpClient http, Guid id, Guid comprobanteId) =>
        http.PostAsJsonAsync($"{RutaPanel}/{id}/pago/confirmar", new { comprobanteId });

    private static Task<HttpResponseMessage> RechazarAsync(
        HttpClient http, Guid id, Guid comprobanteId, string? motivo = "No se lee el monto") =>
        http.PostAsJsonAsync(
            $"{RutaPanel}/{id}/pago/rechazar", new { comprobanteId, motivo });

    /// <summary>Sube un comprobante y devuelve su id, el que después revisa el local.</summary>
    private static async Task<Guid> ComprobanteSubidoAsync(HttpClient http, Guid pedidoId, byte[] bytes)
    {
        var subido = await SubirAsync(http, pedidoId, bytes);
        Assert.Equal(HttpStatusCode.OK, subido.StatusCode);
        return (await subido.Content.ReadFromJsonAsync<PedidoDto>())!.Comprobantes[^1].Id;
    }

    private static Task<HttpResponseMessage> RegistrarAsync(HttpClient http, Guid id, string? medio = "efectivo") =>
        http.PostAsJsonAsync($"{RutaPanel}/{id}/pago/registrar", new RegistrarPagoRequest(medio));

    private static Task<HttpResponseMessage> DevolverAsync(HttpClient http, Guid id) =>
        http.PostAsync($"{RutaPanel}/{id}/pago/devolucion", null);

    private static Task<HttpResponseMessage> EntregarAsync(HttpClient http, Guid id, string metodo = "transferencia_bancaria") =>
        http.PostAsJsonAsync($"{RutaPanel}/{id}/estado", new CambiarEstadoPedidoRequest("entregado", null, 25_000m, metodo));

    private static Task<HttpResponseMessage> CancelarDesdeElPanelAsync(HttpClient http, Guid id) =>
        http.PostAsJsonAsync($"{RutaPanel}/{id}/estado", new CambiarEstadoPedidoRequest("cancelado", "No hay más stock"));

    private static async Task<PedidoPanelDto> FichaAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<PedidoPanelDto>())!;
    }

    private static async Task<IEnumerable<Guid>> ListarEnElPanelAsync(HttpClient http, string consulta) =>
        (await http.GetFromJsonAsync<PagedResult<PedidoPanelResumenDto>>($"{RutaPanel}?{consulta}"))!.Items.Select(p => p.Id);

    private static Task<List<MovimientoDeDinero>> CobrosAsync(TestApi api, Guid pedidoId) =>
        EnLaBaseAsync(api, db => db.MovimientosDeDinero.AsNoTracking().Where(m => m.OrigenId == pedidoId).ToListAsync());

    private static Task<int> AuditadosAsync(TestApi api, Guid pedidoId, string accion) =>
        EnLaBaseAsync(api, db => db.Auditoria.CountAsync(r => r.EntidadId == pedidoId && r.Accion == accion));

    [Fact]
    public async Task Flujo_panel_confirma_rechaza_y_devuelve()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var admin = api.ClienteAdministrador();
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        var venceEn = (await PedidoEnLaBaseAsync(api, id)).VenceEn;
        await AssertProblemaAsync(await ConfirmarAsync(admin, id, Guid.NewGuid()), HttpStatusCode.Conflict, "pago_no_informado");
        await AssertProblemaAsync(await RechazarAsync(admin, id, Guid.NewGuid()), HttpStatusCode.Conflict, "pago_no_informado");
        var primero = await ComprobanteSubidoAsync(cliente, id, Png);

        Assert.Equal([id], await ListarEnElPanelAsync(admin, "pago=informado"));
        Assert.Empty(await ListarEnElPanelAsync(admin, "pago=pagado"));
        await AssertProblemaAsync(await admin.GetAsync($"{RutaPanel}?pago=x"), HttpStatusCode.BadRequest, "pago_invalido");
        await AssertProblemaAsync(await EntregarAsync(admin, id), HttpStatusCode.Conflict, "pago_por_revisar");
        await AssertProblemaAsync(await CancelarDesdeElPanelAsync(admin, id), HttpStatusCode.Conflict, "pago_por_revisar");
        await AssertProblemaAsync(await RegistrarAsync(admin, id), HttpStatusCode.Conflict, "pago_por_revisar");

        await AssertProblemaAsync(await RechazarAsync(admin, id, primero, " "), HttpStatusCode.BadRequest, "motivo_requerido");
        await AssertProblemaAsync(await RechazarAsync(admin, id, primero, "no"), HttpStatusCode.BadRequest, "motivo_invalido");
        Assert.Equal("rechazado", (await FichaAsync(await RechazarAsync(admin, id, primero))).EstadoDePago);
        var visto = (await cliente.GetFromJsonAsync<PedidoDto>($"{RutaPedidos}/{id}"))!;
        Assert.Equal(("rechazado", venceEn), (visto.EstadoDePago, visto.VenceEn));
        Assert.Equal("No se lee el monto", Assert.Single(visto.Comprobantes).MotivoRechazo);
        Assert.NotNull(visto.DatosParaTransferir);

        var segundo = await ComprobanteSubidoAsync(cliente, id, Pdf);
        var pagado = await FichaAsync(await ConfirmarAsync(admin, id, segundo));
        Assert.Equal(("pagado", "transferencia"), (pagado.EstadoDePago, pagado.MedioDePago));
        Assert.Equal(["rechazado", "aceptado"], pagado.Comprobantes.Select(c => c.Estado));
        Assert.Equal("uid-ana@x.com", pagado.Cliente.Email);
        await AssertProblemaAsync(await RegistrarAsync(admin, id), HttpStatusCode.Conflict, "pago_ya_registrado");
        await AssertProblemaAsync(await DevolverAsync(admin, id), HttpStatusCode.Conflict, "sin_devolucion_pendiente");

        var cancelado = await FichaAsync(await CancelarDesdeElPanelAsync(admin, id));
        Assert.Equal(("cancelado", "a_devolver"), (cancelado.Estado, cancelado.EstadoDePago));
        Assert.Equal([id], await ListarEnElPanelAsync(admin, "pago=a_devolver"));
        var devuelto = await FichaAsync(await DevolverAsync(admin, id));
        Assert.Equal("devuelto", devuelto.EstadoDePago);
        Assert.NotNull(devuelto.DevueltoEn);
        await AssertProblemaAsync(await DevolverAsync(admin, id), HttpStatusCode.Conflict, "sin_devolucion_pendiente");

        Assert.Empty(await CobrosAsync(api, id)); // nunca hubo ingreso: la devolución tampoco escribe
        Assert.Equal(0, await EnLaBaseAsync(api, db => db.VariantesProducto.Select(v => v.StockReservado).SingleAsync()));
        foreach (var accion in new[]
        {
            AccionesAuditadas.ComprobanteRechazado, AccionesAuditadas.PagoConfirmado, AccionesAuditadas.DevolucionRegistrada,
        })
        {
            Assert.Equal(1, await AuditadosAsync(api, id, accion));
        }
    }

    [Fact]
    public async Task Gestion_ve_y_maneja_pagos_y_tecnico_no()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        var subido = await SubirAsync(cliente, id, Png);
        var comprobanteId = (await subido.Content.ReadFromJsonAsync<PedidoDto>())!.Comprobantes.Single().Id;
        var ruta = $"{RutaPanel}/{id}/comprobantes/{comprobanteId}";

        // Ni el técnico ni el propio cliente entran por las rutas del panel.
        foreach (var prohibido in new[] { tecnico, cliente })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await prohibido.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await ConfirmarAsync(prohibido, id, comprobanteId)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await RechazarAsync(prohibido, id, comprobanteId)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await RegistrarAsync(prohibido, id)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await DevolverAsync(prohibido, id)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ConfirmarAsync(api.Cliente(), id, comprobanteId)).StatusCode);

        var visto = await gestion.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, visto.StatusCode);
        Assert.Equal("image/png", visto.Content.Headers.ContentType!.MediaType);
        Assert.Equal("nosniff", Assert.Single(visto.Headers.GetValues("X-Content-Type-Options")));
        Assert.True(visto.Headers.CacheControl!.Private);
        Assert.Equal(Png, await visto.Content.ReadAsByteArrayAsync());
        await AssertProblemaAsync(
            await gestion.GetAsync($"{RutaPanel}/{id}/comprobantes/{Guid.NewGuid()}"), HttpStatusCode.NotFound, "comprobante_inexistente");
        await AssertProblemaAsync(
            await gestion.GetAsync($"{RutaPanel}/{Guid.NewGuid()}/comprobantes/{comprobanteId}"),
            HttpStatusCode.NotFound,
            "comprobante_inexistente");
        await AssertProblemaAsync(await ConfirmarAsync(gestion, Guid.NewGuid(), comprobanteId), HttpStatusCode.NotFound, "pedido_inexistente");
        Assert.Equal("pagado", (await FichaAsync(await ConfirmarAsync(gestion, id, comprobanteId))).EstadoDePago);

        var otro = (await PedidoAsync(cliente, varianteId, formaDePago: null)).Id;
        await AssertProblemaAsync(await RegistrarAsync(gestion, otro, "cheque"), HttpStatusCode.BadRequest, "medio_invalido");
        var registrado = await FichaAsync(await RegistrarAsync(gestion, otro));
        Assert.Equal(("pagado", "efectivo"), (registrado.EstadoDePago, registrado.MedioDePago));
        var cancelado = (await PedidoAsync(cliente, varianteId)).Id;
        Assert.Equal(HttpStatusCode.OK, (await CancelarDesdeElPanelAsync(gestion, cancelado)).StatusCode);
        await AssertProblemaAsync(await RegistrarAsync(gestion, cancelado), HttpStatusCode.Conflict, "transicion_invalida");
    }

    /// <summary>
    /// Los pedidos entregados antes de esta función se cobraron al entregar, pero la migración los dejó <c>sin_pagar</c>: no
    /// son pedidos por cobrar. El dato guardado no cambia.
    /// </summary>
    [Fact]
    public async Task El_filtro_sin_pagar_lista_solo_lo_que_falta_cobrar()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var admin = api.ClienteAdministrador();
        var cliente = await ClienteConPerfilAsync(api);
        var entregadoAntes = (await PedidoAsync(cliente, varianteId, formaDePago: null)).Id;
        Assert.Equal(HttpStatusCode.OK, (await EntregarAsync(admin, entregadoAntes, "efectivo")).StatusCode);
        await EnLaBaseAsync(api, db => db.Database.ExecuteSqlAsync(
            $"UPDATE pedidos_tienda SET estado_de_pago = 'sin_pagar', medio_de_pago = NULL, pagado_en = NULL, pago_registrado_por_usuario_id = NULL WHERE id = {entregadoAntes}"));
        var cancelado = (await PedidoAsync(cliente, varianteId)).Id;
        Assert.Equal(HttpStatusCode.OK, (await CancelarDesdeElPanelAsync(admin, cancelado)).StatusCode);
        var preparado = (await PedidoAsync(cliente, varianteId)).Id;
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{RutaPanel}/{preparado}/estado", new CambiarEstadoPedidoRequest("preparado"))).StatusCode);
        var pendiente = (await PedidoAsync(cliente, varianteId)).Id;

        Assert.Equal([pendiente, preparado], await ListarEnElPanelAsync(admin, "pago=sin_pagar"));
        Assert.Equal([preparado], await ListarEnElPanelAsync(admin, "pago=sin_pagar&estado=preparado"));
        Assert.Empty(await ListarEnElPanelAsync(admin, "pago=sin_pagar&estado=entregado"));
        Assert.Equal([entregadoAntes], await ListarEnElPanelAsync(admin, "estado=entregado"));
        Assert.Equal(4, (await ListarEnElPanelAsync(admin, string.Empty)).Count());
        Assert.Equal(EstadosDePago.SinPagar, (await PedidoEnLaBaseAsync(api, entregadoAntes)).EstadoDePago);
    }

    [Fact]
    public async Task Entregar_un_pagado_anota_el_ingreso_una_sola_vez_con_el_metodo_elegido()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var admin = api.ClienteAdministrador();
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        var comprobanteId = await ComprobanteSubidoAsync(cliente, id, Png);
        Assert.Equal(HttpStatusCode.OK, (await ConfirmarAsync(admin, id, comprobanteId)).StatusCode);
        Assert.Empty(await CobrosAsync(api, id));

        // Dos empleados lo entregan a la vez.
        Task<HttpResponseMessage>[] entregas = [];
        await ConElPedidoBloqueadoAsync(api, id, async esperarBloqueadas =>
        {
            entregas = [EntregarAsync(admin, id), EntregarAsync(admin, id)];
            await esperarBloqueadas(2);
        });
        var respuestas = await Task.WhenAll(entregas);

        var entregado = await FichaAsync(Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(
            ("entregado", "pagado", "transferencia"), (entregado.Estado, entregado.EstadoDePago, entregado.MedioDePago));
        await AssertProblemaAsync(
            respuestas.Single(r => r.StatusCode != HttpStatusCode.OK), HttpStatusCode.Conflict, "transicion_invalida");
        var cobro = Assert.Single(await CobrosAsync(api, id));
        var cuentaId = await EnLaBaseAsync(api, db => db.CuentasMetodosDePago
            .Where(m => m.MetodoPago == "transferencia_bancaria").Select(m => m.CuentaId).SingleAsync());
        Assert.Equal(
            (TiposDeMovimientoDeDinero.Ingreso, 25_000m, OrigenesDeMovimientoDeDinero.PedidoWeb, cuentaId),
            (cobro.Tipo, cobro.Monto, cobro.Origen, cobro.CuentaId));
        Assert.Equal((4, 0), await EnLaBaseAsync(
            api, async db => await db.VariantesProducto.Select(v => new ValueTuple<int, int>(v.StockActual, v.StockReservado)).SingleAsync()));
    }

    /// <summary>
    /// Lanza las dos acciones con el pedido bloqueado, la segunda cuando la primera ya espera, y devuelve sus respuestas: la
    /// primera termina bien y la segunda ve lo que dejó.
    /// </summary>
    private static async Task<(HttpResponseMessage Primera, HttpResponseMessage Segunda)> ALaVezAsync(
        TestApi api, Guid pedidoId, Func<Task<HttpResponseMessage>> primera, Func<Task<HttpResponseMessage>> segunda)
    {
        Task<HttpResponseMessage>? una = null;
        Task<HttpResponseMessage>? otra = null;
        await ConElPedidoBloqueadoAsync(api, pedidoId, async esperarBloqueadas =>
        {
            una = primera();
            await esperarBloqueadas(1);
            otra = segunda();
            await esperarBloqueadas(2);
        });
        return (await una!, await otra!);
    }

    /// <summary>Dos empleados sobre el mismo comprobante: vale la primera acción y la segunda recibe su 409.</summary>
    [Theory]
    [InlineData("confirmar", "confirmar", "pago_no_informado", "pagado")]
    [InlineData("confirmar", "rechazar", "pago_no_informado", "pagado")]
    [InlineData("rechazar", "confirmar", "pago_no_informado", "rechazado")]
    [InlineData("rechazar", "rechazar", "pago_no_informado", "rechazado")]
    [InlineData("confirmar", "registrar", "pago_ya_registrado", "pagado")]
    public async Task Dos_empleados_a_la_vez_sobre_un_comprobante_la_segunda_accion_recibe_409(
        string primera, string segunda, string codigo, string estadoFinal)
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var admin = api.ClienteAdministrador();
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        var comprobanteId = await ComprobanteSubidoAsync(cliente, id, Png);
        Task<HttpResponseMessage> Hacer(HttpClient http, string accion) => accion switch
        {
            "confirmar" => ConfirmarAsync(http, id, comprobanteId),
            "rechazar" => RechazarAsync(http, id, comprobanteId),
            _ => RegistrarAsync(http, id),
        };

        var (una, otra) = await ALaVezAsync(api, id, () => Hacer(admin, primera), () => Hacer(gestion, segunda));

        Assert.Equal(estadoFinal, (await FichaAsync(una)).EstadoDePago);
        await AssertProblemaAsync(otra, HttpStatusCode.Conflict, codigo);
        var pedido = await PedidoEnLaBaseAsync(api, id);
        Assert.Equal(estadoFinal, pedido.EstadoDePago);
        Assert.Equal(estadoFinal == "pagado" ? "aceptado" : "rechazado", Assert.Single(pedido.Comprobantes).Estado);
        Assert.Equal(
            1,
            await AuditadosAsync(api, id, AccionesAuditadas.PagoConfirmado)
                + await AuditadosAsync(api, id, AccionesAuditadas.ComprobanteRechazado)
                + await AuditadosAsync(api, id, AccionesAuditadas.PagoRegistrado));
    }

    /// <summary>El cliente sube el comprobante a la vez que el local registra el pago o entrega: vale lo primero.</summary>
    [Theory]
    [InlineData("registrar", true)]
    [InlineData("registrar", false)]
    [InlineData("entregar", true)]
    [InlineData("entregar", false)]
    public async Task Una_subida_a_la_vez_que_el_local_registra_o_entrega_nunca_pisa_el_pago(string accion, bool primeroLaSubida)
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var admin = api.ClienteAdministrador();
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        Task<HttpResponseMessage> Subir() => SubirAsync(cliente, id, Png);
        Task<HttpResponseMessage> DelLocal() =>
            accion == "registrar" ? RegistrarAsync(admin, id) : EntregarAsync(admin, id, "efectivo");

        var (una, otra) = primeroLaSubida
            ? await ALaVezAsync(api, id, Subir, DelLocal)
            : await ALaVezAsync(api, id, DelLocal, Subir);

        Assert.Equal(HttpStatusCode.OK, una.StatusCode);
        await AssertProblemaAsync(
            otra, HttpStatusCode.Conflict, primeroLaSubida ? "pago_por_revisar" : "pago_no_admite_comprobante");
        var pedido = await PedidoEnLaBaseAsync(api, id);
        Assert.Equal(primeroLaSubida ? ("informado", null) : ("pagado", "efectivo"), (pedido.EstadoDePago, pedido.MedioDePago));
        Assert.Equal(!primeroLaSubida && accion == "entregar" ? "entregado" : "pendiente", pedido.Estado);
        Assert.Equal(primeroLaSubida ? 1 : 0, ArchivosDelPedido(api, id).Length);
        Assert.Equal(pedido.Estado == "entregado" ? 1 : 0, (await CobrosAsync(api, id)).Count);
    }

    /// <summary>El cliente sube otro comprobante a la vez que el local rechaza el anterior: el nuevo queda por revisar.</summary>
    [Fact]
    public async Task Una_subida_a_la_vez_que_el_rechazo_deja_el_nuevo_por_revisar()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var admin = api.ClienteAdministrador();
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        var comprobanteId = await ComprobanteSubidoAsync(cliente, id, Png);

        var (rechazo, subida) = await ALaVezAsync(
            api, id, () => RechazarAsync(admin, id, comprobanteId), () => SubirAsync(cliente, id, Pdf));

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (rechazo.StatusCode, subida.StatusCode));
        var pedido = await PedidoEnLaBaseAsync(api, id);
        Assert.Equal("informado", pedido.EstadoDePago);
        Assert.Equal(["rechazado", "pendiente"], pedido.Comprobantes.Select(c => c.Estado));
    }

    /// <summary>
    /// El rechazo, la subida de otro comprobante y una confirmación con la pantalla vieja esperan el mismo pedido. Entre
    /// en el orden que entre, la confirmación no acepta el comprobante nuevo, que ese empleado nunca vio.
    /// </summary>
    [Fact]
    public async Task Confirmar_con_la_pantalla_vieja_no_acepta_el_comprobante_nuevo()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var admin = api.ClienteAdministrador();
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        var viejo = await ComprobanteSubidoAsync(cliente, id, Png);

        Task<HttpResponseMessage>[] acciones = [];
        await ConElPedidoBloqueadoAsync(api, id, async esperarBloqueadas =>
        {
            var rechazo = RechazarAsync(admin, id, viejo);
            await esperarBloqueadas(1);
            var subida = SubirAsync(cliente, id, Pdf);
            await esperarBloqueadas(2);
            var confirmacion = ConfirmarAsync(gestion, id, viejo);
            await esperarBloqueadas(3);
            acciones = [rechazo, subida, confirmacion];
        });
        var respuestas = await Task.WhenAll(acciones);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (respuestas[0].StatusCode, respuestas[1].StatusCode));
        // Con tres esperando el mismo pedido, PostgreSQL solo garantiza que el primero pase primero: la confirmación puede entrar
        // entre el rechazo y la subida (todavía no hay pago informado) o al final (ya hay otro comprobante). Nunca se acepta.
        Assert.Equal(HttpStatusCode.Conflict, respuestas[2].StatusCode);
        Assert.Contains(await CodigoAsync(respuestas[2]), new[] { "pago_no_informado", "comprobante_desactualizado" });
        await AssertProblemaAsync(
            await ConfirmarAsync(gestion, id, viejo), HttpStatusCode.Conflict, "comprobante_desactualizado");
        await AssertProblemaAsync(
            await RechazarAsync(gestion, id, viejo), HttpStatusCode.Conflict, "comprobante_desactualizado");
        var pedido = await PedidoEnLaBaseAsync(api, id);
        Assert.Equal(("informado", null), (pedido.EstadoDePago, pedido.MedioDePago));
        Assert.Equal(["rechazado", "pendiente"], pedido.Comprobantes.Select(c => c.Estado));
        Assert.Equal(0, await AuditadosAsync(api, id, AccionesAuditadas.PagoConfirmado));
        Assert.Equal(
            "pagado", (await FichaAsync(await ConfirmarAsync(gestion, id, pedido.Comprobantes[^1].Id))).EstadoDePago);
    }

    [Fact]
    public async Task Confirmar_o_rechazar_sin_un_comprobante_valido_en_el_cuerpo_responde_comprobante_requerido()
    {
        var (api, varianteId) = await CrearTiendaAsync();
        using var _ = api;
        var admin = api.ClienteAdministrador();
        var cliente = await ClienteConPerfilAsync(api);
        var id = (await PedidoAsync(cliente, varianteId)).Id;
        await ComprobanteSubidoAsync(cliente, id, Png);

        foreach (var accion in new[] { "confirmar", "rechazar" })
        {
            var ruta = $"{RutaPanel}/{id}/pago/{accion}";
            HttpResponseMessage[] respuestas =
            [
                await admin.PostAsync(ruta, null),
                await admin.PostAsJsonAsync(ruta, new { motivo = "No se lee" }),
                await admin.PostAsJsonAsync(ruta, new { comprobanteId = "no-es-un-id", motivo = "No se lee" }),
                await admin.PostAsJsonAsync(ruta, new { comprobanteId = 12, motivo = "No se lee" }),
            ];
            foreach (var respuesta in respuestas)
            {
                await AssertProblemaAsync(respuesta, HttpStatusCode.BadRequest, "comprobante_requerido");
            }

            await AssertProblemaAsync(
                await admin.PostAsync($"{RutaPanel}/{Guid.NewGuid()}/pago/{accion}", null),
                HttpStatusCode.NotFound,
                "pedido_inexistente");
        }

        Assert.Equal("informado", (await PedidoEnLaBaseAsync(api, id)).EstadoDePago);
    }

    /// <summary>
    /// Bloquea la fila del pedido desde otra conexión mientras corre <paramref name="lanzar"/>, que recibe cómo esperar a que
    /// haya N operaciones trabadas en ese bloqueo; al terminar lo suelta y entran en el orden en que llegaron.
    /// </summary>
    private static async Task ConElPedidoBloqueadoAsync(TestApi api, Guid pedidoId, Func<Func<int, Task>, Task> lanzar)
    {
        var cadena = await EnLaBaseAsync(api, db => Task.FromResult(db.Database.GetConnectionString()!));
        await using var bloqueo = new NpgsqlConnection(cadena);
        await bloqueo.OpenAsync();
        await using var transaccion = await bloqueo.BeginTransactionAsync();
        await using (var bloquear = new NpgsqlCommand("SELECT id FROM pedidos_tienda WHERE id = $1 FOR UPDATE", bloqueo, transaccion))
        {
            bloquear.Parameters.Add(new NpgsqlParameter { Value = pedidoId });
            Assert.Equal(pedidoId, await bloquear.ExecuteScalarAsync());
        }

        await using var monitor = new NpgsqlConnection(cadena);
        await monitor.OpenAsync();
        await lanzar(async cantidad =>
        {
            await using var contar = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", monitor);
            var limite = DateTime.UtcNow.AddSeconds(30);
            while ((long)(await contar.ExecuteScalarAsync())! < cantidad)
            {
                Assert.True(DateTime.UtcNow < limite, $"No llegaron a esperar el pedido {cantidad} operaciones.");
                await Task.Delay(25);
            }
        });
        await transaccion.CommitAsync();
    }
}
