using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>DELETE /api/v1/reparaciones/{id}/presupuestos/vigente: borrado lógico de la versión vigente.</summary>
public class EliminarPresupuestoEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasRespuestaPortal.Reparaciones;

    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["Portal:ConsultasPorMinutoPorIp"] = "10000",
        ["Portal:ConsultasPorMinutoPorCodigo"] = "10000",
        ["Portal:IntentosInvalidosParaBloquear"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    private static Task<HttpResponseMessage> EliminarAsync(HttpClient cliente, Guid ordenId) =>
        cliente.DeleteAsync($"{Ruta}/{ordenId}/presupuestos/vigente");

    private static async Task<HttpResponseMessage> PresupuestarAsync(
        HttpClient admin, Guid ordenId, string descripcion, decimal monto, bool enviar = true) =>
        await admin.PostAsJsonAsync(
            $"{Ruta}/{ordenId}/presupuestos",
            new CrearVersionPresupuestoRequest([await AyudasProveedores.RepuestoAsync(admin, descripcion, monto)], enviar));

    /// <summary>Orden nueva (de un cliente nuevo) llevada hasta "diagnosticando", sin presupuesto.</summary>
    private static async Task<OrdenReparacionDto> OrdenDiagnosticandoAsync(HttpClient admin)
    {
        var cliente = await AyudasPortal.CrearClienteAsync(admin);
        var equipo = await AyudasPortal.CrearEquipoAsync(admin, cliente.Id);
        var creada = await admin.PostAsJsonAsync(Ruta, new RecibirEquipoRequest(cliente.Id, equipo.Id, null, "Pantalla rota", ["pantalla"]));
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var orden = (await creada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "diagnosticando");
        return orden;
    }

    [Fact]
    public async Task Eliminar_la_unica_version_enviada_la_deja_marcada_y_la_orden_vuelve_a_diagnosticando()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var orden = await OrdenDiagnosticandoAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await PresupuestarAsync(admin, orden.Id, "Pantalla OLED", 15000m)).StatusCode);
        Assert.Equal("esperando_aprobacion", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);

        var respuesta = await EliminarAsync(admin, orden.Id);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var actualizada = (await respuesta.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        Assert.Equal("diagnosticando", actualizada.Estado);
        Assert.Null(actualizada.PresupuestoVigente);
        var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
        Assert.Equal("diagnosticando", leida.Estado);
        Assert.Null(leida.PresupuestoVigente);

        // No se borra: el personal la sigue viendo en el listado de versiones, marcada como eliminada.
        var versiones = (await admin.GetFromJsonAsync<List<VersionDePresupuestoDto>>($"{Ruta}/{orden.Id}/presupuestos"))!;
        var eliminada = Assert.Single(versiones);
        Assert.Equal(1, eliminada.Numero);
        Assert.NotNull(eliminada.EliminadaEn);
        Assert.NotNull(eliminada.EliminadaPor);

        var historial = await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id);
        var registro = Assert.Single(historial, h => h.Accion == AccionesAuditadas.PresupuestoEliminado);
        Assert.Equal([new CambioDeCampo("version_presupuesto", "1", null)], registro.Cambios);
        Assert.Contains(
            historial,
            h => h.Accion == AccionesAuditadas.EstadoCambiado
                && h.Cambios.SequenceEqual(new[] { new CambioDeCampo("estado", "esperando_aprobacion", "diagnosticando") }));

        // Ya no queda vigente: eliminar de nuevo da conflicto.
        var otraVez = await EliminarAsync(admin, orden.Id);
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
        Assert.Equal("sin_presupuesto_vigente", await AyudasPortal.CodigoDeErrorAsync(otraVez));

        // El cliente que todavía mira la versión eliminada recibe "presupuesto desactualizado" al responderla.
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, orden.Cliente.Id);
        var respuestaPortal = await AyudasRespuestaPortal.ResponderAsync(api.Cliente(), codigo, orden.Numero, 1, true);
        Assert.Equal(HttpStatusCode.Conflict, respuestaPortal.StatusCode);
        Assert.Equal("presupuesto_desactualizado", await AyudasPortal.CodigoDeErrorAsync(respuestaPortal));
        Assert.Equal("diagnosticando", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);

        // La versión nueva no reutiliza el número de la eliminada y la orden vuelve a avanzar.
        var nueva = await PresupuestarAsync(admin, orden.Id, "Pantalla genérica", 9000m);
        Assert.Equal(HttpStatusCode.OK, nueva.StatusCode);
        var conNueva = (await nueva.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        Assert.Equal(2, conNueva.PresupuestoVigente!.Numero);
        Assert.Equal("esperando_aprobacion", conNueva.Estado);
    }

    [Fact]
    public async Task Eliminar_un_borrador_no_cambia_el_estado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var orden = await OrdenDiagnosticandoAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await PresupuestarAsync(admin, orden.Id, "Pantalla OLED", 15000m, enviar: false)).StatusCode);

        var respuesta = await EliminarAsync(admin, orden.Id);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("diagnosticando", (await respuesta.Content.ReadFromJsonAsync<OrdenReparacionDto>())!.Estado);
        Assert.DoesNotContain(
            await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id), h => h.Accion == AccionesAuditadas.EstadoCambiado
                && h.Cambios.Any(c => c.Anterior == "diagnosticando"));
    }

    [Fact]
    public async Task Un_presupuesto_aprobado_no_se_elimina()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var aprobar = await admin.PostAsJsonAsync($"{Ruta}/{orden.Id}/presupuestos/respuesta", new ResponderPresupuestoRequest(true));
        Assert.Equal(HttpStatusCode.OK, aprobar.StatusCode);
        var historialAntes = (await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id)).Count;

        var respuesta = await EliminarAsync(admin, orden.Id);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("presupuesto_aprobado", await AyudasPortal.CodigoDeErrorAsync(respuesta));
        var leida = await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id);
        Assert.Equal("aprobado", leida.Estado);
        Assert.True(leida.PresupuestoVigente!.RespuestaAprobada);
        Assert.Null(leida.PresupuestoVigente.EliminadaEn);
        Assert.Equal(historialAntes, (await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id)).Count);
    }

    [Fact]
    public async Task La_anterior_vuelve_a_ser_vigente_y_el_portal_la_muestra_sin_la_eliminada()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, ana.Id);
        var anonimo = api.Cliente();

        // Versión 2 enviada con la orden esperando aprobación (el estado no cambia): el portal muestra la 2.
        Assert.Equal(HttpStatusCode.OK, (await PresupuestarAsync(admin, orden.Id, "RepuestoEliminadoMarcador", 9000m)).StatusCode);
        var antes = await PortalAsync(anonimo, codigo);
        Assert.Equal(2, Assert.Single(antes.Reparaciones).Presupuesto!.Numero);

        var respuesta = await EliminarAsync(admin, orden.Id);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var actualizada = (await respuesta.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        Assert.Equal(1, actualizada.PresupuestoVigente!.Numero);
        Assert.Equal(17500.50m, actualizada.PresupuestoVigente.Total);
        Assert.Equal("esperando_aprobacion", actualizada.Estado); // La 1 está pendiente: el estado no cambia.

        // El portal vuelve a mostrar la 1 y no dice nada de la eliminada.
        var consulta = await AyudasPortal.ConsultarAsync(anonimo, codigo);
        var json = await consulta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("RepuestoEliminadoMarcador", json, StringComparison.Ordinal);
        Assert.DoesNotContain("eliminada", json, StringComparison.OrdinalIgnoreCase);
        var portal = JsonSerializer.Deserialize<PortalDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var presupuesto = Assert.Single(portal.Reparaciones).Presupuesto!;
        Assert.Equal(1, presupuesto.Numero);
        Assert.Equal("pendiente", presupuesto.Estado);

        // Responder la eliminada es responder un presupuesto viejo; la vigente se puede responder.
        var vieja = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 2, true);
        Assert.Equal(HttpStatusCode.Conflict, vieja.StatusCode);
        Assert.Equal("presupuesto_desactualizado", await AyudasPortal.CodigoDeErrorAsync(vieja));
        var vigente = await AyudasRespuestaPortal.ResponderAsync(anonimo, codigo, orden.Numero, 1, true);
        Assert.Equal(HttpStatusCode.OK, vigente.StatusCode);
        Assert.Equal("aprobado", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);
    }

    [Fact]
    public async Task Eliminar_la_nueva_enviada_con_una_anterior_aprobada_vuelve_a_aprobado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await AyudasPortal.CrearClienteAsync(admin);
        var orden = await AyudasRespuestaPortal.OrdenEsperandoAprobacionAsync(admin, ana.Id);
        var responder = $"{Ruta}/{orden.Id}/presupuestos/respuesta";
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync(responder, new ResponderPresupuestoRequest(true))).StatusCode);

        // Aprobada la 1, se envía la 2 (vuelve a esperando aprobación) y el taller se arrepiente y la elimina.
        Assert.Equal(HttpStatusCode.OK, (await PresupuestarAsync(admin, orden.Id, "Pantalla original", 30000m)).StatusCode);
        Assert.Equal("esperando_aprobacion", (await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).Estado);

        var respuesta = await EliminarAsync(admin, orden.Id);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var actualizada = (await respuesta.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        Assert.Equal("aprobado", actualizada.Estado);
        Assert.Equal(1, actualizada.PresupuestoVigente!.Numero);
        Assert.True(actualizada.PresupuestoVigente.RespuestaAprobada);

        // La vuelta atrás (esperando aprobación → aprobado por eliminación) queda en el historial.
        Assert.Contains(
            await AyudasRespuestaPortal.HistorialAsync(admin, orden.Id),
            h => h.Accion == AccionesAuditadas.EstadoCambiado
                && h.Cambios.SequenceEqual(new[] { new CambioDeCampo("estado", "esperando_aprobacion", "aprobado") }));
    }

    [Fact]
    public async Task Autorizacion_orden_inexistente_y_orden_no_editable()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var orden = await OrdenDiagnosticandoAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await PresupuestarAsync(admin, orden.Id, "Pantalla OLED", 15000m, enviar: false)).StatusCode);

        // Los roles de sistema tienen el permiso de presupuestos: para el 403 hace falta un rol que solo vea reparaciones.
        var soloConsultaId = Guid.NewGuid();
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var rol = new Rol(soloConsultaId, "Solo consulta", "Solo ve las órdenes de reparación", false);
            rol.Conceder(Permisos.ReparacionesVer);
            db.Roles.Add(rol);
            await db.SaveChangesAsync();
        }

        var soloConsulta = api.Cliente(await api.RegistrarUsuarioAsync("consulta@x.com", soloConsultaId));

        Assert.Equal(HttpStatusCode.Unauthorized, (await EliminarAsync(api.Cliente(), orden.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await EliminarAsync(soloConsulta, orden.Id)).StatusCode);
        Assert.NotNull((await AyudasRespuestaPortal.OrdenAsync(admin, orden.Id)).PresupuestoVigente);

        var inexistente = await EliminarAsync(admin, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("orden_inexistente", await AyudasPortal.CodigoDeErrorAsync(inexistente));

        // Con el permiso (el técnico también presupuesta) se puede.
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        Assert.Equal(HttpStatusCode.OK, (await EliminarAsync(tecnico, orden.Id)).StatusCode);

        // Una orden devuelta sin reparar ya no se presupuesta: su presupuesto no se toca.
        var devuelta = await OrdenDiagnosticandoAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await PresupuestarAsync(admin, devuelta.Id, "Pantalla OLED", 15000m, enviar: false)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.NoRealizarAsync(admin, devuelta.Id)).StatusCode);
        var noEditable = await EliminarAsync(admin, devuelta.Id);
        Assert.Equal(HttpStatusCode.Conflict, noEditable.StatusCode);
        Assert.Equal("presupuesto_no_editable", await AyudasPortal.CodigoDeErrorAsync(noEditable));
    }

    private static async Task<PortalDto> PortalAsync(HttpClient anonimo, string codigo)
    {
        var consulta = await AyudasPortal.ConsultarAsync(anonimo, codigo);
        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        return (await consulta.Content.ReadFromJsonAsync<PortalDto>())!;
    }
}
