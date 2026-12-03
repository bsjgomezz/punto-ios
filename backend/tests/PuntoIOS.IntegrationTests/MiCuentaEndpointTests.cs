using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Identidad.ObtenerSesion;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// S23.8: "Mi cuenta" del cliente contra PostgreSQL real: perfil, foto, vínculo con la ficha y respuesta al presupuesto.
/// Requiere la migración <c>PerfilDeCuentaCliente</c>.
/// </summary>
public class MiCuentaEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/mi-cuenta";
    private const string UidCliente = "uid-ana";

    /// <summary>PNG válido de 1x1 píxel (70 bytes).</summary>
    private static readonly byte[] Png =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x44, 0x41, 0x54, 0x78, 0xDA, 0x63, 0x64, 0x60, 0xF8, 0x5F,
        0x0F, 0x00, 0x02, 0x87, 0x01, 0x80, 0xEB, 0x47, 0xBA, 0x92, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45,
        0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
    ];

    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["Portal:ConsultasPorMinutoPorIp"] = "10000",
        ["Portal:ConsultasPorMinutoPorCodigo"] = "10000",
        ["Portal:IntentosInvalidosParaBloquear"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    /// <summary>Crea la cuenta de cliente (como lo hace el frontend al ingresar: GET /sesion) y devuelve su cliente HTTP.</summary>
    private static async Task<HttpClient> CuentaAsync(TestApi api, string uid = UidCliente, string email = "ana@x.com")
    {
        var http = api.Cliente(TestApi.CrearToken(uid, email));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        return http;
    }

    private static async Task<PerfilDto> PerfilAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<PerfilDto>())!;
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static Task<HttpResponseMessage> SubirFotoAsync(HttpClient http, byte[] bytes, string tipo = "image/png")
    {
        var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(bytes);
        archivo.Headers.ContentType = new MediaTypeHeaderValue(tipo);
        contenido.Add(archivo, "archivo", "perfil.png");
        return http.PutAsync($"{Ruta}/foto", contenido);
    }

    [Fact]
    public async Task Sin_token_responde_401_y_el_personal_sin_cuenta_de_cliente_recibe_404_cuenta_inexistente()
    {
        using var api = await CrearApiAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync($"{Ruta}/perfil")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await api.Cliente().PutAsJsonAsync($"{Ruta}/perfil", new PerfilRequest("Ana", "Pérez"))).StatusCode);

        var admin = api.ClienteAdministrador();
        Assert.IsType<SesionDto.Personal>(await SesionDtoPruebas.LeerAsync(admin.GetAsync("/api/v1/sesion")));
        var perfil = await admin.GetAsync($"{Ruta}/perfil");
        Assert.Equal(HttpStatusCode.NotFound, perfil.StatusCode);
        Assert.Equal("cuenta_inexistente", await CodigoAsync(perfil));
        var reparaciones = await admin.GetAsync($"{Ruta}/reparaciones");
        Assert.Equal(HttpStatusCode.NotFound, reparaciones.StatusCode);
        Assert.Equal("cuenta_inexistente", await CodigoAsync(reparaciones));
    }

    [Fact]
    public async Task Perfil_se_guarda_y_se_lee_y_el_nombre_de_Firebase_ya_no_lo_pisa()
    {
        using var api = await CrearApiAsync();
        var http = await CuentaAsync(api);

        var inicial = await PerfilAsync(await http.GetAsync($"{Ruta}/perfil"));
        Assert.Equal("ana@x.com", inicial.Email);
        Assert.Equal("Usuario de prueba", inicial.Nombre);
        Assert.Null(inicial.Apellido);
        Assert.False(inicial.TieneFoto);
        Assert.False(inicial.Vinculada);

        var guardado = await PerfilAsync(await http.PutAsJsonAsync(
            $"{Ruta}/perfil", new PerfilRequest(" Ana ", "Pérez", "3498 12-3456", "San Justo", "santa_fe")));
        Assert.Equal("Ana", guardado.Nombre);
        Assert.Equal("Pérez", guardado.Apellido);
        Assert.Equal("3498 12-3456", guardado.Telefono);
        Assert.Equal("San Justo", guardado.Localidad);
        Assert.Equal("santa_fe", guardado.Provincia);
        Assert.Equal("Santa Fe", guardado.ProvinciaNombre);

        // Un nuevo ingreso (GET /sesion con el nombre de Firebase) ya no pisa el nombre elegido.
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        Assert.Equal(guardado, await PerfilAsync(await http.GetAsync($"{Ruta}/perfil")));

        var invalido = await http.PutAsJsonAsync($"{Ruta}/perfil", new PerfilRequest("Ana", "Pérez", Provincia: "narnia"));
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        Assert.Equal("provincia_invalida", await CodigoAsync(invalido));
        var sinApellido = await http.PutAsJsonAsync($"{Ruta}/perfil", new PerfilRequest("Ana", " "));
        Assert.Equal("apellido_invalido", await CodigoAsync(sinApellido));

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var cuenta = await db.CuentasCliente.SingleAsync(c => c.FirebaseUid == UidCliente);
        Assert.NotNull(cuenta.PerfilEditadoEn);
        var auditoria = await db.Auditoria
            .Where(r => r.Entidad == EntidadesAuditadas.CuentaCliente && r.EntidadId == cuenta.Id)
            .ToListAsync();
        Assert.Equal("perfil_editado", Assert.Single(auditoria).Accion);
    }

    [Fact]
    public async Task Provincias_devuelve_el_catalogo_en_orden()
    {
        using var api = await CrearApiAsync();
        var http = await CuentaAsync(api);

        var provincias = (await http.GetFromJsonAsync<List<ProvinciaDto>>($"{Ruta}/provincias"))!;

        Assert.Equal(24, provincias.Count);
        Assert.Equal(new ProvinciaDto("buenos_aires", "Buenos Aires"), provincias[0]);
        Assert.Equal(new ProvinciaDto("tucuman", "Tucumán"), provincias[^1]);
    }

    [Fact]
    public async Task Foto_se_sube_se_sirve_con_cache_privada_y_se_quita()
    {
        using var api = await CrearApiAsync();
        var http = await CuentaAsync(api);

        var sinFoto = await http.GetAsync($"{Ruta}/foto");
        Assert.Equal(HttpStatusCode.NotFound, sinFoto.StatusCode);
        Assert.Equal("sin_foto", await CodigoAsync(sinFoto));

        var subida = await PerfilAsync(await SubirFotoAsync(http, Png));
        Assert.True(subida.TieneFoto);
        Assert.NotNull(subida.FotoVersion);

        var foto = await http.GetAsync($"{Ruta}/foto");
        Assert.Equal(HttpStatusCode.OK, foto.StatusCode);
        Assert.Equal("image/png", foto.Content.Headers.ContentType!.MediaType);
        Assert.True(foto.Headers.CacheControl!.Private);
        Assert.Equal((TimeSpan?)TimeSpan.FromSeconds(86400), foto.Headers.CacheControl.MaxAge);
        Assert.Equal(Png, await foto.Content.ReadAsByteArrayAsync());

        // Formato no admitido (aunque declare image/png): 400 foto_invalida.
        var invalida = await SubirFotoAsync(http, "no es una imagen"u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        Assert.Equal("foto_invalida", await CodigoAsync(invalida));

        var quitada = await PerfilAsync(await http.DeleteAsync($"{Ruta}/foto"));
        Assert.False(quitada.TieneFoto);
        Assert.Null(quitada.FotoVersion);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"{Ruta}/foto")).StatusCode);
    }

    [Fact]
    public async Task Vincular_con_un_codigo_real_muestra_las_reparaciones_y_permite_responder_el_presupuesto()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin, observaciones: "nota interna");
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var http = await CuentaAsync(api);

        var sinVincular = await http.GetAsync($"{Ruta}/reparaciones");
        Assert.Equal(HttpStatusCode.NotFound, sinVincular.StatusCode);
        Assert.Equal("sin_vincular", await CodigoAsync(sinVincular));

        var invalido = await http.PostAsJsonAsync($"{Ruta}/vincular", new VincularRequest("ABCD-EFGH"));
        Assert.Equal(HttpStatusCode.NotFound, invalido.StatusCode);
        Assert.Equal("codigo_invalido", await CodigoAsync(invalido));

        var vinculado = await PerfilAsync(await http.PostAsJsonAsync($"{Ruta}/vincular", new VincularRequest(codigo)));
        Assert.True(vinculado.Vinculada);
        Assert.Equal("Ana", vinculado.ClienteNombre);

        // Mismo cuerpo que el portal con el código.
        var reparaciones = await http.GetAsync($"{Ruta}/reparaciones");
        Assert.Equal(HttpStatusCode.OK, reparaciones.StatusCode);
        var portal = await AyudasPortal.ConsultarAsync(api.Cliente(), codigo);
        Assert.Equal(await portal.Content.ReadAsStringAsync(), await reparaciones.Content.ReadAsStringAsync());

        // Otra cuenta no puede vincular la misma ficha.
        var otra = await CuentaAsync(api, "uid-otra", "otra@x.com");
        var repetida = await otra.PostAsJsonAsync($"{Ruta}/vincular", new VincularRequest(codigo));
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
        Assert.Equal("cliente_ya_vinculado", await CodigoAsync(repetida));

        // Responder el presupuesto desde la cuenta, sin código.
        var respuesta = await http.PostAsJsonAsync(
            $"{Ruta}/presupuesto/respuesta", new RespuestaPresupuestoCuentaRequest(orden.Numero, 1, true));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var dto = (await respuesta.Content.ReadFromJsonAsync<PortalDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
        Assert.Equal("aprobado", Assert.Single(dto.Reparaciones).Estado);

        // Repetir es idempotente; la contraria, 409.
        Assert.Equal(
            HttpStatusCode.OK,
            (await http.PostAsJsonAsync($"{Ruta}/presupuesto/respuesta", new RespuestaPresupuestoCuentaRequest(orden.Numero, 1, true)))
                .StatusCode);
        var contraria = await http.PostAsJsonAsync(
            $"{Ruta}/presupuesto/respuesta", new RespuestaPresupuestoCuentaRequest(orden.Numero, 1, false));
        Assert.Equal(HttpStatusCode.Conflict, contraria.StatusCode);
        Assert.Equal("presupuesto_ya_respondido", await CodigoAsync(contraria));
        var inexistente = await http.PostAsJsonAsync(
            $"{Ruta}/presupuesto/respuesta", new RespuestaPresupuestoCuentaRequest(orden.Numero + 1000, 1, true));
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("orden_inexistente", await CodigoAsync(inexistente));

        // El personal ve una sola respuesta, con canal "cuenta".
        var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);
        var respondido = Assert.Single(historial, h => h.Accion == AccionesAuditadas.PresupuestoRespondido);
        Assert.Null(respondido.UsuarioId);
        Assert.Contains(new CambioDeCampo("canal", null, "cuenta"), respondido.Cambios);

        // Desvincular deja la cuenta como al principio.
        var desvinculado = await PerfilAsync(await http.DeleteAsync($"{Ruta}/vincular"));
        Assert.False(desvinculado.Vinculada);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"{Ruta}/reparaciones")).StatusCode);
    }

    [Fact]
    public async Task Las_escrituras_comparten_el_limite_por_ip_de_la_seccion_MiCuenta()
    {
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?>
        {
            ["MiCuenta:EscriturasPorMinutoPorIp"] = "2",
        });
        var http = await CuentaAsync(api);

        Assert.Equal(HttpStatusCode.OK, (await http.PutAsJsonAsync($"{Ruta}/perfil", new PerfilRequest("Ana", "Pérez"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.DeleteAsync($"{Ruta}/foto")).StatusCode);
        var tercera = await http.PutAsJsonAsync($"{Ruta}/perfil", new PerfilRequest("Ana", "Pérez"));

        Assert.Equal(HttpStatusCode.TooManyRequests, tercera.StatusCode);
        Assert.Equal("demasiadas_consultas", await CodigoAsync(tercera));
        Assert.NotNull(tercera.Headers.RetryAfter);

        // Las lecturas no cuentan.
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"{Ruta}/perfil")).StatusCode);
    }
}
