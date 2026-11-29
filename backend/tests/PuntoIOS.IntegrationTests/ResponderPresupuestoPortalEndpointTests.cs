using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.IntegrationTests;

/// <summary>Ayudas de las pruebas de la respuesta al presupuesto desde el portal.</summary>
internal static class AyudasRespuestaPortal
{
    public const string Ruta = "/api/v1/portal/presupuesto/respuesta";
    public const string Reparaciones = "/api/v1/reparaciones";

    public static Task<HttpResponseMessage> ResponderAsync(
        HttpClient anonimo, string? codigo, long? numeroOrden, int? version, bool? aprobado) =>
        anonimo.PostAsJsonAsync(Ruta, new RespuestaPresupuestoPortalRequest(codigo, numeroOrden, version, aprobado));

    /// <summary>
    /// Orden nueva del cliente llevada por la API del personal hasta "esperando_aprobacion" con la versión 1 del
    /// presupuesto sin responder. No genera código: hacerlo una sola vez por cliente (generar otro invalida el anterior).
    /// </summary>
    public static async Task<OrdenReparacionDto> OrdenEsperandoAprobacionAsync(HttpClient admin, Guid clienteId)
    {
        var equipo = await AyudasPortal.CrearEquipoAsync(admin, clienteId);
        var creada = await admin.PostAsJsonAsync(
            Reparaciones, new RecibirEquipoRequest(clienteId, equipo.Id, null, "Pantalla rota", ["pantalla"]));
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var orden = (await creada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.IniciarDiagnosticoAsync(admin, orden.Id)).StatusCode);
        var presupuesto = await admin.PostAsJsonAsync(
            $"{Reparaciones}/{orden.Id}/presupuestos",
            new CrearVersionPresupuestoRequest(
                [await AyudasProveedores.RepuestoAsync(admin, "Pantalla OLED", 15000m), new("Cambio de pantalla", "mano_obra", 2500.50m)],
                Enviar: true));
        Assert.Equal(HttpStatusCode.OK, presupuesto.StatusCode);
        Assert.Equal("esperando_aprobacion", (await presupuesto.Content.ReadFromJsonAsync<OrdenReparacionDto>())!.Estado);
        return orden;
    }

    public static async Task<OrdenReparacionDto> OrdenAsync(HttpClient admin, Guid ordenId) =>
        (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Reparaciones}/{ordenId}"))!;

    public static async Task<IReadOnlyList<RegistroHistorialDto>> HistorialAsync(HttpClient admin, Guid ordenId) =>
        (await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Reparaciones}/{ordenId}/historial?pageSize=100"))!.Items;

    /// <summary>Cuerpo de un ProblemDetails sin <c>traceId</c> (cambia en cada solicitud; todo lo demás tiene que coincidir).</summary>
    public static async Task<string> CuerpoSinTraceIdAsync(HttpResponseMessage respuesta)
    {
        var cuerpo = JsonNode.Parse(await respuesta.Content.ReadAsStringAsync())!.AsObject();
        cuerpo.Remove("traceId");
        return cuerpo.ToJsonString();
    }

    /// <summary>Encabezados de la respuesta salvo los que varían por solicitud (Date, Content-Length).</summary>
    public static string Encabezados(HttpResponseMessage respuesta) =>
        string.Join(
            "\n",
            respuesta.Headers.Concat(respuesta.Content.Headers)
                .Where(h => h.Key is not ("Date" or "Content-Length"))
                .OrderBy(h => h.Key, StringComparer.OrdinalIgnoreCase)
                .Select(h => $"{h.Key}: {string.Join(",", h.Value)}"));
}

/// <summary>
/// Respuesta al presupuesto desde el portal con límites altos: acá se prueban el flujo, la idempotencia y la
/// concurrencia real contra PostgreSQL (muchas solicitudes simultáneas desde la misma "IP" del servidor de pruebas). Los
/// 429 con los valores por defecto están en <see cref="ResponderPresupuestoPortalLimitesEndpointTests"/>.
/// </summary>
public class ResponderPresupuestoPortalEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["Portal:ConsultasPorMinutoPorIp"] = "10000",
        ["Portal:ConsultasPorMinutoPorCodigo"] = "10000",
        ["Portal:IntentosInvalidosParaBloquear"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    [Fact]
    public async Task Aprobar_sin_autenticacion_aplica_la_respuesta_y_el_personal_la_ve_como_respondida_desde_el_portal()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();
        var antes = DateTimeOffset.UtcNow;

        var respuesta = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true);

        var despues = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        AyudasPortal.AssertEncabezadosPrivados(respuesta);
        var json = await respuesta.Content.ReadAsStringAsync();
        var portal = JsonSerializer.Deserialize<PortalDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var reparacion = Assert.Single(portal.Reparaciones);
        Assert.Equal(orden.Numero, reparacion.Numero);
        Assert.Equal("aprobado", reparacion.Estado);
        Assert.Equal("aprobado", reparacion.Presupuesto!.Estado);
        Assert.Equal(1, reparacion.Presupuesto.Numero);
        Assert.InRange(reparacion.Presupuesto.RespondidoEn!.Value, antes.AddSeconds(-1), despues.AddSeconds(1));

        // Exactamente lo mismo que devuelve la consulta.
        var consulta = await AyudasPortal.ConsultarAsync(anonimo, codigo);
        Assert.Equal(json, await consulta.Content.ReadAsStringAsync());

        // Vista del personal.
        var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
        Assert.Equal("aprobado", leida.Estado);
        var vigente = leida.PresupuestoVigente!;
        Assert.True(vigente.RespuestaAprobada);
        Assert.Null(vigente.RespondidoPor);
        Assert.True(vigente.RespondidoDesdePortal);
        Assert.Equal(reparacion.Presupuesto.RespondidoEn, vigente.RespondidoEn);
        var version = Assert.Single(
            (await admin.GetFromJsonAsync<List<VersionDePresupuestoDto>>($"{AyudasRespuestaPortal.Reparaciones}/{orden.Id}/presupuestos"))!);
        Assert.True(version.RespondidoDesdePortal);
        Assert.Null(version.RespondidoPor);

        var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);
        var respondido = Assert.Single(historial, h => h.Accion == AccionesAuditadas.PresupuestoRespondido);
        Assert.Null(respondido.UsuarioId);
        Assert.Null(respondido.Usuario);
        Assert.Equal(
            [
                new CambioDeCampo("version_presupuesto", null, "1"),
                new CambioDeCampo("respuesta", null, "aprobado"),
                new CambioDeCampo("canal", null, "portal"),
            ],
            respondido.Cambios);
        var cambioDeEstado = Assert.Single(
            historial,
            h => h.Accion == AccionesAuditadas.EstadoCambiado
                && h.Cambios.SequenceEqual(new[] { new CambioDeCampo("estado", "esperando_aprobacion", "aprobado") }));
        Assert.Null(cambioDeEstado.UsuarioId);
    }

    [Fact]
    public async Task Rechazar_pasa_la_orden_a_devolucion_sin_reparar()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);

        var respuesta = await AyudasRespuestaPortal.ResponderAsync(api.Cliente(), codigo, orden.Numero, 1, false);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var portal = (await respuesta.Content.ReadFromJsonAsync<PortalDto>())!;
        Assert.Equal("rechazado", Assert.Single(portal.Reparaciones).Presupuesto!.Estado);
        var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
        Assert.Equal("devolucion_sin_reparar", leida.Estado);
        Assert.NotNull(leida.PlazoRetiroDesde);
        Assert.False(leida.PresupuestoVigente!.RespuestaAprobada);
        Assert.True(leida.PresupuestoVigente.RespondidoDesdePortal);
        Assert.Contains(
            await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id),
            h => h.Accion == AccionesAuditadas.EstadoCambiado
                && h.Cambios.SequenceEqual(new[] { new CambioDeCampo("estado", "esperando_aprobacion", "devolucion_sin_reparar") }));
    }

    [Fact]
    public async Task Repetir_la_misma_respuesta_es_idempotente_y_la_contraria_da_conflicto_sin_tocar_el_historial()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();
        var primera = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true);
        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);
        var respondidoEn = (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).PresupuestoVigente!.RespondidoEn;

        var repetida = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true);
        var contraria = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, false);

        Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);
        Assert.Equal(await primera.Content.ReadAsStringAsync(), await repetida.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, contraria.StatusCode);
        Assert.Equal("presupuesto_ya_respondido", await AyudasPortal.CodigoDeErrorAsync(contraria));
        AyudasPortal.AssertEncabezadosPrivados(contraria);

        Assert.Equal(historial.Count, (await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id)).Count);
        var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
        Assert.Equal("aprobado", leida.Estado);
        Assert.True(leida.PresupuestoVigente!.RespuestaAprobada);
        Assert.Equal(respondidoEn, leida.PresupuestoVigente.RespondidoEn);
    }

    [Fact]
    public async Task Si_la_respondio_el_personal_la_misma_respuesta_desde_el_portal_es_idempotente()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var personal = await admin.PostAsJsonAsync(
            $"{AyudasRespuestaPortal.Reparaciones}/{orden.Id}/presupuestos/respuesta", new ResponderPresupuestoRequest(true));
        Assert.Equal(HttpStatusCode.OK, personal.StatusCode);
        Assert.False((await personal.Content.ReadFromJsonAsync<OrdenReparacionDto>())!.PresupuestoVigente!.RespondidoDesdePortal);
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.TerminarAsync(admin, orden.Id)).StatusCode);
        var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);

        var misma = await AyudasRespuestaPortal.ResponderAsync(api.Cliente(), codigo, orden.Numero, 1, true);

        Assert.Equal(HttpStatusCode.OK, misma.StatusCode);
        Assert.Equal("listo_para_retirar", Assert.Single((await misma.Content.ReadFromJsonAsync<PortalDto>())!.Reparaciones).Estado);
        Assert.Equal(historial.Count, (await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id)).Count);
        var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
        Assert.NotNull(leida.PresupuestoVigente!.RespondidoPor);
        Assert.False(leida.PresupuestoVigente.RespondidoDesdePortal);
    }

    [Fact]
    public async Task Responder_una_version_vieja_despues_de_que_el_taller_creo_otra_da_presupuesto_desactualizado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        // El cliente mira la versión 1 mientras el taller crea y envía la 2 (la orden sigue esperando aprobación). Un
        // borrador no la desactualiza: recién al enviarse el cliente pasa a responder la nueva.
        var nueva = await admin.PostAsJsonAsync(
            $"{AyudasRespuestaPortal.Reparaciones}/{orden.Id}/presupuestos",
            new CrearVersionPresupuestoRequest([await AyudasProveedores.RepuestoAsync(admin, "Pantalla genérica", 9000m)]));
        Assert.Equal(HttpStatusCode.OK, nueva.StatusCode);
        var portalConBorrador = await AyudasPortal.ConsultarAsync(anonimo, codigo);
        Assert.Equal(
            1, Assert.Single((await portalConBorrador.Content.ReadFromJsonAsync<PortalDto>())!.Reparaciones).Presupuesto!.Numero);
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.EnviarPresupuestoAsync(admin, orden.Id)).StatusCode);

        var vieja = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true);

        Assert.Equal(HttpStatusCode.Conflict, vieja.StatusCode);
        Assert.Equal("presupuesto_desactualizado", await AyudasPortal.CodigoDeErrorAsync(vieja));
        Assert.Equal(
            "El presupuesto cambió. Actualizá la página para ver el nuevo antes de responder.",
            JsonNode.Parse(await vieja.Content.ReadAsStringAsync())!["title"]!.GetValue<string>());
        var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
        Assert.Equal("esperando_aprobacion", leida.Estado);
        Assert.Null(leida.PresupuestoVigente!.RespuestaAprobada);

        var vigente = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 2, true);
        Assert.Equal(HttpStatusCode.OK, vigente.StatusCode);
        Assert.Equal(2, Assert.Single((await vigente.Content.ReadFromJsonAsync<PortalDto>())!.Reparaciones).Presupuesto!.Numero);
    }

    [Fact]
    public async Task Una_orden_de_otro_cliente_responde_exactamente_igual_que_un_numero_inexistente()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var beto = await AyudasPortal.CrearClienteAsync(admin, "Beto", "Gómez");
        await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var deBeto = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, beto.Id);
        var codigoDeAna = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        var ajena = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigoDeAna, deBeto.Numero, 1, true);
        var inexistente = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigoDeAna, 999_999, 1, true);

        Assert.Equal(HttpStatusCode.NotFound, ajena.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("orden_inexistente", await AyudasPortal.CodigoDeErrorAsync(ajena));
        Assert.Equal(
            await AyudasRespuestaPortal.CuerpoSinTraceIdAsync(ajena), await AyudasRespuestaPortal.CuerpoSinTraceIdAsync(inexistente));
        Assert.Equal(AyudasRespuestaPortal.Encabezados(ajena), AyudasRespuestaPortal.Encabezados(inexistente));
        AyudasPortal.AssertEncabezadosPrivados(ajena);

        var leida = await AyudasRespuestaPortal.OrdenAsync(admin, deBeto.Id);
        Assert.Equal("esperando_aprobacion", leida.Estado);
        Assert.Null(leida.PresupuestoVigente!.RespuestaAprobada);
    }

    [Fact]
    public async Task Un_codigo_invalido_responde_el_mismo_404_uniforme_que_la_consulta()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();
        var inexistente = CodigoSeguimiento.Generar();

        var respuesta = await AyudasRespuestaPortal.ResponderAsync(anonimo, inexistente, orden.Numero, 1, true);
        var consulta = await AyudasPortal.ConsultarAsync(anonimo, inexistente);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("codigo_invalido", await AyudasPortal.CodigoDeErrorAsync(respuesta));
        Assert.Equal(
            await AyudasRespuestaPortal.CuerpoSinTraceIdAsync(consulta), await AyudasRespuestaPortal.CuerpoSinTraceIdAsync(respuesta));
        AyudasPortal.AssertEncabezadosPrivados(respuesta);
        Assert.Equal("esperando_aprobacion", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);
    }

    [Fact]
    public async Task Datos_faltantes_o_invalidos_dan_400_solicitud_invalida()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        var respuestas = new[]
        {
            await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, 0, 1, true),
            await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 0, true),
            await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, null),
            await anonimo.PostAsync(AyudasRespuestaPortal.Ruta, new StringContent("{}", Encoding.UTF8, "application/json")),
            await anonimo.PostAsync(AyudasRespuestaPortal.Ruta, new StringContent(string.Empty, Encoding.UTF8, "application/json")),
        };

        foreach (var respuesta in respuestas)
        {
            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            Assert.Equal("solicitud_invalida", await AyudasPortal.CodigoDeErrorAsync(respuesta));
            AyudasPortal.AssertEncabezadosPrivados(respuesta);
        }

        Assert.Equal("esperando_aprobacion", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);
    }

    /// <summary>
    /// Concurrencia real: muchas solicitudes simultáneas sobre la misma orden, mezclando aprobar y rechazar. Gana una sola
    /// respuesta; las que piden lo mismo que la ganadora reciben 200 (idempotencia) y las contrarias 409. Queda una sola
    /// escritura: un solo registro "presupuesto_respondido" y un solo cambio de estado desde "esperando_aprobacion".
    /// Se repite con varias órdenes para aumentar la chance de que las solicitudes realmente se crucen.
    /// </summary>
    [Fact]
    public async Task Respuestas_opuestas_simultaneas_dejan_exactamente_una_ganadora()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var ordenes = new List<OrdenReparacionDto>();
        for (var i = 0; i < 3; i++)
        {
            ordenes.Add(await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id));
        }

        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        foreach (var orden in ordenes)
        {
            var pedidos = Enumerable.Range(0, 10).Select(i => i % 2 == 0).ToList();

            var respuestas = await Task.WhenAll(
                pedidos.Select(aprobado => AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, aprobado)));

            var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
            var ganadora = leida.PresupuestoVigente!.RespuestaAprobada;
            Assert.NotNull(ganadora);
            Assert.True(leida.PresupuestoVigente.RespondidoDesdePortal);
            Assert.Equal(ganadora.Value ? "aprobado" : "devolucion_sin_reparar", leida.Estado);

            for (var i = 0; i < pedidos.Count; i++)
            {
                if (pedidos[i] == ganadora.Value)
                {
                    Assert.Equal(HttpStatusCode.OK, respuestas[i].StatusCode);
                    var portal = (await respuestas[i].Content.ReadFromJsonAsync<PortalDto>())!;
                    var presupuesto = portal.Reparaciones.Single(r => r.Numero == orden.Numero).Presupuesto!;
                    Assert.Equal(ganadora.Value ? "aprobado" : "rechazado", presupuesto.Estado);
                }
                else
                {
                    Assert.Equal(HttpStatusCode.Conflict, respuestas[i].StatusCode);
                    Assert.Equal("presupuesto_ya_respondido", await AyudasPortal.CodigoDeErrorAsync(respuestas[i]));
                }
            }

            var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);
            Assert.Single(historial, h => h.Accion == AccionesAuditadas.PresupuestoRespondido);
            Assert.Single(
                historial,
                h => h.Accion == AccionesAuditadas.EstadoCambiado && h.Cambios.Any(c => c.Anterior == "esperando_aprobacion"));
        }
    }

    [Fact]
    public async Task Aprobaciones_simultaneas_responden_todas_200_con_una_sola_escritura()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var ordenes = new List<OrdenReparacionDto>();
        for (var i = 0; i < 2; i++)
        {
            ordenes.Add(await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id));
        }

        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        foreach (var orden in ordenes)
        {
            var respuestas = await Task.WhenAll(
                Enumerable.Range(0, 8).Select(_ => AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true)));

            Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            var cuerpos = new HashSet<string>();
            foreach (var respuesta in respuestas)
            {
                cuerpos.Add(await respuesta.Content.ReadAsStringAsync());
            }

            // Todas devuelven el mismo portal: misma respuesta y misma hora (la de la única escritura).
            Assert.Single(cuerpos);

            var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
            Assert.Equal("aprobado", leida.Estado);
            Assert.True(leida.PresupuestoVigente!.RespuestaAprobada);
            var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);
            Assert.Single(historial, h => h.Accion == AccionesAuditadas.PresupuestoRespondido);
            Assert.Single(
                historial,
                h => h.Accion == AccionesAuditadas.EstadoCambiado && h.Cambios.Any(c => c.Anterior == "esperando_aprobacion"));
        }
    }
}

/// <summary>
/// Límites por defecto (5 solicitudes por minuto por IP, bloqueo al 3.er código inválido), compartidos con la consulta.
/// Cada prueba crea su propia API, así que el control de intentos arranca vacío.
/// </summary>
public class ResponderPresupuestoPortalLimitesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Tres_codigos_invalidos_bloquean_la_ip_aunque_despues_la_respuesta_sea_correcta()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        for (var i = 0; i < 3; i++)
        {
            var invalida = await AyudasRespuestaPortal.ResponderAsync(anonimo, CodigoSeguimiento.Generar(), orden.Numero, 1, true);
            Assert.Equal(HttpStatusCode.NotFound, invalida.StatusCode);
        }

        var bloqueada = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true);

        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
        Assert.Equal("demasiados_intentos", await AyudasPortal.CodigoDeErrorAsync(bloqueada));
        Assert.True(bloqueada.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        AyudasPortal.AssertEncabezadosPrivados(bloqueada);
        Assert.Equal("esperando_aprobacion", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);
    }

    [Fact]
    public async Task Las_respuestas_comparten_el_cupo_por_minuto_con_las_consultas()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await AyudasPortal.ConsultarAsync(anonimo, codigo)).StatusCode);
        }

        var sexta = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true);

        Assert.Equal(HttpStatusCode.TooManyRequests, sexta.StatusCode);
        Assert.True(sexta.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal("esperando_aprobacion", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);
    }
}
