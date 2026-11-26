using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Domain.Identidad;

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
        Assert.DoesNotContain(Permisos.UsuariosVer, gestion.Permisos);
        Assert.DoesNotContain(Permisos.UsuariosGestionar, gestion.Permisos);
        Assert.DoesNotContain(Permisos.RolesVer, gestion.Permisos);
        Assert.Contains(Permisos.ReparacionesEntregar, gestion.Permisos);
        Assert.Contains(Permisos.ReparacionesReparar, gestion.Permisos);
        Assert.Contains(Permisos.PresupuestosGestionar, gestion.Permisos);
        Assert.Equal(
            [
                Permisos.ClientesVer, Permisos.DispositivosVer, Permisos.DispositivosVerImei, Permisos.PresupuestosGestionar,
                Permisos.ReparacionesCambiarEstado, Permisos.ReparacionesReparar, Permisos.ReparacionesVer,
                Permisos.ReparacionesVerDesbloqueo,
            ],
            roles.Single(r => r.Id == RolesDeSistema.TecnicoId).Permisos);
        Assert.Equal(
            [
                Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesSeguimiento, Permisos.ClientesVer,
                Permisos.DispositivosCrear, Permisos.DispositivosEditar, Permisos.DispositivosVer, Permisos.DispositivosVerImei,
                Permisos.PresupuestosGestionar, Permisos.ReparacionesCambiarEstado, Permisos.ReparacionesCrear,
                Permisos.ReparacionesEntregar, Permisos.ReparacionesVer,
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
}
