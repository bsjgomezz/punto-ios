using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

public class UsuariosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Los_roles_de_sistema_vienen_sembrados_con_sus_permisos()
    {
        using var api = await TestApi.CrearAsync(postgres);

        var roles = await api.ClienteAdministrador().GetFromJsonAsync<List<RolDto>>("/api/v1/roles");

        Assert.NotNull(roles);
        string[] esperados =
        [
            RolesDeSistema.Administrador, RolesDeSistema.RecepcionVentas, RolesDeSistema.Tecnico,
            RolesDeSistema.Gestion, RolesDeSistema.Admin2,
        ];
        Assert.Equal(esperados.Order(StringComparer.Ordinal), roles.Select(r => r.Nombre).Order(StringComparer.Ordinal));
        Assert.All(roles, r => Assert.True(r.EsDeSistema));
        Assert.Equal(Permisos.Catalogo.Count, roles.Single(r => r.Id == RolesDeSistema.AdministradorId).Permisos.Count);
        Assert.Equal(23, roles.Single(r => r.Id == RolesDeSistema.AdministradorId).Permisos.Count);
        Assert.Equal(23, roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos.Count);

        // Admin2: exactamente el catálogo completo, igual que el Administrador.
        var todos = Permisos.Catalogo.Keys.Order(StringComparer.Ordinal).ToList();
        Assert.Equal(todos, roles.Single(r => r.Id == RolesDeSistema.AdministradorId).Permisos);
        Assert.Equal(todos, roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos);

        // Gestión: todo el catálogo menos la administración de usuarios y roles.
        var gestion = roles.Single(r => r.Id == RolesDeSistema.GestionId);
        Assert.Equal(
            todos.Except(new[] { Permisos.UsuariosVer, Permisos.UsuariosGestionar, Permisos.RolesVer }),
            gestion.Permisos);
        Assert.Equal(Permisos.Catalogo.Count - 3, gestion.Permisos.Count);
        Assert.Equal(20, gestion.Permisos.Count);
        Assert.DoesNotContain(Permisos.UsuariosVer, gestion.Permisos);
        Assert.DoesNotContain(Permisos.UsuariosGestionar, gestion.Permisos);
        Assert.DoesNotContain(Permisos.RolesVer, gestion.Permisos);
        // Flujo simplificado (Fase 8b): los tres roles de administración tienen las tres acciones de la orden.
        foreach (var rolId in new[] { RolesDeSistema.AdministradorId, RolesDeSistema.Admin2Id, RolesDeSistema.GestionId })
        {
            var permisos = roles.Single(r => r.Id == rolId).Permisos;
            Assert.Contains(Permisos.ReparacionesRecepcion, permisos);
            Assert.Contains(Permisos.ReparacionesTrabajoTecnico, permisos);
            Assert.Contains(Permisos.ReparacionesCancelar, permisos);
        }

        Assert.DoesNotContain("reparaciones.cambiar_estado", Permisos.Catalogo.Keys);
        Assert.DoesNotContain("reparaciones.entregar", Permisos.Catalogo.Keys);
        Assert.Contains(Permisos.ReparacionesReparar, gestion.Permisos);
        Assert.Contains(Permisos.PresupuestosGestionar, gestion.Permisos);
        Assert.Contains(Permisos.CelularesVer, gestion.Permisos);
        Assert.Contains(Permisos.CelularesGestionar, gestion.Permisos);
        Assert.Contains(Permisos.CelularesVerImei, gestion.Permisos);
        Assert.Contains(Permisos.CelularesVerCostos, gestion.Permisos);
        Assert.Contains(Permisos.CelularesVerCostos, roles.Single(r => r.Id == RolesDeSistema.AdministradorId).Permisos);
        Assert.Contains(Permisos.CelularesVerCostos, roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos);

        // Técnico (9) y Recepción/Ventas (13) no ven costos de celulares: sus listas exactas no incluyen celulares.ver_costos.
        // Ninguno de los dos cancela órdenes; el técnico no recibe ni entrega y Recepción no hace el trabajo técnico.
        Assert.Equal(
            [
                Permisos.CelularesVer, Permisos.ClientesVer, Permisos.DispositivosVer, Permisos.DispositivosVerImei,
                Permisos.PresupuestosGestionar,
                Permisos.ReparacionesReparar, Permisos.ReparacionesTrabajoTecnico, Permisos.ReparacionesVer,
                Permisos.ReparacionesVerDesbloqueo,
            ],
            roles.Single(r => r.Id == RolesDeSistema.TecnicoId).Permisos);
        Assert.Equal(
            [
                Permisos.CelularesVer, Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesSeguimiento,
                Permisos.ClientesVer,
                Permisos.DispositivosCrear, Permisos.DispositivosEditar, Permisos.DispositivosVer, Permisos.DispositivosVerImei,
                Permisos.PresupuestosGestionar, Permisos.ReparacionesCrear, Permisos.ReparacionesRecepcion,
                Permisos.ReparacionesVer,
            ],
            roles.Single(r => r.Id == RolesDeSistema.RecepcionVentasId).Permisos);
    }

    [Fact]
    public async Task Listar_devuelve_la_respuesta_paginada()
    {
        using var api = await TestApi.CrearAsync(postgres);
        await api.RegistrarUsuarioAsync("a@x.com", RolesDeSistema.TecnicoId);
        await api.RegistrarUsuarioAsync("b@x.com", RolesDeSistema.TecnicoId);

        var pagina = await api.ClienteAdministrador()
            .GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios?page=1&pageSize=2");

        Assert.Equal(2, pagina!.Items.Count);
        Assert.Equal(3, pagina.TotalCount); // administrador inicial + 2
        Assert.Equal(2, pagina.TotalPages);
    }

    [Fact]
    public async Task Registrar_crea_el_usuario_y_luego_puede_ingresar_con_su_email_verificado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var creado = await admin.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("Nuevo@Taller.com", "Nuevo", RolesDeSistema.TecnicoId));

        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var token = TestApi.CrearToken("uid-nuevo", "nuevo@taller.com");
        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(token).GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Registrar_con_email_repetido_responde_409_y_con_email_invalido_400()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var repetido = await admin.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest(TestApi.EmailAdministrador, "Otro", RolesDeSistema.TecnicoId));
        var invalido = await admin.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("no-es-email", "Otro", RolesDeSistema.TecnicoId));

        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
    }

    [Fact]
    public async Task Quien_no_gestiona_usuarios_no_puede_registrar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var tecnico = await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId);

        var response = await api.Cliente(tecnico).PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("otro@x.com", "Otro", RolesDeSistema.TecnicoId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Desactivar_a_un_usuario_le_quita_el_acceso_y_no_se_puede_dejar_sin_administradores()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tokenTecnico = await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId);
        var pagina = await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios");
        var tecnico = pagina!.Items.Single(u => u.Email == "tec@x.com");
        var yo = pagina.Items.Single(u => u.Email == TestApi.EmailAdministrador);

        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(tokenTecnico).GetAsync("/api/v1/me")).StatusCode);

        var baja = await admin.PatchAsJsonAsync($"/api/v1/usuarios/{tecnico.Id}", new ActualizarUsuarioRequest(null, false));
        Assert.Equal(HttpStatusCode.OK, baja.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(tokenTecnico).GetAsync("/api/v1/me")).StatusCode);

        var ultimo = await admin.PatchAsJsonAsync($"/api/v1/usuarios/{yo.Id}", new ActualizarUsuarioRequest(null, false));
        Assert.Equal(HttpStatusCode.Conflict, ultimo.StatusCode);

        var inexistente = await admin.PatchAsJsonAsync($"/api/v1/usuarios/{Guid.NewGuid()}", new ActualizarUsuarioRequest(null, false));
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task Gestion_opera_el_taller_pero_no_administra_usuarios_ni_roles()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));

        // Operación del taller: clientes y reparaciones.
        Assert.Equal(HttpStatusCode.OK, (await gestion.GetAsync("/api/v1/clientes")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await gestion.PostAsJsonAsync("/api/v1/clientes",
            new CrearClienteRequest("Ana", "Pérez", "3498 111111", null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestion.GetAsync("/api/v1/reparaciones")).StatusCode);

        // Administración: sin acceso.
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.GetAsync("/api/v1/usuarios")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.GetAsync("/api/v1/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("otro@x.com", "Otro", RolesDeSistema.TecnicoId))).StatusCode);
    }

    [Fact]
    public async Task Admin2_administra_usuarios_y_roles_como_el_administrador()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));

        Assert.Equal(HttpStatusCode.OK, (await admin2.GetAsync("/api/v1/usuarios")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin2.GetAsync("/api/v1/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin2.GetAsync("/api/v1/clientes")).StatusCode);

        var creado = await admin2.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("nuevo@x.com", "Nuevo", RolesDeSistema.GestionId));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
    }

    [Fact]
    public async Task Admin2_cuenta_como_administrador_para_no_dejar_el_sistema_sin_administradores()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));
        var pagina = await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios");
        var yo = pagina!.Items.Single(u => u.Email == TestApi.EmailAdministrador);
        var otro = pagina.Items.Single(u => u.Email == "admin2@x.com");

        // Hay un Admin2 activo: se puede degradar al único Administrador.
        var degradado = await admin.PatchAsJsonAsync($"/api/v1/usuarios/{yo.Id}", new ActualizarUsuarioRequest(RolesDeSistema.GestionId, null));
        Assert.Equal(HttpStatusCode.OK, degradado.StatusCode);

        // Ahora el Admin2 es el único que gestiona usuarios: no se puede degradar ni desactivar.
        var sinAdmin = await admin2.PatchAsJsonAsync($"/api/v1/usuarios/{otro.Id}", new ActualizarUsuarioRequest(RolesDeSistema.GestionId, null));
        Assert.Equal(HttpStatusCode.Conflict, sinAdmin.StatusCode);
        Assert.Equal("ultimo_administrador", (await sinAdmin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());

        var baja = await admin2.PatchAsJsonAsync($"/api/v1/usuarios/{otro.Id}", new ActualizarUsuarioRequest(null, false));
        Assert.Equal(HttpStatusCode.Conflict, baja.StatusCode);
    }

    private static async Task<UsuarioDto> BuscarAsync(HttpClient admin, string email) =>
        (await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios"))!.Items.Single(u => u.Email == email);

    private static async Task<string?> CodigoAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    [Fact]
    public async Task Eliminar_un_usuario_sin_actividad_borra_su_cuenta_y_sus_notificaciones_y_libera_el_email()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tokenViejo = await api.RegistrarUsuarioAsync("equivocado@x.com", RolesDeSistema.TecnicoId);

        // Primer ingreso: queda vinculado a su cuenta de Firebase.
        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(tokenViejo).GetAsync("/api/v1/me")).StatusCode);
        var usuario = await BuscarAsync(admin, "equivocado@x.com");
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            db.Notificaciones.Add(Notificacion.Crear(
                LocalesDeSistema.PrincipalId, usuario.Id, TiposDeNotificacion.EquipoRecibido,
                "Equipo recibido", "Orden #1", "/reparaciones", null, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        var borrado = await admin.DeleteAsync($"/api/v1/usuarios/{usuario.Id}");

        Assert.Equal(HttpStatusCode.NoContent, borrado.StatusCode);
        var pagina = await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios");
        Assert.DoesNotContain(pagina!.Items, u => u.Id == usuario.Id);
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            Assert.False(await db.Notificaciones.IgnoreQueryFilters().AnyAsync(n => n.UsuarioId == usuario.Id));
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(tokenViejo).GetAsync("/api/v1/me")).StatusCode);

        // El email quedó libre: se registra de nuevo y se vincula a otra cuenta de Firebase.
        var registrado = await admin.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("equivocado@x.com", "Correcto", RolesDeSistema.TecnicoId));
        Assert.Equal(HttpStatusCode.Created, registrado.StatusCode);
        var tokenNuevo = TestApi.CrearToken("uid-cuenta-correcta", "equivocado@x.com");
        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(tokenNuevo).GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Eliminar_un_usuario_inexistente_responde_404_y_la_propia_cuenta_409()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var yo = await BuscarAsync(admin, TestApi.EmailAdministrador);

        var inexistente = await admin.DeleteAsync($"/api/v1/usuarios/{Guid.NewGuid()}");
        var propia = await admin.DeleteAsync($"/api/v1/usuarios/{yo.Id}");

        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("usuario_inexistente", await CodigoAsync(inexistente));
        Assert.Equal(HttpStatusCode.Conflict, propia.StatusCode);
        Assert.Equal("no_podes_eliminarte", await CodigoAsync(propia));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Eliminar_un_usuario_con_actividad_responde_409_y_lo_conserva()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId);
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = await BuscarAsync(admin, "tec@x.com");
        var vendedor = await BuscarAsync(admin, "recepcion@x.com");

        // Recepción dio de alta un cliente; al técnico le asignaron una orden que cargó el administrador.
        var alta = await recepcion.PostAsJsonAsync("/api/v1/clientes",
            new CrearClienteRequest("Ana", "Pérez", "3498 111111", null, null, null));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var cliente = (await alta.Content.ReadFromJsonAsync<ClienteDto>())!;
        var orden = await admin.PostAsJsonAsync("/api/v1/reparaciones", new RecibirEquipoRequest(
            cliente.Id, null, new EquipoNuevoRequest("Apple", "iPhone 13", null, null, null),
            "No carga", ["conector_carga"], null, tecnico.Id, null, null, null));
        Assert.Equal(HttpStatusCode.Created, orden.StatusCode);

        foreach (var usuario in new[] { tecnico, vendedor })
        {
            var response = await admin.DeleteAsync($"/api/v1/usuarios/{usuario.Id}");

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("usuario_con_historial", await CodigoAsync(response));
        }

        var pagina = await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios");
        Assert.Contains(pagina!.Items, u => u.Id == tecnico.Id);
        Assert.Contains(pagina.Items, u => u.Id == vendedor.Id);
    }

    [Fact]
    public async Task Eliminar_un_usuario_que_cargo_un_gasto_de_reacondicionamiento_responde_409()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId);
        var usuario = await BuscarAsync(admin, "gestion@x.com");
        var alta = await admin.PostAsJsonAsync("/api/v1/celulares", new CrearCelularRequest(
            "Apple", "iPhone 13", "128 GB", null, "excelente", null, "490154203237518", PrecioVenta: 450_000m));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var celularId = (await alta.Content.ReadFromJsonAsync<CelularDto>())!.Id;

        // Solo el gasto lo vincula (sin registro de auditoría a su nombre): así se prueba ese control en particular.
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var celular = await db.CelularesEnVenta.IgnoreQueryFilters().SingleAsync(c => c.Id == celularId);
            db.GastosReacondicionamiento.Add(celular.RegistrarGasto("Batería", 10_000m, usuario.Id, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
            Assert.False(await db.Auditoria.IgnoreQueryFilters().AnyAsync(r => r.UsuarioId == usuario.Id));
        }

        var response = await admin.DeleteAsync($"/api/v1/usuarios/{usuario.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("usuario_con_historial", await CodigoAsync(response));
        Assert.Contains((await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios"))!.Items, u => u.Id == usuario.Id);
    }

    [Fact]
    public async Task Quien_no_gestiona_usuarios_no_puede_eliminar_y_sin_token_responde_401()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("otro@x.com", RolesDeSistema.TecnicoId);
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var ruta = $"/api/v1/usuarios/{(await BuscarAsync(admin, "otro@x.com")).Id}";

        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.DeleteAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.DeleteAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().DeleteAsync(ruta)).StatusCode);
        Assert.Equal("otro@x.com", (await BuscarAsync(admin, "otro@x.com")).Email);
    }

    private const string RutaSolicitudes = "/api/v1/usuarios/solicitudes";

    private static async Task<List<SolicitudAccesoDto>> SolicitudesAsync(HttpClient admin) =>
        (await admin.GetFromJsonAsync<List<SolicitudAccesoDto>>(RutaSolicitudes))!;

    [Fact]
    public async Task Quien_no_esta_registrado_queda_como_solicitud_y_al_registrarlo_sale_de_la_lista_y_puede_ingresar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var pendiente = api.Cliente(TestApi.CrearToken("uid-pendiente", "Pendiente@X.com"));

        Assert.Equal(HttpStatusCode.Forbidden, (await pendiente.GetAsync("/api/v1/me")).StatusCode);

        var solicitud = Assert.Single(await SolicitudesAsync(admin));
        Assert.Equal("pendiente@x.com", solicitud.Email);
        Assert.True(solicitud.EmailVerificado);
        Assert.Equal("Usuario de prueba", solicitud.Nombre);
        Assert.Equal(solicitud.CreadaEn, solicitud.UltimaVezEn);

        var creado = await admin.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest(solicitud.Email, solicitud.Nombre!, RolesDeSistema.TecnicoId));

        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        Assert.Empty(await SolicitudesAsync(admin));
        Assert.Equal(HttpStatusCode.OK, (await pendiente.GetAsync("/api/v1/me")).StatusCode);
        Assert.Empty(await SolicitudesAsync(admin));
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        Assert.False(await db.SolicitudesAcceso.AnyAsync());
    }

    [Fact]
    public async Task La_solicitud_de_un_email_sin_verificar_se_lista_marcada_y_la_de_un_email_ya_registrado_no_se_lista()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("existente@x.com", RolesDeSistema.TecnicoId);

        var sinVerificar = api.Cliente(TestApi.CrearToken("uid-sin-verificar", "sinverificar@x.com", emailVerificado: false));
        var otraCuenta = api.Cliente(TestApi.CrearToken("uid-otra-cuenta", "existente@x.com", emailVerificado: false));
        Assert.Equal(HttpStatusCode.Forbidden, (await sinVerificar.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otraCuenta.GetAsync("/api/v1/me")).StatusCode);

        var solicitud = Assert.Single(await SolicitudesAsync(admin));
        Assert.Equal("sinverificar@x.com", solicitud.Email);
        Assert.False(solicitud.EmailVerificado);
    }

    [Fact]
    public async Task Dos_solicitudes_en_paralelo_de_la_misma_cuenta_nueva_dejan_una_sola_solicitud()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var token = TestApi.CrearToken("uid-paralelo", "paralelo@x.com");

        var respuestas = await Task.WhenAll(
            api.Cliente(token).GetAsync("/api/v1/me"),
            api.Cliente(token).GetAsync("/api/v1/me"),
            api.Cliente(token).GetAsync("/api/v1/me"));

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal("paralelo@x.com", Assert.Single(await SolicitudesAsync(api.ClienteAdministrador())).Email);
    }

    [Fact]
    public async Task Descartar_una_solicitud_responde_204_y_la_quita_y_una_inexistente_404()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.Cliente(TestApi.CrearToken("uid-descartar", "descartar@x.com")).GetAsync("/api/v1/me");
        var solicitud = Assert.Single(await SolicitudesAsync(admin));

        var descartada = await admin.DeleteAsync($"{RutaSolicitudes}/{solicitud.Id}");
        var otraVez = await admin.DeleteAsync($"{RutaSolicitudes}/{solicitud.Id}");
        var inexistente = await admin.DeleteAsync($"{RutaSolicitudes}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NoContent, descartada.StatusCode);
        Assert.Empty(await SolicitudesAsync(admin));
        Assert.Equal(HttpStatusCode.NotFound, otraVez.StatusCode);
        Assert.Equal("solicitud_inexistente", await CodigoAsync(otraVez));
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("solicitud_inexistente", await CodigoAsync(inexistente));
    }

    [Fact]
    public async Task Quien_no_gestiona_usuarios_no_ve_ni_descarta_solicitudes_y_sin_token_responde_401()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.Cliente(TestApi.CrearToken("uid-pendiente", "pendiente@x.com")).GetAsync("/api/v1/me");
        var ruta = $"{RutaSolicitudes}/{Assert.Single(await SolicitudesAsync(admin)).Id}";
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));

        foreach (var cliente in new[] { tecnico, gestion })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(RutaSolicitudes)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.DeleteAsync(ruta)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(RutaSolicitudes)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().DeleteAsync(ruta)).StatusCode);
        Assert.Single(await SolicitudesAsync(admin));
    }
}
