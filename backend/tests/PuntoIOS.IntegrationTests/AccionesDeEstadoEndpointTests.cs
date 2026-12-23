using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;
using static PuntoIOS.IntegrationTests.AyudasOrdenes;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Endpoints de acción del flujo simplificado (SDD §6, Fase 8b): recibir, empezar a diagnosticar, no realizar, terminar,
/// cancelar y entregar. Reemplazan al cambio de estado genérico, que ya no existe.
/// </summary>
public class AccionesDeEstadoEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Recorre_el_camino_feliz_hasta_entregar_y_cada_paso_queda_en_el_historial()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin);
        Assert.Equal("recibido", orden.Estado);

        Assert.Equal("diagnosticando", (await OrdenDeAsync(await IniciarDiagnosticoAsync(admin, orden.Id))).Estado);
        var borrador = await OrdenDeAsync(await PresupuestarAsync(admin, orden.Id, enviar: false));
        Assert.Equal("diagnosticando", borrador.Estado);
        Assert.Null(borrador.PresupuestoVigente!.EnviadaEn);
        var enviado = await OrdenDeAsync(await EnviarPresupuestoAsync(admin, orden.Id));
        Assert.Equal("esperando_aprobacion", enviado.Estado);
        Assert.NotNull(enviado.PresupuestoVigente!.EnviadaEn);
        Assert.Equal("aprobado", (await OrdenDeAsync(await ResponderAsync(admin, orden.Id, true))).Estado);
        var lista = await OrdenDeAsync(await TerminarAsync(admin, orden.Id));
        Assert.Equal("listo_para_retirar", lista.Estado);
        Assert.NotNull(lista.PlazoRetiroDesde);
        var entregada = await OrdenDeAsync(await EntregarAsync(admin, orden.Id, "30_dias", 8000m, "efectivo"));
        Assert.Equal("entregado", entregada.Estado);
        Assert.Null(entregada.PlazoRetiroDesde);

        var historial = await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{orden.Id}/historial");
        // Diagnosticar, enviar, aprobar, terminar y entregar: cinco cambios de estado (el borrador no cambia nada).
        Assert.Equal(5, historial!.Items.Count(h => h.Accion == AccionesAuditadas.EstadoCambiado));
        Assert.Single(historial.Items, h => h.Accion == AccionesAuditadas.PresupuestoCreado);
        Assert.Single(historial.Items, h => h.Accion == AccionesAuditadas.PresupuestoEnviado);
        Assert.Single(historial.Items, h => h.Accion == AccionesAuditadas.PresupuestoRespondido);
        Assert.Single(historial.Items, h => h.Accion == AccionesAuditadas.EntregaRegistrada);
        Assert.Contains(
            historial.Items,
            h => h.Accion == AccionesAuditadas.EstadoCambiado
                && h.Cambios.Contains(new CambioDeCampo("estado", "aprobado", "listo_para_retirar"))
                && h.Cambios.Contains(new CambioDeCampo("testeo_confirmado", null, "si")));
    }

    [Fact]
    public async Task No_realizarlo_deja_el_informe_arranca_el_plazo_y_se_entrega_sin_cobro_ni_garantia()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin);
        await LlevarAsync(admin, orden.Id, "diagnosticando");

        var devolucion = await OrdenDeAsync(await NoRealizarAsync(admin, orden.Id, $"  {InformeValido}  "));

        Assert.Equal("devolucion_sin_reparar", devolucion.Estado);
        Assert.Equal(InformeValido, devolucion.InformeNoRealizado);
        Assert.NotNull(devolucion.PlazoRetiroDesde);

        var entregada = await OrdenDeAsync(await EntregarAsync(admin, orden.Id, null, null, null));

        Assert.Equal("entregado", entregada.Estado);
        Assert.Equal("sin_garantia", entregada.GarantiaCodigo);
        Assert.Null(entregada.MontoCobrado);
        Assert.Null(entregada.MetodoPago);
        Assert.Null(entregada.PlazoRetiroDesde);
        Assert.Equal(InformeValido, entregada.InformeNoRealizado);
    }

    [Fact]
    public async Task Una_devolucion_sin_reparar_no_acepta_garantia_pero_si_un_cobro_de_revision()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin);
        await LlevarAsync(admin, orden.Id, "devolucion_sin_reparar");

        var conGarantia = await EntregarAsync(admin, orden.Id, "30_dias", 0m, "efectivo");
        Assert.Equal(HttpStatusCode.BadRequest, conGarantia.StatusCode);
        Assert.Equal("entrega_invalida", await CodigoAsync(conGarantia));

        var conCobro = await OrdenDeAsync(await EntregarAsync(admin, orden.Id, null, 5000m, "efectivo"));
        Assert.Equal((5000m, "efectivo"), (conCobro.MontoCobrado!.Value, conCobro.MetodoPago!));
    }

    [Fact]
    public async Task El_cliente_rechaza_y_la_orden_pasa_a_devolucion_sin_reparar_con_plazo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin);
        await LlevarAsync(admin, orden.Id, "esperando_aprobacion");

        var rechazada = await OrdenDeAsync(await ResponderAsync(admin, orden.Id, false));

        Assert.Equal("devolucion_sin_reparar", rechazada.Estado);
        Assert.NotNull(rechazada.PlazoRetiroDesde);
        Assert.Null(rechazada.InformeNoRealizado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("corto")]
    [InlineData("          ")]
    public async Task No_realizarlo_sin_un_informe_de_10_a_2000_caracteres_responde_400(string? informe)
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin);
        await LlevarAsync(admin, orden.Id, "diagnosticando");

        var respuesta = await NoRealizarAsync(admin, orden.Id, informe);
        var largo = await NoRealizarAsync(admin, orden.Id, new string('x', 2001));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal("informe_invalido", await CodigoAsync(respuesta));
        Assert.Equal(HttpStatusCode.BadRequest, largo.StatusCode);
        Assert.Equal("diagnosticando", (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{orden.Id}"))!.Estado);
    }

    [Fact]
    public async Task Terminar_sin_confirmar_el_testeo_responde_400()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin);
        await LlevarAsync(admin, orden.Id, "aprobado");

        var sinConfirmar = await TerminarAsync(admin, orden.Id, confirmaTesteo: false);

        Assert.Equal(HttpStatusCode.BadRequest, sinConfirmar.StatusCode);
        Assert.Equal("confirmacion_requerida", await CodigoAsync(sinConfirmar));
        Assert.Equal("aprobado", (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{orden.Id}"))!.Estado);
    }

    [Fact]
    public async Task Las_acciones_fuera_de_su_estado_responden_409_y_repetirlas_tambien()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin);

        var terminarRecibida = await TerminarAsync(admin, orden.Id);
        var recibirRecibida = await RecibirAsync(admin, orden.Id);
        var noRealizarRecibida = await NoRealizarAsync(admin, orden.Id);
        var ordenInexistente = await IniciarDiagnosticoAsync(admin, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Conflict, terminarRecibida.StatusCode);
        Assert.Equal("transicion_invalida", await CodigoAsync(terminarRecibida));
        Assert.Equal(HttpStatusCode.Conflict, recibirRecibida.StatusCode);
        Assert.Equal("ya_en_estado", await CodigoAsync(recibirRecibida));
        Assert.Equal(HttpStatusCode.Conflict, noRealizarRecibida.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ordenInexistente.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await IniciarDiagnosticoAsync(admin, orden.Id)).StatusCode);
        var otraVez = await IniciarDiagnosticoAsync(admin, orden.Id);
        var cancelarDiagnosticando = await CancelarAsync(admin, orden.Id);

        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
        Assert.Equal("ya_en_estado", await CodigoAsync(otraVez));
        Assert.Equal(HttpStatusCode.Conflict, cancelarDiagnosticando.StatusCode);
        Assert.Equal("transicion_invalida", await CodigoAsync(cancelarDiagnosticando));

        var historial = await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{orden.Id}/historial");
        Assert.Single(historial!.Items, h => h.Accion == AccionesAuditadas.EstadoCambiado);
    }

    [Fact]
    public async Task El_cambio_de_estado_generico_ya_no_existe()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin);

        var respuesta = await admin.PostAsJsonAsync($"{Ruta}/{orden.Id}/estado", new { nuevoEstado = "diagnosticando" });

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal("recibido", (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{orden.Id}"))!.Estado);
    }

    [Fact]
    public async Task Un_pedido_web_se_marca_recibido_o_se_cancela()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var recibido = await PedidoWebAsync(api, admin);
        var nuncaLlego = await PedidoWebAsync(api, admin);

        var pedido = (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{recibido}"))!;
        Assert.Equal("esperando_recepcion", pedido.Estado);
        var activas = await admin.GetFromJsonAsync<PagedResult<OrdenResumenDto>>($"{Ruta}?soloActivas=true");
        Assert.Contains(activas!.Items, o => o.Id == recibido);

        Assert.Equal("recibido", (await OrdenDeAsync(await RecibirAsync(admin, recibido))).Estado);
        Assert.Equal("cancelado", (await OrdenDeAsync(await CancelarAsync(admin, nuncaLlego))).Estado);

        activas = await admin.GetFromJsonAsync<PagedResult<OrdenResumenDto>>($"{Ruta}?soloActivas=true");
        Assert.DoesNotContain(activas!.Items, o => o.Id == nuncaLlego);
    }

    [Fact]
    public async Task Matriz_de_autorizacion_de_recepcion_y_tecnico()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var anonimo = api.Cliente();
        var orden = await OrdenAsync(admin);
        var pedido = await PedidoWebAsync(api, admin);

        // Recepción: recibe y entrega; no hace el trabajo técnico ni cancela.
        Assert.Equal(HttpStatusCode.Forbidden, (await IniciarDiagnosticoAsync(recepcion, orden.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await NoRealizarAsync(recepcion, orden.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await TerminarAsync(recepcion, orden.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CancelarAsync(recepcion, orden.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RecibirAsync(recepcion, pedido)).StatusCode);

        // Técnico: diagnostica, no realiza y termina; no recibe, no entrega ni cancela.
        Assert.Equal(HttpStatusCode.Forbidden, (await RecibirAsync(tecnico, pedido)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CancelarAsync(tecnico, orden.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await IniciarDiagnosticoAsync(tecnico, orden.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await NoRealizarAsync(tecnico, orden.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await EntregarAsync(tecnico, orden.Id, null, null, null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EntregarAsync(recepcion, orden.Id, null, null, null)).StatusCode);

        var otra = await OrdenAsync(admin);
        await LlevarAsync(admin, otra.Id, "aprobado");
        Assert.Equal(HttpStatusCode.OK, (await TerminarAsync(tecnico, otra.Id)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await IniciarDiagnosticoAsync(anonimo, otra.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await CancelarAsync(anonimo, otra.Id)).StatusCode);
    }

    [Fact]
    public async Task Un_rol_que_solo_ve_reparaciones_no_puede_hacer_ninguna_accion()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin);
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

        Assert.Equal(HttpStatusCode.OK, (await soloConsulta.GetAsync($"{Ruta}/{orden.Id}")).StatusCode);
        foreach (var respuesta in new[]
                 {
                     await RecibirAsync(soloConsulta, orden.Id), await IniciarDiagnosticoAsync(soloConsulta, orden.Id),
                     await NoRealizarAsync(soloConsulta, orden.Id), await TerminarAsync(soloConsulta, orden.Id),
                     await CancelarAsync(soloConsulta, orden.Id), await EntregarAsync(soloConsulta, orden.Id),
                     await EnviarPresupuestoAsync(soloConsulta, orden.Id),
                 })
        {
            Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        }
    }

    [Theory]
    [InlineData("admin2@x.com", "0195a000-0000-7000-8000-000000000005")]
    [InlineData("gestion@x.com", "0195a000-0000-7000-8000-000000000004")]
    [InlineData(null, null)]
    public async Task Los_roles_de_administracion_pueden_hacer_todas_las_acciones(string? email, string? rolId)
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var quien = email is null ? admin : api.Cliente(await api.RegistrarUsuarioAsync(email, Guid.Parse(rolId!)));

        var pedido = await PedidoWebAsync(api, admin);
        Assert.Equal(HttpStatusCode.OK, (await RecibirAsync(quien, pedido)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CancelarAsync(quien, pedido)).StatusCode);

        var reparada = await OrdenAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await IniciarDiagnosticoAsync(quien, reparada.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PresupuestarAsync(quien, reparada.Id, enviar: false)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EnviarPresupuestoAsync(quien, reparada.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ResponderAsync(quien, reparada.Id, true)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await TerminarAsync(quien, reparada.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EntregarAsync(quien, reparada.Id, "15_dias", 1000m, "efectivo")).StatusCode);

        var devuelta = await OrdenAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await IniciarDiagnosticoAsync(quien, devuelta.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await NoRealizarAsync(quien, devuelta.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EntregarAsync(quien, devuelta.Id, null, null, null)).StatusCode);
    }

    [Fact]
    public async Task Al_entregar_se_borra_el_desbloqueo_de_la_base()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin, desbloqueoTipo: "pin", desbloqueoValor: "246810");
        Assert.Equal("pin", orden.DesbloqueoTipo);
        await LlevarAsync(admin, orden.Id, "devolucion_sin_reparar");

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var antes = await db.OrdenesReparacion.AsNoTracking().SingleAsync(o => o.Id == orden.Id);
            Assert.NotNull(antes.DesbloqueoCifrado);
            Assert.NotNull(antes.PlazoRetiroDesde);
        }

        var entregada = await EntregarAsync(admin, orden.Id, null, null, null);
        Assert.Equal(HttpStatusCode.OK, entregada.StatusCode);
        Assert.Null((await entregada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!.DesbloqueoTipo);

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var guardada = await db.OrdenesReparacion.AsNoTracking().SingleAsync(o => o.Id == orden.Id);
            Assert.Null(guardada.DesbloqueoCifrado);
            Assert.Null(guardada.DesbloqueoTipo);
            Assert.Null(guardada.PlazoRetiroDesde);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{Ruta}/{orden.Id}/desbloqueo", null)).StatusCode);
    }

    [Fact]
    public async Task Al_cancelar_se_borra_el_desbloqueo_de_la_base()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await OrdenAsync(admin, desbloqueoTipo: "pin", desbloqueoValor: "246810");

        Assert.Equal(HttpStatusCode.OK, (await CancelarAsync(admin, orden.Id)).StatusCode);

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var guardada = await db.OrdenesReparacion.AsNoTracking().SingleAsync(o => o.Id == orden.Id);
        Assert.Null(guardada.DesbloqueoCifrado);
        Assert.Null(guardada.DesbloqueoTipo);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{Ruta}/{orden.Id}/desbloqueo", null)).StatusCode);
    }

    [Fact]
    public async Task Lista_los_nueve_estados_con_su_nombre()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));

        var estados = (await tecnico.GetFromJsonAsync<List<TipoReparacionDto>>($"{Ruta}/estados"))!;

        Assert.Equal(9, estados.Count);
        Assert.Equal(new TipoReparacionDto("esperando_recepcion", "A la espera de recibir"), estados[0]);
        Assert.Contains(new TipoReparacionDto("diagnosticando", "Diagnosticando"), estados);
        Assert.Contains(new TipoReparacionDto("devolucion_sin_reparar", "Devolución sin reparar"), estados);
        Assert.DoesNotContain(estados, e => e.Codigo == "irreparable");
    }
}
