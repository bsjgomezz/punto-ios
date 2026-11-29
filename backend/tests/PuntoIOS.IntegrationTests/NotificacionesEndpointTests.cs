using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Notificaciones internas de punta a punta contra PostgreSQL: las generan las acciones reales (recepción, presupuesto,
/// respuesta del cliente en el portal, cambios de estado) y cada usuario ve y marca solo las suyas.
/// </summary>
public class NotificacionesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/notificaciones";
    private const string Reparaciones = "/api/v1/reparaciones";

    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["Portal:ConsultasPorMinutoPorIp"] = "10000",
        ["Portal:ConsultasPorMinutoPorCodigo"] = "10000",
        ["Portal:IntentosInvalidosParaBloquear"] = "10000",
    };

    /// <summary>Administrador inicial, un técnico y una recepcionista, cada uno con su cliente HTTP y su id de usuario.</summary>
    private sealed record Personal(
        HttpClient Admin, Guid AdminId, HttpClient Tecnico, Guid TecnicoId, HttpClient Recepcion, Guid RecepcionId);

    private static async Task<Personal> PersonalAsync(TestApi api)
    {
        var admin = api.ClienteAdministrador();
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        return new Personal(admin, await IdAsync(admin), tecnico, await IdAsync(tecnico), recepcion, await IdAsync(recepcion));
    }

    private static async Task<Guid> IdAsync(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<UsuarioActualDto>("/api/v1/me"))!.UsuarioId!.Value;

    private static async Task<PagedResult<NotificacionDto>> ListarAsync(HttpClient cliente, string consulta = "") =>
        (await cliente.GetFromJsonAsync<PagedResult<NotificacionDto>>($"{Ruta}{consulta}"))!;

    private static async Task<int> NoLeidasAsync(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<NotificacionesNoLeidasDto>($"{Ruta}/no-leidas"))!.Cantidad;

    private static async Task<int> TotalEnLaBaseAsync(TestApi api)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>().Notificaciones.CountAsync();
    }

    /// <summary>
    /// Cuerpo de un ProblemDetails sin lo que cambia por solicitud (<c>traceId</c>) ni la ruta pedida (<c>instance</c>,
    /// si el framework la agrega): todo lo demás tiene que ser idéntico.
    /// </summary>
    private static async Task<string> CuerpoComparableAsync(HttpResponseMessage respuesta)
    {
        var cuerpo = JsonNode.Parse(await respuesta.Content.ReadAsStringAsync())!.AsObject();
        cuerpo.Remove("traceId");
        cuerpo.Remove("instance");
        return cuerpo.ToJsonString();
    }

    private static async Task LlevarAsync(HttpClient cliente, Guid ordenId, params string[] estados)
    {
        foreach (var estado in estados)
        {
            var respuesta = await cliente.PostAsJsonAsync($"{Reparaciones}/{ordenId}/estado", new CambiarEstadoRequest(estado));
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        }
    }

    /// <summary>La recepcionista recibe un equipo de un cliente nuevo y se lo asigna al técnico.</summary>
    private static async Task<OrdenReparacionDto> RecibirAsignadaAsync(Personal p, Guid clienteId)
    {
        var equipo = await AyudasPortal.CrearEquipoAsync(p.Admin, clienteId);
        var creada = await p.Recepcion.PostAsJsonAsync(
            Reparaciones,
            new RecibirEquipoRequest(clienteId, equipo.Id, null, "Pantalla rota", ["pantalla"], TecnicoId: p.TecnicoId));
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        return (await creada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
    }

    [Fact]
    public async Task El_flujo_de_una_reparacion_avisa_a_quien_corresponde_y_nunca_a_quien_hizo_la_accion()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var p = await PersonalAsync(api);
        var ana = await AyudasPortal.CrearClienteAsync(p.Admin);

        // 1. Recepción recibe el equipo y se lo asigna al técnico: solo el técnico se entera.
        var orden = await RecibirAsignadaAsync(p, ana.Id);
        var enlace = $"/reparaciones/{orden.Id}";

        Assert.Equal(1, await NoLeidasAsync(p.Tecnico));
        Assert.Equal(0, await NoLeidasAsync(p.Recepcion));
        Assert.Equal(0, await NoLeidasAsync(p.Admin));
        var recibido = Assert.Single((await ListarAsync(p.Tecnico)).Items);
        Assert.Equal(TiposDeNotificacion.EquipoRecibido, recibido.Tipo);
        Assert.Equal($"Orden {orden.Numero}: te asignaron un equipo", recibido.Titulo);
        Assert.Equal("Apple iPhone 13 de Ana Pérez. Problema informado: \"Pantalla rota\"", recibido.Texto);
        Assert.Equal(enlace, recibido.Enlace);
        Assert.Null(recibido.LeidaEn);

        // 2. El técnico la mueve (él es el actor: a nadie le llega nada por esos cambios).
        await LlevarAsync(p.Tecnico, orden.Id, "en_pruebas", "en_diagnostico", "esperando_presupuesto");
        Assert.Equal(1, await NoLeidasAsync(p.Tecnico));
        Assert.Equal(0, await NoLeidasAsync(p.Admin));

        // 3. Recepción crea el presupuesto: el administrador recibe el aviso del presupuesto, quien lo creó no, y el
        //    técnico el cambio de estado (esperando presupuesto → presupuesto enviado).
        var presupuesto = await p.Recepcion.PostAsJsonAsync(
            $"{Reparaciones}/{orden.Id}/presupuestos",
            new CrearVersionPresupuestoRequest(
                [await AyudasProveedores.RepuestoAsync(p.Recepcion, "Pantalla OLED", 15000m), new("Cambio de pantalla", "mano_obra", 2500.50m)]));
        Assert.Equal(HttpStatusCode.OK, presupuesto.StatusCode);

        Assert.Equal(0, await NoLeidasAsync(p.Recepcion));
        var delPresupuesto = Assert.Single((await ListarAsync(p.Admin)).Items);
        Assert.Equal(TiposDeNotificacion.PresupuestoCreado, delPresupuesto.Tipo);
        Assert.Equal($"Orden {orden.Numero}: presupuesto listo para enviar", delPresupuesto.Titulo);
        Assert.Equal("Apple iPhone 13 de Ana Pérez. Versión 1, total $ 17.500,50.", delPresupuesto.Texto);
        var enviado = (await ListarAsync(p.Tecnico)).Items[0];
        Assert.Equal(TiposDeNotificacion.EstadoCambiado, enviado.Tipo);
        Assert.Equal($"Orden {orden.Numero}: Presupuesto enviado", enviado.Titulo);
        Assert.Equal(
            "Apple iPhone 13 de Ana Pérez. Pasó de \"Esperando presupuesto\" a \"Presupuesto enviado\".", enviado.Texto);

        // 4. Recepción lo pasa a esperando aprobación (aviso al técnico) y el cliente lo aprueba desde el portal: técnico,
        //    recepción y administrador se enteran.
        await LlevarAsync(p.Recepcion, orden.Id, "esperando_aprobacion");
        var codigo = await AyudasPortal.GenerarCodigoAsync(p.Admin, ana.Id);
        var respuesta = await AyudasRespuestaPortal.ResponderAsync(api.Cliente(), codigo, orden.Numero, 1, true);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        foreach (var cliente in new[] { p.Tecnico, p.Recepcion, p.Admin })
        {
            var aviso = (await ListarAsync(cliente)).Items[0];
            Assert.Equal(TiposDeNotificacion.PresupuestoRespondidoPortal, aviso.Tipo);
            Assert.Equal($"Orden {orden.Numero}: el cliente aprobó el presupuesto", aviso.Titulo);
            Assert.Equal("Apple iPhone 13 de Ana Pérez. Versión 1, total $ 17.500,50.", aviso.Texto);
            Assert.Equal(enlace, aviso.Enlace);
        }

        // La repetición idempotente del portal no genera otro aviso.
        var repetida = await AyudasRespuestaPortal.ResponderAsync(api.Cliente(), codigo, orden.Numero, 1, true);
        Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);

        // 5. El técnico la repara y la deja lista para retirar: recepción y administración se enteran; él no.
        await LlevarAsync(p.Tecnico, orden.Id, "en_reparacion", "reparacion_completada", "listo_para_retirar");

        foreach (var cliente in new[] { p.Recepcion, p.Admin })
        {
            var aviso = (await ListarAsync(cliente)).Items[0];
            Assert.Equal(TiposDeNotificacion.EstadoCambiado, aviso.Tipo);
            Assert.Equal($"Orden {orden.Numero}: Listo para retirar", aviso.Titulo);
            Assert.Equal(
                "Apple iPhone 13 de Ana Pérez. Pasó de \"Reparación completada\" a \"Listo para retirar\".", aviso.Texto);
        }

        // Totales: técnico = recibido + presupuesto enviado + esperando aprobación + portal; recepción = portal + listo;
        // administrador = presupuesto + portal + listo. Todo de la misma orden.
        Assert.Equal(
            [
                TiposDeNotificacion.PresupuestoRespondidoPortal, TiposDeNotificacion.EstadoCambiado,
                TiposDeNotificacion.EstadoCambiado, TiposDeNotificacion.EquipoRecibido,
            ],
            (await ListarAsync(p.Tecnico)).Items.Select(n => n.Tipo));
        Assert.Equal(
            [TiposDeNotificacion.EstadoCambiado, TiposDeNotificacion.PresupuestoRespondidoPortal],
            (await ListarAsync(p.Recepcion)).Items.Select(n => n.Tipo));
        Assert.Equal(
            [
                TiposDeNotificacion.EstadoCambiado, TiposDeNotificacion.PresupuestoRespondidoPortal,
                TiposDeNotificacion.PresupuestoCreado,
            ],
            (await ListarAsync(p.Admin)).Items.Select(n => n.Tipo));
        Assert.Equal(4, await NoLeidasAsync(p.Tecnico));
        Assert.Equal(2, await NoLeidasAsync(p.Recepcion));
        Assert.Equal(3, await NoLeidasAsync(p.Admin));
        Assert.Equal(9, await TotalEnLaBaseAsync(api));
        Assert.All((await ListarAsync(p.Admin)).Items, n => Assert.Equal(enlace, n.Enlace));
    }

    [Fact]
    public async Task Listado_paginado_filtro_de_no_leidas_y_marcado_de_una_y_de_todas()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var p = await PersonalAsync(api);
        var ana = await AyudasPortal.CrearClienteAsync(p.Admin);

        // Cinco avisos para el técnico: uno por la recepción y cuatro cambios de estado hechos por recepción.
        var orden = await RecibirAsignadaAsync(p, ana.Id);
        await LlevarAsync(p.Recepcion, orden.Id, "en_pruebas", "en_diagnostico", "esperando_presupuesto", "cancelado");
        var todas = await ListarAsync(p.Tecnico, "?pageSize=50");
        Assert.Equal(5, todas.TotalCount);
        Assert.Equal($"Orden {orden.Numero}: Cancelado", todas.Items[0].Titulo);
        Assert.Equal(TiposDeNotificacion.EquipoRecibido, todas.Items[^1].Tipo);

        // Paginado: más nuevas primero, sin repetir ni saltear.
        var pagina1 = await ListarAsync(p.Tecnico, "?page=1&pageSize=2");
        var pagina2 = await ListarAsync(p.Tecnico, "?page=2&pageSize=2");
        var pagina3 = await ListarAsync(p.Tecnico, "?page=3&pageSize=2");
        Assert.Equal((2, 5, 3), (pagina1.Items.Count, pagina1.TotalCount, pagina1.TotalPages));
        Assert.Equal(
            todas.Items.Select(n => n.Id),
            pagina1.Items.Concat(pagina2.Items).Concat(pagina3.Items).Select(n => n.Id));
        Assert.Equal(50, (await ListarAsync(p.Tecnico, "?pageSize=100")).PageSize);

        // Marcar una: 200 con la notificación, idempotente (misma hora de lectura).
        var primera = await p.Tecnico.PostAsync($"{Ruta}/{todas.Items[0].Id}/leida", null);
        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        var marcada = (await primera.Content.ReadFromJsonAsync<NotificacionDto>())!;
        Assert.Equal(todas.Items[0].Id, marcada.Id);
        Assert.NotNull(marcada.LeidaEn);
        var segunda = await p.Tecnico.PostAsync($"{Ruta}/{todas.Items[0].Id}/leida", null);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Equal(marcada, await segunda.Content.ReadFromJsonAsync<NotificacionDto>());

        Assert.Equal(4, await NoLeidasAsync(p.Tecnico));
        var noLeidas = await ListarAsync(p.Tecnico, "?soloNoLeidas=true");
        Assert.Equal(4, noLeidas.TotalCount);
        Assert.DoesNotContain(noLeidas.Items, n => n.Id == marcada.Id);
        Assert.All(noLeidas.Items, n => Assert.Null(n.LeidaEn));
        Assert.Equal(marcada, (await ListarAsync(p.Tecnico)).Items.Single(n => n.Id == marcada.Id));

        // Marcar todas: solo las no leídas, y la segunda vez no queda ninguna.
        var todasMarcadas = await p.Tecnico.PostAsync($"{Ruta}/leidas", null);
        Assert.Equal(HttpStatusCode.OK, todasMarcadas.StatusCode);
        Assert.Equal(4, (await todasMarcadas.Content.ReadFromJsonAsync<NotificacionesMarcadasDto>())!.Marcadas);
        var otraVez = await p.Tecnico.PostAsync($"{Ruta}/leidas", null);
        Assert.Equal(0, (await otraVez.Content.ReadFromJsonAsync<NotificacionesMarcadasDto>())!.Marcadas);
        Assert.Equal(0, await NoLeidasAsync(p.Tecnico));
        Assert.Empty((await ListarAsync(p.Tecnico, "?soloNoLeidas=true")).Items);
        var leidas = await ListarAsync(p.Tecnico);
        Assert.All(leidas.Items, n => Assert.NotNull(n.LeidaEn));
        Assert.Equal(marcada.LeidaEn, leidas.Items.Single(n => n.Id == marcada.Id).LeidaEn);
    }

    [Fact]
    public async Task Nadie_ve_ni_marca_notificaciones_ajenas_y_una_ajena_responde_igual_que_una_inexistente()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var p = await PersonalAsync(api);
        var ana = await AyudasPortal.CrearClienteAsync(p.Admin);
        await RecibirAsignadaAsync(p, ana.Id);
        var delTecnico = Assert.Single((await ListarAsync(p.Tecnico)).Items);

        Assert.Empty((await ListarAsync(p.Recepcion)).Items);
        Assert.Empty((await ListarAsync(p.Admin)).Items);

        var ajena = await p.Recepcion.PostAsync($"{Ruta}/{delTecnico.Id}/leida", null);
        var inexistente = await p.Recepcion.PostAsync($"{Ruta}/{Guid.NewGuid()}/leida", null);

        Assert.Equal(HttpStatusCode.NotFound, ajena.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("notificacion_inexistente", await AyudasPortal.CodigoDeErrorAsync(ajena));
        Assert.Equal(await CuerpoComparableAsync(inexistente), await CuerpoComparableAsync(ajena));

        // Marcar todas las de otro usuario no toca las del técnico.
        var marcadas = await p.Admin.PostAsync($"{Ruta}/leidas", null);
        Assert.Equal(0, (await marcadas.Content.ReadFromJsonAsync<NotificacionesMarcadasDto>())!.Marcadas);
        Assert.Null(Assert.Single((await ListarAsync(p.Tecnico)).Items).LeidaEn);
        Assert.Equal(1, await NoLeidasAsync(p.Tecnico));
    }

    [Fact]
    public async Task Sin_sesion_responde_401_y_sin_usuario_registrado_403()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var anonimo = api.Cliente();
        var noRegistrado = api.Cliente(TestApi.CrearToken("uid-ajeno", "ajeno@x.com"));
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"{Ruta}/no-leidas")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostAsync($"{Ruta}/{id}/leida", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostAsync($"{Ruta}/leidas", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await noRegistrado.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await noRegistrado.GetAsync($"{Ruta}/no-leidas")).StatusCode);
    }

    [Fact]
    public async Task Una_accion_rechazada_no_genera_notificaciones()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var p = await PersonalAsync(api);
        var ana = await AyudasPortal.CrearClienteAsync(p.Admin);
        var orden = await RecibirAsignadaAsync(p, ana.Id);
        var antes = await TotalEnLaBaseAsync(api);

        // Transición inválida (recibido → listo para retirar), presupuesto sin ítems y entrega fuera de estado.
        var transicion = await p.Recepcion.PostAsJsonAsync(
            $"{Reparaciones}/{orden.Id}/estado", new CambiarEstadoRequest("listo_para_retirar"));
        var presupuesto = await p.Recepcion.PostAsJsonAsync(
            $"{Reparaciones}/{orden.Id}/presupuestos", new CrearVersionPresupuestoRequest([]));
        var entrega = await p.Recepcion.PostAsJsonAsync(
            $"{Reparaciones}/{orden.Id}/entrega", new EntregarOrdenRequest("30_dias", 1000m, "efectivo"));

        Assert.Equal(HttpStatusCode.Conflict, transicion.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, presupuesto.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, entrega.StatusCode);
        Assert.Equal(antes, await TotalEnLaBaseAsync(api));
        Assert.Equal(1, await NoLeidasAsync(p.Tecnico));
        Assert.Equal(0, await NoLeidasAsync(p.Recepcion));
        Assert.Equal(0, await NoLeidasAsync(p.Admin));
    }
}
