using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Concurrencia real contra PostgreSQL en los casos de uso del personal que modifican una orden (responder el presupuesto,
/// crear una versión, cambiar de estado, entregar), solos y cruzados con el portal público. Todos corren con la orden
/// bloqueada, así que las solicitudes simultáneas sobre la misma orden se atienden de a una.
/// <para>
/// Las aserciones valen para CUALQUIER orden de llegada (no se asume quién gana): se lee quién ganó de la base y se
/// comprueba que todo lo demás sea coherente con eso. Cada escenario se repite con varias órdenes para aumentar la
/// chance de que las solicitudes realmente se crucen. Límites altos del portal, como en
/// <see cref="ResponderPresupuestoPortalEndpointTests"/>, porque todas las solicitudes salen de la misma "IP".
/// </para>
/// </summary>
public class ConcurrenciaDeOrdenesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Reparaciones = AyudasRespuestaPortal.Reparaciones;

    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["Portal:ConsultasPorMinutoPorIp"] = "10000",
        ["Portal:ConsultasPorMinutoPorCodigo"] = "10000",
        ["Portal:IntentosInvalidosParaBloquear"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    private static Task<HttpResponseMessage> ResponderComoPersonalAsync(HttpClient admin, Guid ordenId, bool aprobado) =>
        admin.PostAsJsonAsync($"{Reparaciones}/{ordenId}/presupuestos/respuesta", new ResponderPresupuestoRequest(aprobado));

    private static Task<HttpResponseMessage> CrearVersionAsync(HttpClient admin, Guid ordenId, decimal monto) =>
        admin.PostAsJsonAsync(
            $"{Reparaciones}/{ordenId}/presupuestos",
            new CrearVersionPresupuestoRequest([new("Cambio de pantalla", "mano_obra", monto)]));

    private static Task<HttpResponseMessage> CambiarEstadoAsync(HttpClient admin, Guid ordenId, string estado) =>
        admin.PostAsJsonAsync($"{Reparaciones}/{ordenId}/estado", new CambiarEstadoRequest(estado));

    private static Task<HttpResponseMessage> EntregarAsync(HttpClient admin, Guid ordenId) =>
        admin.PostAsJsonAsync($"{Reparaciones}/{ordenId}/entrega", new EntregarOrdenRequest("30_dias", 18500.75m, "tarjeta_debito"));

    private static async Task<IReadOnlyList<VersionDePresupuestoDto>> VersionesAsync(HttpClient admin, Guid ordenId) =>
        (await admin.GetFromJsonAsync<List<VersionDePresupuestoDto>>($"{Reparaciones}/{ordenId}/presupuestos"))!;

    /// <summary>Orden nueva del cliente, recién recibida (estado "recibido").</summary>
    private static async Task<OrdenReparacionDto> OrdenRecibidaAsync(HttpClient admin, Guid clienteId)
    {
        var equipo = await AyudasPortal.CrearEquipoAsync(admin, clienteId);
        var creada = await admin.PostAsJsonAsync(
            Reparaciones, new RecibirEquipoRequest(clienteId, equipo.Id, null, "Pantalla rota", ["pantalla"]));
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        return (await creada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
    }

    /// <summary>Orden nueva llevada por el flujo real (presupuesto aprobado por el personal) hasta "listo_para_retirar".</summary>
    private static async Task<OrdenReparacionDto> OrdenListaParaRetirarAsync(HttpClient admin, Guid clienteId)
    {
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, clienteId);
        var aprobada = await ResponderComoPersonalAsync(admin, orden.Id, aprobado: true);
        Assert.Equal(HttpStatusCode.OK, aprobada.StatusCode);
        await AyudasRespuestaPortal.LlevarAsync(admin, orden.Id, "en_reparacion", "reparacion_completada", "listo_para_retirar");
        return orden;
    }

    /// <summary>Ningún 500: una carrera nunca puede terminar en un error interno (p. ej. por el índice único de versiones).</summary>
    private static void AssertSinErroresInternos(IEnumerable<HttpResponseMessage> respuestas) =>
        Assert.DoesNotContain(respuestas, r => r.StatusCode == HttpStatusCode.InternalServerError);

    /// <summary>
    /// (a) El taller y el cliente responden a la vez la misma versión, con respuestas opuestas (y viceversa, según el
    /// parámetro). Gana exactamente una: si ganó el taller, una sola de sus solicitudes da 200; si ganó el portal, todas las
    /// del portal dan 200 (piden lo mismo: idempotencia) y ninguna del taller. Las demás son 409. Una sola escritura.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task El_taller_y_el_portal_respondiendo_a_la_vez_dejan_una_sola_respuesta_registrada(bool apruebaElTaller)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var ordenes = new List<OrdenReparacionDto>();
        for (var i = 0; i < 3; i++)
        {
            ordenes.Add(await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id));
        }

        // Una sola vez por cliente: generar otro código invalida el anterior.
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();
        var apruebaElPortal = !apruebaElTaller;

        foreach (var orden in ordenes)
        {
            // Mezcladas: las pares del taller, las impares del portal.
            var delTaller = Enumerable.Range(0, 8).Select(i => i % 2 == 0).ToList();

            var respuestas = await Task.WhenAll(
                delTaller.Select(taller => taller
                    ? ResponderComoPersonalAsync(admin, orden.Id, apruebaElTaller)
                    : AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, apruebaElPortal)));

            AssertSinErroresInternos(respuestas);
            var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
            var vigente = leida.PresupuestoVigente!;
            Assert.Equal(1, vigente.Numero);
            var ganadora = vigente.RespuestaAprobada;
            Assert.NotNull(ganadora);
            var ganoElPortal = vigente.RespondidoDesdePortal;
            Assert.Equal(ganoElPortal ? apruebaElPortal : apruebaElTaller, ganadora.Value);
            Assert.Equal(ganadora.Value ? "aprobado" : "presupuesto_rechazado", leida.Estado);

            var exitosasDelTaller = 0;
            var exitosasDelPortal = 0;
            for (var i = 0; i < delTaller.Count; i++)
            {
                if (respuestas[i].StatusCode == HttpStatusCode.OK)
                {
                    if (delTaller[i])
                    {
                        exitosasDelTaller++;
                    }
                    else
                    {
                        exitosasDelPortal++;
                    }

                    continue;
                }

                Assert.Equal(HttpStatusCode.Conflict, respuestas[i].StatusCode);
                var codigoDeError = await AyudasPortal.CodigoDeErrorAsync(respuestas[i]);
                Assert.True(
                    codigoDeError is "presupuesto_ya_respondido" or "fuera_de_esperando_aprobacion",
                    $"Código de error inesperado: {codigoDeError}");
            }

            Assert.Equal(ganoElPortal ? 0 : 1, exitosasDelTaller);
            Assert.Equal(ganoElPortal ? delTaller.Count(t => !t) : 0, exitosasDelPortal);

            var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);
            Assert.Single(historial, h => h.Accion == AccionesAuditadas.PresupuestoRespondido);
            Assert.Single(
                historial,
                h => h.Accion == AccionesAuditadas.EstadoCambiado && h.Cambios.Any(c => c.Anterior == "esperando_aprobacion"));
        }
    }

    /// <summary>
    /// (b) Varias versiones creadas a la vez: todas dan 200 (ninguna choca con el índice único de número de versión) y los
    /// números quedan consecutivos y sin repetir. Cada versión registró como "anterior" justo la previa, prueba de que cada
    /// una leyó la vigente después de que se confirmara la anterior.
    /// </summary>
    [Fact]
    public async Task Versiones_creadas_a_la_vez_quedan_con_numeros_consecutivos_sin_repetir()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        const int simultaneas = 5;

        for (var repeticion = 0; repeticion < 2; repeticion++)
        {
            // Ya tiene la versión 1; las simultáneas serán de la 2 a la 6, en cualquier orden.
            var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
            var montos = Enumerable.Range(1, simultaneas).Select(i => 1000m * i).ToList();

            var respuestas = await Task.WhenAll(montos.Select(monto => CrearVersionAsync(admin, orden.Id, monto)));

            AssertSinErroresInternos(respuestas);
            Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

            var versiones = await VersionesAsync(admin, orden.Id);
            Assert.Equal(Enumerable.Range(1, simultaneas + 1).Reverse(), versiones.Select(v => v.Numero));

            // Cada solicitud creó exactamente una versión (con su monto), sin importar qué número le tocó.
            Assert.Equal(montos, versiones.Where(v => v.Numero > 1).Select(v => v.Total).Order());

            var creadas = (await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id))
                .Where(h => h.Accion == AccionesAuditadas.PresupuestoCreado)
                .Select(h => h.Cambios.Single(c => c.Campo == "version_presupuesto"))
                .ToList();
            Assert.Equal(simultaneas + 1, creadas.Count);
            Assert.Equal(
                Enumerable.Range(1, simultaneas + 1).Select(n => n.ToString(CultureInfo.InvariantCulture)),
                creadas.Select(c => c.Nuevo!).OrderBy(n => int.Parse(n, CultureInfo.InvariantCulture)));
            Assert.All(
                creadas,
                c => Assert.Equal(
                    c.Nuevo == "1" ? null : (int.Parse(c.Nuevo!, CultureInfo.InvariantCulture) - 1).ToString(CultureInfo.InvariantCulture),
                    c.Anterior));

            // En "esperando_aprobacion" crear una versión no mueve el estado.
            Assert.Equal("esperando_aprobacion", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);
        }
    }

    /// <summary>
    /// (c) El taller crea la versión 2 mientras el cliente aprueba la 1 desde el portal. Sea cual sea el orden, el final es
    /// el mismo y coherente: la orden queda "esperando_aprobacion" con la versión 2 sin responder. Si la aprobación llegó
    /// primero, quedó registrada en la versión 1 (y crear la 2 devolvió la orden a esperando aprobación); si la versión 2
    /// llegó primero, el portal recibe 409 <c>presupuesto_desactualizado</c>. Nunca "aprobado" con una versión pendiente.
    /// </summary>
    [Fact]
    public async Task Crear_una_version_mientras_el_portal_aprueba_la_anterior_deja_un_estado_coherente()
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
            // La creación de la versión en el medio de varias aprobaciones del portal (doble clic, otra pestaña).
            var portal = new List<Task<HttpResponseMessage>>
            {
                AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true),
            };
            var creacion = CrearVersionAsync(admin, orden.Id, 9000m);
            portal.Add(AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true));
            portal.Add(AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true));

            var delPortal = await Task.WhenAll(portal);
            var creada = await creacion;

            AssertSinErroresInternos([.. delPortal, creada]);
            Assert.Equal(HttpStatusCode.OK, creada.StatusCode);
            foreach (var respuesta in delPortal)
            {
                if (respuesta.StatusCode != HttpStatusCode.OK)
                {
                    Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
                    Assert.Equal("presupuesto_desactualizado", await AyudasPortal.CodigoDeErrorAsync(respuesta));
                }
            }

            var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
            var vigente = leida.PresupuestoVigente!;

            // La invariante: "aprobado" solo con la versión vigente aprobada.
            Assert.True(leida.Estado != "aprobado" || vigente.RespuestaAprobada == true, "Orden aprobada con una versión pendiente.");

            // Y en este escenario el final es siempre el mismo.
            Assert.Equal("esperando_aprobacion", leida.Estado);
            Assert.Equal(2, vigente.Numero);
            Assert.Null(vigente.RespuestaAprobada);

            // La versión 1 quedó aprobada si y solo si alguna aprobación del portal dio 200, y entonces con una sola escritura.
            var versiones = await VersionesAsync(admin, orden.Id);
            Assert.Equal([2, 1], versiones.Select(v => v.Numero));
            var aprobacionAplicada = delPortal.Any(r => r.StatusCode == HttpStatusCode.OK);
            Assert.Equal(aprobacionAplicada ? true : (bool?)null, versiones.Single(v => v.Numero == 1).RespuestaAprobada);

            var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);
            Assert.Equal(aprobacionAplicada ? 1 : 0, historial.Count(h => h.Accion == AccionesAuditadas.PresupuestoRespondido));
            Assert.Equal(
                aprobacionAplicada ? 1 : 0,
                historial.Count(h => h.Accion == AccionesAuditadas.EstadoCambiado
                    && h.Cambios.SequenceEqual(new[] { new CambioDeCampo("estado", "esperando_aprobacion", "aprobado") })));
            Assert.Equal(
                aprobacionAplicada ? 1 : 0,
                historial.Count(h => h.Accion == AccionesAuditadas.EstadoCambiado
                    && h.Cambios.SequenceEqual(new[] { new CambioDeCampo("estado", "aprobado", "esperando_aprobacion") })));
        }
    }

    /// <summary>
    /// (d) La misma entrega enviada varias veces a la vez (doble clic, dos personas): exactamente una da 200, las demás
    /// 409 <c>fuera_de_estado_entregable</c>, y queda un solo registro de entrega con el cobro y la garantía.
    /// </summary>
    [Fact]
    public async Task Entregas_simultaneas_registran_una_sola_entrega()
    {
        using var api = await CrearApiAsync();
        // El administrador tiene el permiso reparaciones.entregar (lo exige el endpoint).
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var ordenes = new List<OrdenReparacionDto>();
        for (var i = 0; i < 2; i++)
        {
            ordenes.Add(await OrdenListaParaRetirarAsync(admin, ana.Id));
        }

        foreach (var orden in ordenes)
        {
            var respuestas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => EntregarAsync(admin, orden.Id)));

            AssertSinErroresInternos(respuestas);
            var ganadora = Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Equal("entregado", (await ganadora.Content.ReadFromJsonAsync<OrdenReparacionDto>())!.Estado);
            foreach (var perdedora in respuestas.Where(r => r != ganadora))
            {
                Assert.Equal(HttpStatusCode.Conflict, perdedora.StatusCode);
                Assert.Equal("fuera_de_estado_entregable", await AyudasPortal.CodigoDeErrorAsync(perdedora));
            }

            var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
            Assert.Equal("entregado", leida.Estado);
            Assert.Equal("30_dias", leida.GarantiaCodigo);
            Assert.Equal(18500.75m, leida.MontoCobrado);
            Assert.Equal("tarjeta_debito", leida.MetodoPago);

            var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);
            Assert.Single(historial, h => h.Accion == AccionesAuditadas.EntregaRegistrada);
            Assert.Single(
                historial,
                h => h.Accion == AccionesAuditadas.EstadoCambiado
                    && h.Cambios.SequenceEqual(new[] { new CambioDeCampo("estado", "listo_para_retirar", "entregado") }));
        }
    }

    /// <summary>
    /// (e) Varios cambios simultáneos al mismo estado de destino: uno gana, los demás ven la orden ya en ese estado y
    /// reciben 409 <c>transicion_invalida</c>. Un solo registro de esa transición.
    /// </summary>
    [Fact]
    public async Task Cambios_de_estado_simultaneos_al_mismo_destino_aplican_uno_solo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var ordenes = new List<OrdenReparacionDto>();
        for (var i = 0; i < 3; i++)
        {
            ordenes.Add(await OrdenRecibidaAsync(admin, ana.Id));
        }

        foreach (var orden in ordenes)
        {
            var respuestas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CambiarEstadoAsync(admin, orden.Id, "en_pruebas")));

            AssertSinErroresInternos(respuestas);
            var ganadora = Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Equal("en_pruebas", (await ganadora.Content.ReadFromJsonAsync<OrdenReparacionDto>())!.Estado);
            foreach (var perdedora in respuestas.Where(r => r != ganadora))
            {
                Assert.Equal(HttpStatusCode.Conflict, perdedora.StatusCode);
                Assert.Equal("transicion_invalida", await AyudasPortal.CodigoDeErrorAsync(perdedora));
            }

            Assert.Equal("en_pruebas", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);
            Assert.Single(
                await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id),
                h => h.Accion == AccionesAuditadas.EstadoCambiado
                    && h.Cambios.SequenceEqual(new[] { new CambioDeCampo("estado", "recibido", "en_pruebas") }));
        }
    }
}
