using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>S23.4: formulario público de reparación (anónimo, anti-spam, límites y respuesta sin datos privados).</summary>
public class PedidosWebEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/publico/solicitudes-reparacion";

    private sealed record Solicitud(
        string Nombre,
        string Apellido,
        string Telefono,
        string? Marca,
        string Modelo,
        string Problema,
        string? SitioWeb = null,
        long? AbiertoHaceMs = null);

    private static Solicitud Valida(string telefono = "3498 111111", string? sitioWeb = null, long abiertoHaceMs = 5000) =>
        new("Ana", "Pérez", telefono, null, "iPhone 13 Pro", "Pantalla rota, no responde al tacto", sitioWeb, abiertoHaceMs);

    private static Task<JsonElement> CuerpoAsync(HttpResponseMessage respuesta) =>
        respuesta.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Crea_orden_pendiente_y_devuelve_solo_el_numero()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var http = api.Cliente();

        var respuesta = await http.PostAsJsonAsync(Ruta, Valida());

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Object, cuerpo.ValueKind);
        Assert.Single(cuerpo.EnumerateObject());
        Assert.True(cuerpo.TryGetProperty("numeroOrden", out var numero));
        Assert.True(numero.GetInt64() > 0);
        Assert.False(cuerpo.TryGetProperty("codigoSeguimiento", out _));
        Assert.False(cuerpo.TryGetProperty("telefono", out _));

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var orden = await db.OrdenesReparacion.Include(o => o.SolicitudWeb).SingleAsync();
        Assert.Equal(EstadosDeReparacion.EsperandoRecepcion, orden.Estado);
        Assert.Equal(numero.GetInt64(), orden.Numero);
        Assert.NotNull(orden.SolicitudWeb);
        Assert.Equal("Ana", orden.SolicitudWeb.Nombre);
        Assert.Equal("Pérez", orden.SolicitudWeb.Apellido);
        Assert.Equal("3498 111111", orden.SolicitudWeb.Telefono);
        Assert.Equal("Apple", orden.SolicitudWeb.Marca);
        Assert.Equal("iPhone 13 Pro", orden.SolicitudWeb.Modelo);

        var cliente = await db.Clientes.SingleAsync();
        Assert.Equal("Ana", cliente.Nombre);
        Assert.Null(cliente.CreadoPorUsuarioId);
        Assert.Equal(Cliente.NormalizarTelefono("3498 111111"), cliente.TelefonoNormalizado);

        var dispositivo = await db.Dispositivos.SingleAsync();
        Assert.Equal("Apple", dispositivo.Marca);
        Assert.Equal("iPhone 13 Pro", dispositivo.Modelo);
        Assert.Null(dispositivo.ImeiSerie);

        var auditoria = await db.Auditoria.SingleAsync(
            a => a.Entidad == "reparacion" && a.EntidadId == orden.Id && a.Accion == "creado");
        Assert.Equal("web", Assert.Single(auditoria.Cambios).Nuevo);

        var avisos = await db.Notificaciones.Where(n => n.Tipo == "pedido_web").ToListAsync();
        Assert.NotEmpty(avisos);
        Assert.All(avisos, n =>
        {
            Assert.Equal("Nuevo pedido de reparación desde la web", n.Titulo);
            Assert.Equal("Nuevo pedido de reparación desde la web: iPhone 13 Pro de Ana Pérez", n.Texto);
            Assert.Equal(orden.Id, n.EntidadId);
            Assert.Contains(orden.Id.ToString(), n.Enlace);
        });
    }

    [Fact]
    public async Task Sitio_web_trampa_y_formulario_muy_rapido_devuelven_202_sin_guardar_nada()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var http = api.Cliente();

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var ordenesAntes = await db.OrdenesReparacion.CountAsync();
        var clientesAntes = await db.Clientes.CountAsync();
        var dispositivosAntes = await db.Dispositivos.CountAsync();

        var conTrampa = await http.PostAsJsonAsync(Ruta, Valida(sitioWeb: "http://spam.test"));
        Assert.Equal(HttpStatusCode.Accepted, conTrampa.StatusCode);
        Assert.Single((await conTrampa.Content.ReadFromJsonAsync<JsonElement>()).EnumerateObject());

        var muyRapido = await http.PostAsJsonAsync(Ruta, Valida(abiertoHaceMs: 100));
        Assert.Equal(HttpStatusCode.Accepted, muyRapido.StatusCode);
        Assert.Single((await muyRapido.Content.ReadFromJsonAsync<JsonElement>()).EnumerateObject());

        Assert.Equal(ordenesAntes, await db.OrdenesReparacion.CountAsync());
        Assert.Equal(clientesAntes, await db.Clientes.CountAsync());
        Assert.Equal(dispositivosAntes, await db.Dispositivos.CountAsync());
        Assert.Empty(await db.Notificaciones.Where(n => n.Tipo == "pedido_web").ToListAsync());
    }

    [Fact]
    public async Task Tercer_pedido_pendiente_del_mismo_telefono_devuelve_409()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var http = api.Cliente();

        Assert.Equal(HttpStatusCode.Accepted, (await http.PostAsJsonAsync(Ruta, Valida())).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await http.PostAsJsonAsync(Ruta, Valida("3498-11-11-11"))).StatusCode);

        var respuesta = await http.PostAsJsonAsync(Ruta, Valida("+54 9 3498 111111"));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        var cuerpo = await CuerpoAsync(respuesta);
        Assert.Equal("pedido_pendiente", cuerpo.GetProperty("codigo").GetString());
        Assert.Equal("Ya tenemos pedidos tuyos pendientes. Escribinos por WhatsApp.", cuerpo.GetProperty("title").GetString());

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        Assert.Equal(2, await db.OrdenesReparacion.CountAsync());
    }

    [Fact]
    public async Task Cliente_existente_se_reutiliza_sin_modificar_sus_datos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var creado = await admin.PostAsJsonAsync(
            "/api/v1/clientes",
            new CrearClienteRequest("Cliente", "Original", "3498 111111", null, null, null, PermitirDuplicado: true));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);

        var respuesta = await api.Cliente().PostAsJsonAsync(Ruta, Valida());

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var cliente = await db.Clientes.SingleAsync();
        Assert.Equal("Cliente", cliente.Nombre);
        Assert.Equal("Original", cliente.Apellido);

        var orden = await db.OrdenesReparacion.Include(o => o.SolicitudWeb).SingleAsync();
        Assert.Equal("Ana", orden.SolicitudWeb!.Nombre);
        Assert.Equal("Pérez", orden.SolicitudWeb.Apellido);
        Assert.Equal(cliente.Id, orden.ClienteId);
    }

    [Fact]
    public async Task Datos_invalidos_devuelven_400_sin_crear_nada()
    {
        using var api = await TestApi.CrearAsync(postgres);

        var respuesta = await api.Cliente().PostAsJsonAsync(Ruta, Valida(telefono: "123"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("telefono_invalido", (await CuerpoAsync(respuesta)).GetProperty("codigo").GetString());
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        Assert.Equal(0, await db.OrdenesReparacion.CountAsync());
        Assert.Equal(0, await db.Clientes.CountAsync());
    }

    [Fact]
    public async Task Superar_limite_por_ip_devuelve_429_con_retry_after()
    {
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?>
        {
            ["PedidosWeb:PedidosPor10MinutosPorIp"] = "1",
            ["PedidosWeb:PedidosPorDiaPorIp"] = "1",
        });
        var http = api.Cliente();

        Assert.Equal(HttpStatusCode.Accepted, (await http.PostAsJsonAsync(Ruta, Valida())).StatusCode);

        var respuesta = await http.PostAsJsonAsync(Ruta, Valida("3498 222222"));

        Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
        Assert.True(respuesta.Headers.RetryAfter is not null);
        var cuerpo = await CuerpoAsync(respuesta);
        Assert.Equal("demasiados_pedidos", cuerpo.GetProperty("codigo").GetString());
        Assert.Equal("Hiciste demasiados pedidos. Esperá un momento y volvé a intentar.", cuerpo.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Filtro_plazo_vencido_devuelve_solo_las_ordenes_vencidas()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        var enPlazo = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, (await AyudasOrdenes.OrdenAsync(admin)).Id, EstadosDeReparacion.ListoParaRetirar);
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            foreach (var (id, dias) in new[] { (orden.Id, 31), (enPlazo.Id, 29) })
            {
                await db.Database.ExecuteSqlRawAsync(
                    "UPDATE ordenes_reparacion SET estado = {0}, plazo_retiro_desde = {1} WHERE id = {2}",
                    EstadosDeReparacion.ListoParaRetirar,
                    DateTimeOffset.UtcNow.AddDays(-dias),
                    id);
            }
        }

        var respuesta = await admin.GetAsync("/api/v1/reparaciones?plazoVencido=true");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        var items = cuerpo.GetProperty("items").EnumerateArray().ToList();
        Assert.Single(items);
        Assert.Equal(orden.Id, Guid.Parse(items[0].GetProperty("id").GetString()!));
        Assert.True(items[0].GetProperty("plazoVencido").GetBoolean());
    }
}
