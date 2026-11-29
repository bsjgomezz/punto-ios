using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Clientes.SeguimientoCliente;
using PuntoIOS.Application.Features.Dispositivos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>Ayudas compartidas por las pruebas del portal: arman datos con la API del personal y consultan sin token.</summary>
internal static class AyudasPortal
{
    public const string Ruta = "/api/v1/portal/consulta";

    private static int _contadorDeTelefonos;

    public static async Task<ClienteDto> CrearClienteAsync(
        HttpClient admin, string nombre = "Ana", string apellido = "Pérez", string? email = null, string? direccion = null,
        string? observaciones = null, string? telefono = null)
    {
        var respuesta = await admin.PostAsJsonAsync(
            "/api/v1/clientes",
            new CrearClienteRequest(
                nombre, apellido, telefono ?? $"3498 4444{Interlocked.Increment(ref _contadorDeTelefonos):D2}", email, direccion,
                observaciones));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ClienteDto>())!;
    }

    public static async Task<DispositivoDto> CrearEquipoAsync(HttpClient admin, Guid clienteId, string? imei = null)
    {
        var respuesta = await admin.PostAsJsonAsync(
            $"/api/v1/clientes/{clienteId}/dispositivos",
            new CrearDispositivoRequest("Apple", "iPhone 13", "128 GB", "Negro", imei, null));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<DispositivoDto>())!;
    }

    public static async Task<string> GenerarCodigoAsync(HttpClient admin, Guid clienteId)
    {
        var respuesta = await admin.PostAsync($"/api/v1/clientes/{clienteId}/seguimiento", null);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CodigoSeguimientoDto>())!.Codigo;
    }

    public static Task<HttpResponseMessage> ConsultarAsync(HttpClient anonimo, string? codigo) =>
        anonimo.PostAsJsonAsync(Ruta, new ConsultaPortalRequest(codigo));

    public static async Task<string?> CodigoDeErrorAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    /// <summary>Cache-Control: no-store y Referrer-Policy: no-referrer, en éxitos y en errores.</summary>
    public static void AssertEncabezadosPrivados(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.Headers.CacheControl?.NoStore, "Falta Cache-Control: no-store.");
        Assert.Equal("no-referrer", Assert.Single(respuesta.Headers.GetValues("Referrer-Policy")));
    }
}

/// <summary>
/// Portal con límites altos: acá se prueba el contenido y el comportamiento, no los cupos (que tienen su propia clase,
/// <see cref="PortalLimitesEndpointTests"/>, con los valores por defecto).
/// </summary>
public class PortalEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["Portal:ConsultasPorMinutoPorIp"] = "10000",
        ["Portal:ConsultasPorMinutoPorCodigo"] = "10000",
        ["Portal:IntentosInvalidosParaBloquear"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    /// <summary>
    /// Cuerpo del 404 sin <c>traceId</c>: ese campo lo agrega ASP.NET a los ProblemDetails, cambia en cada solicitud y no
    /// depende del código consultado, así que no sirve para distinguir casos. Todo lo demás tiene que ser idéntico.
    /// </summary>
    private static async Task<string> CuerpoSinTraceIdAsync(HttpResponseMessage respuesta)
    {
        var cuerpo = JsonNode.Parse(await respuesta.Content.ReadAsStringAsync())!.AsObject();
        cuerpo.Remove("traceId");
        return cuerpo.ToJsonString();
    }

    /// <summary>Encabezados de la respuesta salvo los que varían por solicitud y no por el código (Date, Content-Length).</summary>
    private static string Encabezados(HttpResponseMessage respuesta) =>
        string.Join(
            "\n",
            respuesta.Headers.Concat(respuesta.Content.Headers)
                .Where(h => h.Key is not ("Date" or "Content-Length"))
                .OrderBy(h => h.Key, StringComparer.OrdinalIgnoreCase)
                .Select(h => $"{h.Key}: {string.Join(",", h.Value)}"));

    [Fact]
    public async Task Sin_autenticacion_devuelve_los_datos_del_cliente_con_encabezados_privados()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var equipo = await AyudasPortal.CrearEquipoAsync(admin, ana.Id, "490154203237518");
        var creada = await admin.PostAsJsonAsync(
            "/api/v1/reparaciones", new RecibirEquipoRequest(ana.Id, equipo.Id, null, "No carga", ["conector_carga"]));
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        // Como lo escribiría el cliente: en minúsculas y con guiones.
        var respuesta = await AyudasPortal.ConsultarAsync(anonimo, CodigoSeguimiento.Formatear(codigo).ToLowerInvariant());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        AyudasPortal.AssertEncabezadosPrivados(respuesta);
        var portal = (await respuesta.Content.ReadFromJsonAsync<PortalDto>())!;
        Assert.Equal("Ana", portal.Nombre);
        Assert.Equal(new EquipoPortalDto("Apple", "iPhone 13", "128 GB", "Negro", "7518"), Assert.Single(portal.Equipos));
        var reparacion = Assert.Single(portal.Reparaciones);
        Assert.Equal("recibido", reparacion.Estado);
        Assert.True(reparacion.Activa);
        Assert.Equal("No carga", reparacion.ProblemaInformado);
        Assert.Equal(new[] { "conector_carga" }, reparacion.TiposReparacion);
        Assert.Equal(equipo.Marca, reparacion.Equipo.Marca);
        Assert.Null(reparacion.Presupuesto);
        Assert.Null(reparacion.EntregadoEn);
    }

    [Fact]
    public async Task Un_cliente_sin_reparaciones_recibe_listas_vacias()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);

        var respuesta = await AyudasPortal.ConsultarAsync(api.Cliente(), codigo);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var portal = (await respuesta.Content.ReadFromJsonAsync<PortalDto>())!;
        Assert.Empty(portal.Equipos);
        Assert.Empty(portal.Reparaciones);
    }

    [Fact]
    public async Task Al_regenerar_el_codigo_el_viejo_deja_de_funcionar_y_el_nuevo_funciona()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var viejo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var nuevo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        var conViejo = await AyudasPortal.ConsultarAsync(anonimo, viejo);
        Assert.Equal(HttpStatusCode.NotFound, conViejo.StatusCode);
        Assert.Equal("codigo_invalido", await AyudasPortal.CodigoDeErrorAsync(conViejo));
        AyudasPortal.AssertEncabezadosPrivados(conViejo);

        Assert.Equal(HttpStatusCode.OK, (await AyudasPortal.ConsultarAsync(anonimo, nuevo)).StatusCode);
    }

    [Fact]
    public async Task Formato_roto_codigo_inexistente_y_codigo_viejo_responden_exactamente_lo_mismo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var viejo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        // El inexistente tiene formato y dígitos de control válidos: solo se distingue consultando la base.
        var inexistente = CodigoSeguimiento.Generar();
        Assert.True(CodigoSeguimiento.EsValido(inexistente));

        var respuestas = new[]
        {
            await AyudasPortal.ConsultarAsync(anonimo, "ABCD-1234"),
            await AyudasPortal.ConsultarAsync(anonimo, inexistente),
            await AyudasPortal.ConsultarAsync(anonimo, viejo),
        };

        foreach (var respuesta in respuestas)
        {
            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
            AyudasPortal.AssertEncabezadosPrivados(respuesta);
        }

        var cuerpos = new List<string>();
        foreach (var respuesta in respuestas)
        {
            cuerpos.Add(await CuerpoSinTraceIdAsync(respuesta));
        }

        Assert.Equal(cuerpos[0], cuerpos[1]);
        Assert.Equal(cuerpos[0], cuerpos[2]);
        Assert.Equal(Encabezados(respuestas[0]), Encabezados(respuestas[1]));
        Assert.Equal(Encabezados(respuestas[0]), Encabezados(respuestas[2]));

        var cuerpo = JsonNode.Parse(cuerpos[0])!;
        Assert.Equal("codigo_invalido", (string?)cuerpo["codigo"]);
        Assert.Equal("El código no es válido o ya no está vigente.", (string?)cuerpo["title"]);
        Assert.Equal(404, (int?)cuerpo["status"]);
    }

    [Fact]
    public async Task Un_cuerpo_sin_codigo_tambien_es_codigo_invalido()
    {
        using var api = await CrearApiAsync();

        var respuesta = await AyudasPortal.ConsultarAsync(api.Cliente(), null);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("codigo_invalido", await AyudasPortal.CodigoDeErrorAsync(respuesta));
    }

    [Fact]
    public async Task El_json_real_no_contiene_datos_privados()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("tecnico.marcador@x.com", RolesDeSistema.TecnicoId);
        var tecnico = (await admin.GetFromJsonAsync<List<UsuarioResumen>>("/api/v1/reparaciones/tecnicos"))!
            .Single(t => t.Nombre == "tecnico.marcador@x.com");
        var marta = await AyudasPortal.CrearClienteAsync(
            admin, "Marta", "ApellidoMarcador", "correo.marcador@x.com", "DireccionMarcador", "ObservacionMarcador", "3498 778899");
        var equipo = await AyudasPortal.CrearEquipoAsync(admin, marta.Id, "490154203237518");
        var creada = await admin.PostAsJsonAsync(
            "/api/v1/reparaciones",
            new RecibirEquipoRequest(
                marta.Id, equipo.Id, null, "No carga", ["conector_carga"], null, tecnico.Id, null, "pin", "864213"));
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var orden = (await creada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        var ruta = $"/api/v1/reparaciones/{orden.Id}";

        var datos = await admin.PutAsJsonAsync(
            $"{ruta}/datos-tecnicos",
            new ActualizarDatosTecnicosRequest(
                "PruebasMarcador", "DiagnosticoMarcador", "MedicionesMarcador", ["ComponenteMarcador"], "TrabajoMarcador",
                "NotasInternasMarcador"));
        Assert.Equal(HttpStatusCode.OK, datos.StatusCode);

        async Task LlevarAsync(params string[] estados)
        {
            foreach (var estado in estados)
            {
                Assert.Equal(
                    HttpStatusCode.OK, (await admin.PostAsJsonAsync($"{ruta}/estado", new CambiarEstadoRequest(estado))).StatusCode);
            }
        }

        await LlevarAsync("en_pruebas", "en_diagnostico", "esperando_presupuesto");
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync(
                $"{ruta}/presupuestos",
                new CrearVersionPresupuestoRequest(
                [
                    await AyudasProveedores.RepuestoAsync(admin, "Conector de carga", 8000m, "MarcaMarcador", "CalidadMarcador"),
                ]))).StatusCode);
        await LlevarAsync("esperando_aprobacion");
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{ruta}/presupuestos/respuesta", new ResponderPresupuestoRequest(true))).StatusCode);
        await LlevarAsync("en_reparacion", "reparacion_completada", "listo_para_retirar");
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{ruta}/entrega", new EntregarOrdenRequest("45_dias", 12345.67m, "tarjeta_credito")))
                .StatusCode);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, marta.Id);

        var respuesta = await AyudasPortal.ConsultarAsync(api.Cliente(), codigo);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var json = await respuesta.Content.ReadAsStringAsync();
        string[] marcadores =
        [
            "ApellidoMarcador", "778899", "correo.marcador", "DireccionMarcador", "ObservacionMarcador", "490154203237518",
            "PruebasMarcador", "DiagnosticoMarcador", "MedicionesMarcador", "ComponenteMarcador", "TrabajoMarcador",
            "NotasInternasMarcador", "tecnico.marcador", "864213", "12345.67", "45_dias", "tarjeta_credito",
            TestApi.EmailAdministrador, codigo, CodigoSeguimiento.Huella(codigo), "MarcaMarcador", "CalidadMarcador",
            AyudasProveedores.NombrePorDefecto,
            marta.Id.ToString(), equipo.Id.ToString(), orden.Id.ToString(), tecnico.Id.ToString(),
        ];
        foreach (var marcador in marcadores)
        {
            Assert.DoesNotContain(marcador, json, StringComparison.OrdinalIgnoreCase);
        }

        string[] camposProhibidos =
        [
            "\"id\"", "\"clienteId\"", "\"apellido\"", "\"telefono\"", "\"email\"", "\"direccion\"", "\"tecnico\"",
            "\"imeiSerie\"", "\"imeiSerieEnmascarado\"", "\"notasInternas\"", "\"diagnostico\":", "\"pruebas\"",
            "\"mediciones\"", "\"trabajoRealizado\"", "\"montoCobrado\"", "\"metodoPago\"", "\"garantiaCodigo\"",
            "\"creadoPor\"", "\"respondidoPor\"", "\"desbloqueoTipo\"", "\"checklist\"", "\"calidad\"", "\"proveedorId\"",
            "\"proveedorNombre\"",
        ];
        foreach (var campo in camposProhibidos)
        {
            Assert.DoesNotContain(campo, json, StringComparison.OrdinalIgnoreCase);
        }

        var portal = JsonSerializer.Deserialize<PortalDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal("Marta", portal.Nombre);
        Assert.Equal("7518", Assert.Single(portal.Equipos).ImeiUltimosDigitos);
        var reparacion = Assert.Single(portal.Reparaciones);
        Assert.Equal("entregado", reparacion.Estado);
        Assert.False(reparacion.Activa);
        Assert.NotNull(reparacion.EntregadoEn);
        Assert.Equal("aprobado", reparacion.Presupuesto!.Estado);
        Assert.Equal(8000m, reparacion.Presupuesto.Total);
    }

    [Fact]
    public async Task Los_endpoints_del_personal_siguen_exigiendo_autenticacion()
    {
        using var api = await CrearApiAsync();
        var anonimo = api.Cliente();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/v1/clientes")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/v1/reparaciones")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonimo.PostAsync($"/api/v1/clientes/{Guid.NewGuid()}/seguimiento/consultar", null)).StatusCode);
    }
}

/// <summary>
/// Cupos y bloqueo con los valores por defecto (5 consultas por minuto por IP, bloqueo al 3.er código inválido). Cada
/// prueba crea su propia API, así que el control de intentos (singleton) arranca vacío. En el servidor de pruebas no hay
/// IP remota: todas las solicitudes comparten la clave "desconocida", que se trata como una IP más.
/// </summary>
public class PortalLimitesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Tres_codigos_invalidos_bloquean_la_ip_aunque_despues_traiga_un_codigo_valido()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        for (var i = 0; i < 3; i++)
        {
            var invalida = await AyudasPortal.ConsultarAsync(anonimo, CodigoSeguimiento.Generar());
            Assert.Equal(HttpStatusCode.NotFound, invalida.StatusCode);
        }

        var bloqueada = await AyudasPortal.ConsultarAsync(anonimo, codigo);

        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
        Assert.Equal("demasiados_intentos", await AyudasPortal.CodigoDeErrorAsync(bloqueada));
        var reintentar = bloqueada.Headers.RetryAfter?.Delta;
        Assert.NotNull(reintentar);
        Assert.True(reintentar > TimeSpan.Zero);
        Assert.True(reintentar <= TimeSpan.FromMinutes(1));
        AyudasPortal.AssertEncabezadosPrivados(bloqueada);
    }

    [Fact]
    public async Task La_sexta_consulta_del_minuto_desde_la_misma_ip_responde_429()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await AyudasPortal.ConsultarAsync(anonimo, codigo)).StatusCode);
        }

        var sexta = await AyudasPortal.ConsultarAsync(anonimo, codigo);

        Assert.Equal(HttpStatusCode.TooManyRequests, sexta.StatusCode);
        Assert.True(sexta.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        AyudasPortal.AssertEncabezadosPrivados(sexta);
    }
}
