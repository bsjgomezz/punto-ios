using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Application.Features.Identidad.ListarPermisos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

public class RolesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Listar_y_catalogo_agrupado_devuelven_la_forma_acordada()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var roles = await admin.GetFromJsonAsync<List<RolDto>>("/api/v1/roles");
        Assert.NotNull(roles);
        Assert.Equal(5, roles.Count);
        Assert.All(roles, rol =>
            Assert.True(uint.TryParse(rol.Version, NumberStyles.None, CultureInfo.InvariantCulture, out _)));

        var administrador = roles.Single(r => r.Id == RolesDeSistema.AdministradorId);
        Assert.Equal(Permisos.Catalogo.Keys.Order(StringComparer.Ordinal), administrador.Permisos);
        Assert.True(administrador.EsDeSistema);
        Assert.True(administrador.EsAdministrador);
        Assert.Equal(1, administrador.CantidadUsuarios);
        Assert.Contains(Permisos.RolesGestionar, administrador.Permisos);

        var tecnico = roles.Single(r => r.Id == RolesDeSistema.TecnicoId);
        Assert.True(tecnico.EsDeSistema);
        Assert.False(tecnico.EsAdministrador);
        Assert.Equal(0, tecnico.CantidadUsuarios);

        var grupos = await admin.GetFromJsonAsync<List<GrupoPermisosDto>>("/api/v1/roles/permisos");
        Assert.NotNull(grupos);
        Assert.Equal(Permisos.OrdenDeGrupos, grupos.Select(g => g.Nombre));
        Assert.Equal(Permisos.Catalogo.Count, grupos.Sum(g => g.Permisos.Count));
        Assert.All(grupos, grupo =>
        {
            Assert.All(grupo.Permisos, p =>
            {
                Assert.Equal(grupo.Nombre, p.Grupo);
                Assert.Equal(Permisos.Catalogo[p.Codigo], p.Descripcion);
            });
        });
        Assert.Contains(grupos.SelectMany(g => g.Permisos), p => p.Codigo == Permisos.RolesGestionar);
    }

    [Fact]
    public async Task Solo_quien_tiene_roles_ver_lee_y_solo_quien_tiene_roles_gestionar_escribe()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));
        var cuerpo = Nuevo("Otro rol", Permisos.ClientesVer);

        foreach (var cliente in new[] { tecnico, gestion })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/v1/roles")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/v1/roles/permisos")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsJsonAsync("/api/v1/roles", cuerpo)).StatusCode);
        }

        // Admin2 conserva roles.ver (puede ver la lista), pero no roles.gestionar.
        Assert.Equal(HttpStatusCode.OK, (await admin2.GetAsync("/api/v1/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin2.PostAsJsonAsync("/api/v1/roles", cuerpo)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin2.DeleteAsync($"/api/v1/roles/{Guid.NewGuid()}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync("/api/v1/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().PostAsJsonAsync("/api/v1/roles", cuerpo)).StatusCode);
    }

    [Fact]
    public async Task Crear_editar_y_eliminar_un_rol_queda_auditado_y_devuelve_version_utilizable()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var alta = await admin.PostAsJsonAsync("/api/v1/roles", Nuevo("Consulta Época", Permisos.ClientesVer));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var creado = (await alta.Content.ReadFromJsonAsync<RolDto>())!;
        Assert.True(uint.TryParse(creado.Version, out var versionInicial));
        Assert.True(versionInicial > 0);
        Assert.Equal([Permisos.ClientesVer], creado.Permisos);
        Assert.Equal(0, creado.CantidadUsuarios);
        Assert.False(creado.EsDeSistema);

        var duplicado = await admin.PostAsJsonAsync("/api/v1/roles", Nuevo(" cónsulta época ", Permisos.ClientesVer));
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);
        Assert.Equal("rol_duplicado", await CodigoAsync(duplicado));

        var invalido = await admin.PostAsJsonAsync("/api/v1/roles", Nuevo("a", Permisos.ClientesVer));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalido.StatusCode);
        Assert.Equal("rol_invalido", await CodigoAsync(invalido));

        var desconocido = await admin.PostAsJsonAsync("/api/v1/roles", Nuevo("Otro", "permiso.inexistente"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, desconocido.StatusCode);
        Assert.Equal("permiso_inexistente", await CodigoAsync(desconocido));

        var repetido = await admin.PostAsJsonAsync("/api/v1/roles",
            Nuevo("Otro más", Permisos.ClientesVer, Permisos.ClientesVer));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, repetido.StatusCode);
        Assert.Equal("rol_invalido", await CodigoAsync(repetido));

        var cambio = await admin.PutAsJsonAsync($"/api/v1/roles/{creado.Id}",
            new ActualizarRolRequest("Lectura Época", "Solo consultas", [Permisos.DispositivosVer], creado.Version));
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);
        var editado = (await cambio.Content.ReadFromJsonAsync<RolDto>())!;
        Assert.Equal("Lectura Época", editado.Nombre);
        Assert.Equal([Permisos.DispositivosVer], editado.Permisos);
        Assert.True(uint.TryParse(editado.Version, out var versionFinal));
        Assert.NotEqual(versionInicial, versionFinal);

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var registros = await db.Auditoria.IgnoreQueryFilters()
                .Where(r => r.Entidad == EntidadesAuditadas.Rol && r.EntidadId == creado.Id)
                .OrderBy(r => r.Fecha).ToListAsync();

            Assert.Equal(2, registros.Count);
            Assert.Equal(LocalesDeSistema.PrincipalId, registros[0].LocalId);
            Assert.NotNull(registros[0].UsuarioId);
            Assert.Equal(AccionesAuditadas.Creado, registros[0].Accion);
            Assert.Contains(new CambioDeCampo("nombre", null, "Consulta Época"), registros[0].Cambios);
            Assert.Contains(new CambioDeCampo("permisos_agregados", null, Permisos.ClientesVer), registros[0].Cambios);

            Assert.Equal(AccionesAuditadas.Editado, registros[1].Accion);
            Assert.Contains(new CambioDeCampo("nombre", "Consulta Época", "Lectura Época"), registros[1].Cambios);
            Assert.Contains(new CambioDeCampo("permisos_agregados", null, Permisos.DispositivosVer), registros[1].Cambios);
            Assert.Contains(new CambioDeCampo("permisos_quitados", null, Permisos.ClientesVer), registros[1].Cambios);
        }

        var baja = await admin.DeleteAsync($"/api/v1/roles/{creado.Id}");
        Assert.Equal(HttpStatusCode.NoContent, baja.StatusCode);
        var despues = await admin.GetFromJsonAsync<List<RolDto>>("/api/v1/roles");
        Assert.NotNull(despues);
        Assert.DoesNotContain(creado, despues);

        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var eliminado = await db.Auditoria.IgnoreQueryFilters()
                .SingleAsync(r => r.Entidad == EntidadesAuditadas.Rol
                    && r.EntidadId == creado.Id && r.Accion == AccionesAuditadas.Eliminado);
            Assert.Contains(new CambioDeCampo("nombre", "Lectura Época", null), eliminado.Cambios);
        }
    }

    [Fact]
    public async Task Una_edicion_con_la_version_vieja_responde_rol_modificado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var alta = await admin.PostAsJsonAsync("/api/v1/roles", Nuevo(" Concurrencia ", Permisos.ClientesVer));
        var creado = (await alta.Content.ReadFromJsonAsync<RolDto>())!;

        var primera = await admin.PutAsJsonAsync($"/api/v1/roles/{creado.Id}",
            new ActualizarRolRequest(creado.Nombre, "Primera", [Permisos.ClientesVer], creado.Version));
        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);

        var segunda = await admin.PutAsJsonAsync($"/api/v1/roles/{creado.Id}",
            new ActualizarRolRequest(creado.Nombre, "Segunda", [Permisos.ClientesVer], creado.Version));
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("rol_modificado", await CodigoAsync(segunda));

        var actualizado = (await primera.Content.ReadFromJsonAsync<RolDto>())!;
        var tercera = await admin.PutAsJsonAsync($"/api/v1/roles/{creado.Id}",
            new ActualizarRolRequest(creado.Nombre, "Tercera", [Permisos.ClientesVer], actualizado.Version));
        Assert.Equal(HttpStatusCode.OK, tercera.StatusCode);
    }

    [Fact]
    public async Task Cambiar_permisos_rige_en_la_siguiente_solicitud_sin_volver_a_ingresar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var alta = await admin.PostAsJsonAsync("/api/v1/roles", Nuevo("Consultas", Permisos.ClientesVer));
        var rol = (await alta.Content.ReadFromJsonAsync<RolDto>())!;
        var token = await api.RegistrarUsuarioAsync("consulta@x.com", rol.Id);
        var consulta = api.Cliente(token);

        Assert.Equal(HttpStatusCode.OK, (await consulta.GetAsync("/api/v1/clientes")).StatusCode);

        var cambio = await admin.PutAsJsonAsync($"/api/v1/roles/{rol.Id}",
            new ActualizarRolRequest(rol.Nombre, rol.Descripcion, [Permisos.DispositivosVer], rol.Version));
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await consulta.GetAsync("/api/v1/clientes")).StatusCode);
        // El permiso nuevo sí se aplica: la ruta existe y responde 404 (no 403) para un id inexistente.
        Assert.Equal(HttpStatusCode.NotFound,
            (await consulta.GetAsync($"/api/v1/dispositivos/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task El_administrador_siempre_tiene_todos_los_permisos_y_no_cambia_de_nombre()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var rol = (await admin.GetFromJsonAsync<List<RolDto>>("/api/v1/roles"))!
            .Single(r => r.Id == RolesDeSistema.AdministradorId);
        var todos = Permisos.Catalogo.Keys.ToList();

        var renombrado = await admin.PutAsJsonAsync($"/api/v1/roles/{rol.Id}",
            new ActualizarRolRequest("Otro nombre", rol.Descripcion, todos, rol.Version));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, renombrado.StatusCode);
        Assert.Equal("rol_administrador_protegido", await CodigoAsync(renombrado));

        var sinUno = await admin.PutAsJsonAsync($"/api/v1/roles/{rol.Id}",
            new ActualizarRolRequest(rol.Nombre, rol.Descripcion,
                todos.Except([Permisos.RolesGestionar]).ToList(), rol.Version));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sinUno.StatusCode);
        Assert.Equal("rol_administrador_protegido", await CodigoAsync(sinUno));

        var descripcion = await admin.PutAsJsonAsync($"/api/v1/roles/{rol.Id}",
            new ActualizarRolRequest(rol.Nombre, "Acceso total (revisado)", todos, rol.Version));
        Assert.Equal(HttpStatusCode.OK, descripcion.StatusCode);
        var actualizado = (await descripcion.Content.ReadFromJsonAsync<RolDto>())!;
        Assert.Equal(RolesDeSistema.Administrador, actualizado.Nombre);
        Assert.Equal(Permisos.Catalogo.Count, actualizado.Permisos.Count);
    }

    [Fact]
    public async Task No_se_eliminan_roles_de_sistema_ni_roles_con_personas_asignadas()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var sistema = await admin.DeleteAsync($"/api/v1/roles/{RolesDeSistema.TecnicoId}");
        Assert.Equal(HttpStatusCode.Conflict, sistema.StatusCode);
        Assert.Equal("rol_de_sistema", await CodigoAsync(sistema));

        var administrador = await admin.DeleteAsync($"/api/v1/roles/{RolesDeSistema.AdministradorId}");
        Assert.Equal(HttpStatusCode.Conflict, administrador.StatusCode);
        Assert.Equal("rol_administrador_protegido", await CodigoAsync(administrador));

        var alta = await admin.PostAsJsonAsync("/api/v1/roles", Nuevo("Con gente", Permisos.ClientesVer));
        var conGente = (await alta.Content.ReadFromJsonAsync<RolDto>())!;
        await api.RegistrarUsuarioAsync("asignado@x.com", conGente.Id);

        var ocupado = await admin.DeleteAsync($"/api/v1/roles/{conGente.Id}");
        Assert.Equal(HttpStatusCode.Conflict, ocupado.StatusCode);
        var cuerpoOcupado = (await ocupado.Content.ReadFromJsonAsync<JsonElement>())!;
        Assert.Equal("rol_con_usuarios", cuerpoOcupado.GetProperty("codigo").GetString());
        Assert.Equal(1, cuerpoOcupado.GetProperty("cantidadUsuarios").GetInt32());

        var libre = await admin.PostAsJsonAsync("/api/v1/roles", Nuevo("Sin gente", Permisos.ClientesVer));
        var sinGente = (await libre.Content.ReadFromJsonAsync<RolDto>())!;
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/v1/roles/{sinGente.Id}")).StatusCode);

        var inexistente = await admin.DeleteAsync($"/api/v1/roles/{sinGente.Id}");
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("rol_inexistente", await CodigoAsync(inexistente));
    }

    private static CrearRolRequest Nuevo(string nombre, params string[] permisos) =>
        new(nombre, "Descripción de prueba", permisos);

    private static async Task<string?> CodigoAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();
}
