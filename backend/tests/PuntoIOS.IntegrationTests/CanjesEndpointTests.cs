using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Canjes;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Plan canje contra PostgreSQL real (requiere la migración <c>PlanCanje</c>): pedir la cotización con el formulario
/// multipart (IMEI completo para el dueño, tope de 3 abiertas, validaciones con su código y su campo), la lista pública de
/// modelos, "Mis canjes" y el panel (lista, ficha, ofertas, cierre, búsqueda y permisos).
/// </summary>
public class CanjesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string RutaCanjes = "/api/v1/mi-cuenta/canjes";
    private const string RutaModelos = "/api/v1/publico/canjes/modelos";
    private const string RutaPanel = "/api/v1/canjes";
    private const string UidCliente = "uid-canje";

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    private static readonly byte[] Heic =
        [0, 0, 0, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'h', (byte)'e', (byte)'i', (byte)'c', 0, 0];

    /// <summary>Límites altos: todas las solicitudes de la prueba salen de la misma "IP".</summary>
    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
        ["Canjes:SolicitudesPor10MinutosPorIp"] = "10000",
        ["Canjes:SolicitudesPorDiaPorIp"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    /// <summary>Cuenta de cliente (como al ingresar: GET /sesion) con el perfil completo.</summary>
    private static async Task<HttpClient> ClienteAsync(TestApi api, string uid = UidCliente, string telefono = "3498 12-3456")
    {
        var http = api.Cliente(TestApi.CrearToken(uid, $"{uid}@x.com"));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        var perfil = await http.PutAsJsonAsync(
            "/api/v1/mi-cuenta/perfil", new PerfilRequest("Ana", "Pérez", telefono, "San Justo", "santa_fe"));
        Assert.Equal(HttpStatusCode.OK, perfil.StatusCode);
        return http;
    }

    private static MultipartFormDataContent FormularioDeCanje(
        string modelo = "iphone_13",
        string almacenamiento = "128 GB",
        string porcentajeBateria = "87",
        string imei = "35 693803-5643809",
        byte[]? captura = null,
        IReadOnlyList<byte[]>? fotos = null,
        string? sinHistorialDePiezas = null,
        string? comentario = null)
    {
        var contenido = new MultipartFormDataContent
        {
            { new StringContent(modelo), "modelo" },
            { new StringContent(almacenamiento), "almacenamiento" },
            { new StringContent(porcentajeBateria), "porcentajeBateria" },
            { new StringContent(imei), "imei" },
        };
        if (sinHistorialDePiezas is not null)
        {
            contenido.Add(new StringContent(sinHistorialDePiezas), "sinHistorialDePiezas");
        }

        if (comentario is not null)
        {
            contenido.Add(new StringContent(comentario), "comentario");
        }

        Archivo(contenido, "captura", captura ?? Jpeg, "historial.jpg");
        var numero = 0;
        foreach (var foto in fotos ?? [Jpeg])
        {
            Archivo(contenido, "fotos", foto, $"foto{++numero}.jpg");
        }

        return contenido;
    }

    private static void Archivo(MultipartFormDataContent contenido, string campo, byte[] bytes, string nombre)
    {
        var archivo = new ByteArrayContent(bytes);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, campo, nombre);
    }

    private static async Task<JsonElement> ProblemaAsync(HttpResponseMessage respuesta) =>
        await respuesta.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<T> EnLaBaseAsync<T>(TestApi api, Func<PuntoIosDbContext, Task<T>> consulta)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>());
    }

    [Fact]
    public async Task Crear_devuelve_201_con_el_imei_completo_y_la_cuarta_abierta_responde_409()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);

        using var formulario = FormularioDeCanje(fotos: [Jpeg, Jpeg], comentario: "Tiene la caja");
        var creada = await cliente.PostAsync(RutaCanjes, formulario);

        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var solicitud = (await creada.Content.ReadFromJsonAsync<SolicitudDeCanjeDto>())!;
        Assert.Equal($"{RutaCanjes}/{solicitud.Id}", creada.Headers.Location?.AbsolutePath);
        Assert.Matches("^CAN-\\d{6}$", solicitud.Numero);
        Assert.Equal(
            ("nueva", "356938035643809", "iPhone 13", "128 GB", 87, "Tiene la caja"),
            (solicitud.Estado, solicitud.Imei, solicitud.ModeloNombre, solicitud.Almacenamiento, solicitud.PorcentajeBateria, solicitud.Comentario));
        Assert.Equal(["historial", "foto", "foto"], solicitud.Imagenes.Select(i => i.Tipo));
        Assert.Null(solicitud.OfertaVigente);

        var (guardada, aviso) = await EnLaBaseAsync(api, async db =>
            (await db.SolicitudesCanje.AsNoTracking().SingleAsync(s => s.Id == solicitud.Id),
             await db.Notificaciones.AsNoTracking().FirstOrDefaultAsync(n => n.EntidadId == solicitud.Id)));
        Assert.Equal(3, guardada.Imagenes.Count);
        Assert.Equal(TiposDeNotificacion.CanjeNuevo, aviso?.Tipo);

        for (var i = 0; i < 2; i++)
        {
            using var otro = FormularioDeCanje();
            Assert.Equal(HttpStatusCode.Created, (await cliente.PostAsync(RutaCanjes, otro)).StatusCode);
        }

        using var cuarta = FormularioDeCanje();
        var rechazada = await cliente.PostAsync(RutaCanjes, cuarta);
        Assert.Equal(HttpStatusCode.Conflict, rechazada.StatusCode);
        Assert.Equal("demasiadas_solicitudes", (await ProblemaAsync(rechazada)).GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Crear_valida_imei_y_formato_con_problem_details()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);

        using var conImeiMalo = FormularioDeCanje(imei: "356938035643808");
        var imei = await cliente.PostAsync(RutaCanjes, conImeiMalo);
        Assert.Equal(HttpStatusCode.BadRequest, imei.StatusCode);
        Assert.Equal("imei_invalido", (await ProblemaAsync(imei)).GetProperty("codigo").GetString());

        using var conHeic = FormularioDeCanje(fotos: [Jpeg, Heic]);
        var heic = await cliente.PostAsync(RutaCanjes, conHeic);
        Assert.Equal(HttpStatusCode.BadRequest, heic.StatusCode);
        var problemaHeic = await ProblemaAsync(heic);
        Assert.Equal("formato_no_admitido", problemaHeic.GetProperty("codigo").GetString());
        Assert.Equal("fotos", problemaHeic.GetProperty("campo").GetString());

        using var conBateriaMala = FormularioDeCanje(porcentajeBateria: "abc");
        var bateria = await cliente.PostAsync(RutaCanjes, conBateriaMala);
        Assert.Equal(HttpStatusCode.BadRequest, bateria.StatusCode);
        Assert.Equal("bateria_invalida", (await ProblemaAsync(bateria)).GetProperty("codigo").GetString());

        using var sinCaptura = new MultipartFormDataContent
        {
            { new StringContent("iphone_13"), "modelo" },
            { new StringContent("128 GB"), "almacenamiento" },
            { new StringContent("87"), "porcentajeBateria" },
            { new StringContent("356938035643809"), "imei" },
        };
        var captura = await cliente.PostAsync(RutaCanjes, sinCaptura);
        Assert.Equal(HttpStatusCode.BadRequest, captura.StatusCode);
        Assert.Equal("captura_requerida", (await ProblemaAsync(captura)).GetProperty("codigo").GetString());

        using var sinHistorialDePiezas = new MultipartFormDataContent
        {
            { new StringContent("iphone_13"), "modelo" },
            { new StringContent("128 GB"), "almacenamiento" },
            { new StringContent("87"), "porcentajeBateria" },
            { new StringContent("356938035643809"), "imei" },
            { new StringContent("true"), "sinHistorialDePiezas" },
        };
        var sinHistorial = await cliente.PostAsync(RutaCanjes, sinHistorialDePiezas);
        Assert.True(HttpStatusCode.Created == sinHistorial.StatusCode, await sinHistorial.Content.ReadAsStringAsync());

        Assert.Equal(1, await EnLaBaseAsync(api, db => db.SolicitudesCanje.CountAsync()));
    }

    [Fact]
    public async Task Los_modelos_son_publicos_y_cacheables()
    {
        using var api = await CrearApiAsync();
        var anonimo = api.Cliente();

        var respuesta = await anonimo.GetAsync(RutaModelos);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromHours(1), respuesta.Headers.CacheControl?.MaxAge);
        var modelos = (await respuesta.Content.ReadFromJsonAsync<List<ModeloDeIphoneDto>>())!;
        Assert.Equal(40, modelos.Count);
        Assert.Equal(("iphone_duo", "iPhone Duo"), (modelos[0].Codigo, modelos[0].Nombre));
        Assert.Contains(modelos, m => m.Codigo == "iphone_17_pro_max" && m.Capacidades.Contains("2 TB"));
    }

    [Fact]
    public async Task El_personal_no_pide_canjes()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();

        using var formulario = FormularioDeCanje();
        var respuesta = await admin.PostAsync(RutaCanjes, formulario);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("cuenta_inexistente", (await ProblemaAsync(respuesta)).GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Sin_sesion_responde_401()
    {
        using var api = await CrearApiAsync();

        using var formulario = FormularioDeCanje();
        var respuesta = await api.Cliente().PostAsync(RutaCanjes, formulario);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ---- Mis canjes (Tarea 4) ----

    private static async Task<SolicitudDeCanjeDto> CrearCanjeAsync(HttpClient cliente, string imei = "35 693803-5643809")
    {
        using var formulario = FormularioDeCanje(imei: imei, fotos: [Jpeg]);
        var respuesta = await cliente.PostAsync(RutaCanjes, formulario);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<SolicitudDeCanjeDto>())!;
    }

    [Fact]
    public async Task Al_cancelar_se_borran_las_imagenes_del_canje()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);
        var canje = await CrearCanjeAsync(cliente);
        var otro = await CrearCanjeAsync(cliente);
        var raiz = api.Servicios.GetRequiredService<IConfiguration>()["Archivos:Carpeta"]!;
        Assert.Equal(2, Directory.GetFiles(Path.Combine(raiz, "canjes", canje.Id.ToString())).Length);

        var cancelado = await cliente.PostAsync($"{RutaCanjes}/{canje.Id}/cancelar", null);

        Assert.Equal(HttpStatusCode.OK, cancelado.StatusCode);
        Assert.Empty((await cancelado.Content.ReadFromJsonAsync<SolicitudDeCanjeDto>())!.Imagenes);
        Assert.Empty(Directory.GetFiles(Path.Combine(raiz, "canjes", canje.Id.ToString())));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(raiz, "canjes", otro.Id.ToString())).Length);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await cliente.GetAsync($"{RutaCanjes}/{canje.Id}/imagenes/{canje.Imagenes[0].Id}")).StatusCode);
        var enElPanel = await api.ClienteAdministrador().GetAsync($"{RutaPanel}/{canje.Id}");
        Assert.Equal(HttpStatusCode.OK, enElPanel.StatusCode);
    }

    [Fact]
    public async Task Cancelar_y_volver_a_pedir_tiene_un_tope_diario_por_cuenta()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);
        for (var i = 0; i < 6; i++)
        {
            var canje = await CrearCanjeAsync(cliente);
            Assert.Equal(HttpStatusCode.OK, (await cliente.PostAsync($"{RutaCanjes}/{canje.Id}/cancelar", null)).StatusCode);
        }

        using var formulario = FormularioDeCanje();
        var septimo = await cliente.PostAsync(RutaCanjes, formulario);

        Assert.Equal(HttpStatusCode.TooManyRequests, septimo.StatusCode);
        Assert.Equal("demasiadas_solicitudes_hoy", (await ProblemaAsync(septimo)).GetProperty("codigo").GetString());
        Assert.NotNull(septimo.Headers.RetryAfter);
        await CrearCanjeAsync(await ClienteAsync(api, "uid-otra", "3498 65-4321"));
    }

    /// <summary>Carga una oferta con el dominio (el panel llega en la Tarea 5).</summary>
    private static Task OfertarAsync(TestApi api, Guid id, decimal monto, DateOnly plazo) =>
        EnLaBaseAsync(api, async db =>
        {
            var solicitud = await db.SolicitudesCanje.SingleAsync(s => s.Id == id);
            solicitud.Ofertar(monto, null, plazo, null, DateTimeOffset.UtcNow);
            return await db.SaveChangesAsync();
        });

    private static DateOnly Pasado(int dias) =>
        DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime).AddDays(dias);

    [Fact]
    public async Task El_cliente_ve_su_canje_y_sus_imagenes_y_otro_cliente_no()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);
        var otro = await ClienteAsync(api, "uid-canje-otro");
        var solicitud = await CrearCanjeAsync(cliente);
        var imagen = solicitud.Imagenes[1];

        var lista = (await cliente.GetFromJsonAsync<PagedResult<SolicitudDeCanjeResumenDto>>($"{RutaCanjes}?page=1&pageSize=10"))!;
        Assert.Equal([solicitud.Id], lista.Items.Select(i => i.Id));
        Assert.Equal((1, 10, 1, 1), (lista.Page, lista.PageSize, lista.TotalCount, lista.TotalPages));
        Assert.Empty((await otro.GetFromJsonAsync<PagedResult<SolicitudDeCanjeResumenDto>>(RutaCanjes))!.Items);

        var ficha = (await cliente.GetFromJsonAsync<SolicitudDeCanjeDto>($"{RutaCanjes}/{solicitud.Id}"))!;
        Assert.Equal(("356938035643809", 2), (ficha.Imei, ficha.Imagenes.Count));

        var archivo = await cliente.GetAsync($"{RutaCanjes}/{solicitud.Id}/imagenes/{imagen.Id}");
        Assert.Equal(HttpStatusCode.OK, archivo.StatusCode);
        Assert.Equal("image/jpeg", archivo.Content.Headers.ContentType?.MediaType);
        Assert.Contains("nosniff", archivo.Headers.GetValues("X-Content-Type-Options"));
        Assert.True(archivo.Headers.CacheControl?.Private);
        Assert.Equal(TimeSpan.FromHours(1), archivo.Headers.CacheControl?.MaxAge);
        Assert.Equal(Jpeg, await archivo.Content.ReadAsByteArrayAsync());

        var fichaAjena = await otro.GetAsync($"{RutaCanjes}/{solicitud.Id}");
        Assert.Equal(HttpStatusCode.NotFound, fichaAjena.StatusCode);
        Assert.Equal("canje_inexistente", (await ProblemaAsync(fichaAjena)).GetProperty("codigo").GetString());
        var imagenAjena = await otro.GetAsync($"{RutaCanjes}/{solicitud.Id}/imagenes/{imagen.Id}");
        Assert.Equal(HttpStatusCode.NotFound, imagenAjena.StatusCode);
        Assert.Equal("imagen_inexistente", (await ProblemaAsync(imagenAjena)).GetProperty("codigo").GetString());
        var imagenInexistente = await cliente.GetAsync($"{RutaCanjes}/{solicitud.Id}/imagenes/{Guid.NewGuid()}");
        Assert.Equal("imagen_inexistente", (await ProblemaAsync(imagenInexistente)).GetProperty("codigo").GetString());

        var anonimo = api.Cliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"{RutaCanjes}/{solicitud.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonimo.GetAsync($"{RutaCanjes}/{solicitud.Id}/imagenes/{imagen.Id}")).StatusCode);
    }

    [Fact]
    public async Task Aceptar_rechazar_y_cancelar_responden_los_409_esperados()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);
        var solicitud = await CrearCanjeAsync(cliente);

        var sinOferta = await cliente.PostAsJsonAsync($"{RutaCanjes}/{solicitud.Id}/aceptar", new { ofertaNumero = 1 });
        Assert.Equal(HttpStatusCode.Conflict, sinOferta.StatusCode);
        Assert.Equal("transicion_invalida", (await ProblemaAsync(sinOferta)).GetProperty("codigo").GetString());

        await OfertarAsync(api, solicitud.Id, 450_000.50m, Pasado(2));

        var desactualizada = await cliente.PostAsJsonAsync($"{RutaCanjes}/{solicitud.Id}/aceptar", new { ofertaNumero = 2 });
        Assert.Equal(HttpStatusCode.Conflict, desactualizada.StatusCode);
        Assert.Equal("oferta_desactualizada", (await ProblemaAsync(desactualizada)).GetProperty("codigo").GetString());

        var aceptada = await cliente.PostAsJsonAsync($"{RutaCanjes}/{solicitud.Id}/aceptar", new { ofertaNumero = 1 });
        Assert.Equal(HttpStatusCode.OK, aceptada.StatusCode);
        var dto = (await aceptada.Content.ReadFromJsonAsync<SolicitudDeCanjeDto>())!;
        Assert.Equal(("aceptada", 450_000.50m, "aceptada"), (dto.Estado, dto.OfertaVigente!.Monto, dto.OfertaVigente.Respuesta));

        var cancelar = await cliente.PostAsync($"{RutaCanjes}/{solicitud.Id}/cancelar", null);
        Assert.Equal(HttpStatusCode.Conflict, cancelar.StatusCode);
        Assert.Equal("transicion_invalida", (await ProblemaAsync(cancelar)).GetProperty("codigo").GetString());

        var avisos = await EnLaBaseAsync(api, db => db.Notificaciones.AsNoTracking()
            .Where(n => n.EntidadId == solicitud.Id && n.Tipo == TiposDeNotificacion.CanjeRespondido).CountAsync());
        Assert.True(avisos > 0);
        var guardada = await EnLaBaseAsync(api, db => db.SolicitudesCanje.AsNoTracking().SingleAsync(s => s.Id == solicitud.Id));
        Assert.Equal("aceptada", guardada.Ofertas.Single().Respuesta);
    }

    [Fact]
    public async Task Rechazar_con_el_plazo_finalizado_se_permite_y_cancelar_una_nueva_tambien()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);
        var vencida = await CrearCanjeAsync(cliente);
        var nueva = await CrearCanjeAsync(cliente);
        await OfertarAsync(api, vencida.Id, 300_000m, Pasado(0));

        // El plazo se corre al pasado en la base: Ofertar no acepta un plazo vencido.
        await EnLaBaseAsync(api, db => db.Database.ExecuteSqlRawAsync(
            "UPDATE solicitudes_canje SET plazo_vigente_hasta = plazo_vigente_hasta - 2 WHERE id = {0}", vencida.Id));
        var ficha = (await cliente.GetFromJsonAsync<SolicitudDeCanjeDto>($"{RutaCanjes}/{vencida.Id}"))!;
        Assert.True(ficha.PlazoFinalizado);

        var aceptar = await cliente.PostAsJsonAsync($"{RutaCanjes}/{vencida.Id}/aceptar", new { ofertaNumero = 1 });
        Assert.Equal(HttpStatusCode.Conflict, aceptar.StatusCode);
        Assert.Equal("plazo_finalizado", (await ProblemaAsync(aceptar)).GetProperty("codigo").GetString());

        var rechazar = await cliente.PostAsJsonAsync($"{RutaCanjes}/{vencida.Id}/rechazar", new { ofertaNumero = 1 });
        Assert.Equal(HttpStatusCode.OK, rechazar.StatusCode);
        Assert.Equal("rechazada", (await rechazar.Content.ReadFromJsonAsync<SolicitudDeCanjeDto>())!.Estado);

        var cancelada = await cliente.PostAsync($"{RutaCanjes}/{nueva.Id}/cancelar", null);
        Assert.Equal(HttpStatusCode.OK, cancelada.StatusCode);
        Assert.Equal("cancelada", (await cancelada.Content.ReadFromJsonAsync<SolicitudDeCanjeDto>())!.Estado);
    }

    // ---- Panel (Tarea 5) ----

    private static string Dia(DateOnly dia) => dia.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static Task<HttpResponseMessage> OfertarPorElPanelAsync(HttpClient http, Guid id, decimal monto, DateOnly plazo) =>
        http.PostAsJsonAsync($"{RutaPanel}/{id}/ofertas", new OfertaCanjeRequest(monto, "Con la caja", Dia(plazo)));

    [Fact]
    public async Task Flujo_completo_solicitud_oferta_aceptacion_y_cierre()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);
        var admin = api.ClienteAdministrador();
        var solicitud = await CrearCanjeAsync(cliente);

        var lista = (await admin.GetFromJsonAsync<PagedResult<SolicitudDeCanjePanelResumenDto>>($"{RutaPanel}?estado=activas"))!;
        var fila = Assert.Single(lista.Items);
        Assert.Equal((solicitud.Id, "nueva", "3498 12-3456", "Ana Pérez"), (fila.Id, fila.Estado, fila.Cliente.Telefono, fila.Cliente.Nombre));

        var ficha = (await admin.GetFromJsonAsync<SolicitudDeCanjePanelDto>($"{RutaPanel}/{solicitud.Id}"))!;
        Assert.Equal(("356938035643809", 2), (ficha.Imei, ficha.Imagenes.Count));
        var imagen = await admin.GetAsync($"{RutaPanel}/{solicitud.Id}/imagenes/{ficha.Imagenes[0].Id}");
        Assert.Equal(HttpStatusCode.OK, imagen.StatusCode);
        Assert.Contains("nosniff", imagen.Headers.GetValues("X-Content-Type-Options"));
        Assert.Equal(Jpeg, await imagen.Content.ReadAsByteArrayAsync());
        var imagenInexistente = await admin.GetAsync($"{RutaPanel}/{solicitud.Id}/imagenes/{Guid.NewGuid()}");
        Assert.Equal("imagen_inexistente", (await ProblemaAsync(imagenInexistente)).GetProperty("codigo").GetString());
        var inexistente = await admin.GetAsync($"{RutaPanel}/{Guid.NewGuid()}");
        Assert.Equal("canje_inexistente", (await ProblemaAsync(inexistente)).GetProperty("codigo").GetString());

        var ofertada = await OfertarPorElPanelAsync(admin, solicitud.Id, 450_000m, Pasado(3));
        Assert.Equal(HttpStatusCode.OK, ofertada.StatusCode);
        var cotizada = (await ofertada.Content.ReadFromJsonAsync<SolicitudDeCanjePanelDto>())!;
        Assert.Equal(("cotizada", 1, 450_000m, Pasado(3)), (cotizada.Estado, cotizada.OfertaVigente!.Numero, cotizada.OfertaVigente.Monto, cotizada.OfertaVigente.PlazoHasta));

        var plazoMalo = await admin.PostAsJsonAsync($"{RutaPanel}/{solicitud.Id}/ofertas", new OfertaCanjeRequest(1m, null, "mañana"));
        Assert.Equal(HttpStatusCode.BadRequest, plazoMalo.StatusCode);
        Assert.Equal("plazo_invalido", (await ProblemaAsync(plazoMalo)).GetProperty("codigo").GetString());

        var aceptada = await cliente.PostAsJsonAsync($"{RutaCanjes}/{solicitud.Id}/aceptar", new { ofertaNumero = 1 });
        Assert.Equal(HttpStatusCode.OK, aceptada.StatusCode);

        var otraOferta = await OfertarPorElPanelAsync(admin, solicitud.Id, 1m, Pasado(1));
        Assert.Equal(HttpStatusCode.Conflict, otraOferta.StatusCode);
        Assert.Equal("transicion_invalida", (await ProblemaAsync(otraOferta)).GetProperty("codigo").GetString());

        var motivoMalo = await admin.PostAsJsonAsync($"{RutaPanel}/{solicitud.Id}/cerrar", new CerrarCanjeRequest("vendida", null));
        Assert.Equal("motivo_invalido", (await ProblemaAsync(motivoMalo)).GetProperty("codigo").GetString());

        var cerrada = await admin.PostAsJsonAsync($"{RutaPanel}/{solicitud.Id}/cerrar", new CerrarCanjeRequest("concretada", "Se llevó el 15"));
        Assert.Equal(HttpStatusCode.OK, cerrada.StatusCode);
        var dto = (await cerrada.Content.ReadFromJsonAsync<SolicitudDeCanjePanelDto>())!;
        Assert.Equal(("cerrada", "concretada", "Se llevó el 15"), (dto.Estado, dto.MotivoCierre, dto.NotaCierre));

        var deNuevo = await admin.PostAsJsonAsync($"{RutaPanel}/{solicitud.Id}/cerrar", new CerrarCanjeRequest("sin_acuerdo", null));
        Assert.Equal(HttpStatusCode.Conflict, deNuevo.StatusCode);

        var delCliente = (await cliente.GetFromJsonAsync<SolicitudDeCanjeDto>($"{RutaCanjes}/{solicitud.Id}"))!;
        Assert.Equal(("cerrada", "concretada"), (delCliente.Estado, delCliente.MotivoCierre));

        var acciones = await EnLaBaseAsync(api, db => db.Auditoria.AsNoTracking()
            .Where(r => r.EntidadId == solicitud.Id)
            .Select(r => r.Accion)
            .ToListAsync());
        Assert.Contains("oferta_enviada", acciones);
        Assert.Contains("cerrado", acciones);
    }

    [Fact]
    public async Task Permisos_del_panel_recepcion_si_tecnico_y_clientes_no()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);
        var solicitud = await CrearCanjeAsync(cliente);
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion-canje@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico-canje@x.com", RolesDeSistema.TecnicoId));
        var imagen = $"{RutaPanel}/{solicitud.Id}/imagenes/{solicitud.Imagenes[0].Id}";

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(RutaPanel)).StatusCode);
        foreach (var sinPermiso in new[] { tecnico, cliente })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await sinPermiso.GetAsync(RutaPanel)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinPermiso.GetAsync($"{RutaPanel}/{solicitud.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinPermiso.GetAsync(imagen)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await OfertarPorElPanelAsync(sinPermiso, solicitud.Id, 1m, Pasado(1))).StatusCode);
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await sinPermiso.PostAsJsonAsync($"{RutaPanel}/{solicitud.Id}/cerrar", new CerrarCanjeRequest("concretada", null))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await recepcion.GetAsync(RutaPanel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await recepcion.GetAsync(imagen)).StatusCode);

        // Cotizar es poner un precio: lo hace Gestión. Cerrar, sí.
        Assert.Equal(
            "precio_no_permitido",
            (await ProblemaAsync(await OfertarPorElPanelAsync(recepcion, solicitud.Id, 1m, Pasado(1)))).GetProperty("codigo").GetString());
        Assert.Equal(
            HttpStatusCode.OK,
            (await recepcion.PostAsJsonAsync($"{RutaPanel}/{solicitud.Id}/cerrar", new CerrarCanjeRequest("sin_acuerdo", null))).StatusCode);
    }

    [Fact]
    public async Task El_filtro_plazo_finalizado_lista_solo_las_cotizadas_vencidas()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);
        var admin = api.ClienteAdministrador();
        var vencida = await CrearCanjeAsync(cliente);
        var vigente = await CrearCanjeAsync(cliente);
        await CrearCanjeAsync(cliente);
        Assert.Equal(HttpStatusCode.OK, (await OfertarPorElPanelAsync(admin, vencida.Id, 300_000m, Pasado(0))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await OfertarPorElPanelAsync(admin, vigente.Id, 300_000m, Pasado(0))).StatusCode);

        await EnLaBaseAsync(api, db => db.Database.ExecuteSqlRawAsync(
            "UPDATE solicitudes_canje SET plazo_vigente_hasta = current_date - 2 WHERE id = {0}", vencida.Id));

        var lista = (await admin.GetFromJsonAsync<PagedResult<SolicitudDeCanjePanelResumenDto>>($"{RutaPanel}?estado=plazo_finalizado"))!;
        var fila = Assert.Single(lista.Items);
        Assert.Equal((vencida.Id, true), (fila.Id, fila.PlazoFinalizado));
        Assert.Equal(3, (await admin.GetFromJsonAsync<PagedResult<SolicitudDeCanjePanelResumenDto>>(RutaPanel))!.TotalCount);
        Assert.Equal(2, (await admin.GetFromJsonAsync<PagedResult<SolicitudDeCanjePanelResumenDto>>($"{RutaPanel}?estado=cotizada"))!.TotalCount);

        var estadoMalo = await admin.GetAsync($"{RutaPanel}?estado=vencidas");
        Assert.Equal(HttpStatusCode.BadRequest, estadoMalo.StatusCode);
        Assert.Equal("estado_invalido", (await ProblemaAsync(estadoMalo)).GetProperty("codigo").GetString());

        var aceptar = await cliente.PostAsJsonAsync($"{RutaCanjes}/{vencida.Id}/aceptar", new { ofertaNumero = 1 });
        Assert.Equal(HttpStatusCode.Conflict, aceptar.StatusCode);
        Assert.Equal("plazo_finalizado", (await ProblemaAsync(aceptar)).GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task La_busqueda_encuentra_por_imei_por_numero_y_por_telefono()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await CrearCanjeAsync(await ClienteAsync(api));
        var otro = await CrearCanjeAsync(await ClienteAsync(api, "uid-canje-busqueda", "342 555-0001"), "490154203237518");

        async Task<IEnumerable<Guid>> BuscarAsync(string q) =>
            (await admin.GetFromJsonAsync<PagedResult<SolicitudDeCanjePanelResumenDto>>(
                $"{RutaPanel}?q={Uri.EscapeDataString(q)}"))!.Items.Select(i => i.Id);

        Assert.Equal([ana.Id], await BuscarAsync("5643809"));
        Assert.Equal([otro.Id], await BuscarAsync("490154203237518"));
        Assert.Equal([otro.Id], await BuscarAsync(otro.Numero.ToLowerInvariant()));
        Assert.Equal([ana.Id], await BuscarAsync("3498123456"));
        Assert.Equal([otro.Id], await BuscarAsync("342 555-0001"));
        Assert.Empty(await BuscarAsync("no-existe"));
    }

    [Fact]
    public async Task Si_la_base_falla_las_imagenes_del_canje_no_quedan_guardadas()
    {
        using var api = await CrearApiAsync();
        var cliente = await ClienteAsync(api);
        await AyudasArchivos.RomperAsync(api, AccionesAuditadas.Creado);

        await AyudasArchivos.FallaSinDejarArchivosAsync(
            api, () => cliente.PostAsync(RutaCanjes, FormularioDeCanje(fotos: [Jpeg, Jpeg])));
    }
}
