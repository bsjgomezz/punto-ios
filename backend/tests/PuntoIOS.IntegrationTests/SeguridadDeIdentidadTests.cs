using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>Quién puede dar, cambiar o quitar accesos: nadie se da a sí mismo ni a otro más de lo que tiene.</summary>
public class SeguridadDeIdentidadTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Usuarios = "/api/v1/usuarios";
    private const string Roles = "/api/v1/roles";

    [Fact]
    public async Task Admin2_no_puede_crear_ni_tocar_a_un_administrador_pero_si_al_resto()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));
        await api.RegistrarUsuarioAsync("jefe2@x.com", RolesDeSistema.AdministradorId);
        await api.RegistrarUsuarioAsync("jefe-inactivo@x.com", RolesDeSistema.AdministradorId, activo: false);
        await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId);
        var jefe = await BuscarAsync(admin, "jefe2@x.com");
        var inactivo = await BuscarAsync(admin, "jefe-inactivo@x.com");
        var tecnico = await BuscarAsync(admin, "tec@x.com");
        var cuentaId = await CrearCuentaAsync(api, "uid-cuenta", "cuenta@x.com");

        await EsAsync(HttpStatusCode.Forbidden, "solo_administrador", await admin2.PostAsJsonAsync(
            Usuarios, new RegistrarUsuarioRequest("yo-otra-vez@x.com", "Yo", RolesDeSistema.AdministradorId)));
        await EsAsync(HttpStatusCode.Forbidden, "solo_administrador", await admin2.PostAsJsonAsync(
            $"{Usuarios}/desde-cuenta/{cuentaId}", new CrearUsuarioDesdeCuentaRequest(RolesDeSistema.AdministradorId, null)));
        await EsAsync(HttpStatusCode.Forbidden, "solo_administrador", await admin2.PatchAsJsonAsync(
            $"{Usuarios}/{tecnico.Id}", new ActualizarUsuarioRequest(RolesDeSistema.AdministradorId, null)));
        await EsAsync(HttpStatusCode.Forbidden, "solo_administrador", await admin2.PatchAsJsonAsync(
            $"{Usuarios}/{jefe.Id}", new ActualizarUsuarioRequest(RolesDeSistema.TecnicoId, null)));
        await EsAsync(HttpStatusCode.Forbidden, "solo_administrador", await admin2.PatchAsJsonAsync(
            $"{Usuarios}/{jefe.Id}", new ActualizarUsuarioRequest(null, false)));
        await EsAsync(HttpStatusCode.Forbidden, "solo_administrador", await admin2.PatchAsJsonAsync(
            $"{Usuarios}/{inactivo.Id}", new ActualizarUsuarioRequest(null, true)));
        await EsAsync(HttpStatusCode.Forbidden, "solo_administrador", await admin2.DeleteAsync($"{Usuarios}/{jefe.Id}"));

        // Al resto del personal lo sigue gestionando.
        var ruta = $"{Usuarios}/{tecnico.Id}";
        Assert.Equal(HttpStatusCode.OK, (await admin2.PatchAsJsonAsync(
            ruta, new ActualizarUsuarioRequest(RolesDeSistema.Admin2Id, null))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin2.PatchAsJsonAsync(
            ruta, new ActualizarUsuarioRequest(RolesDeSistema.GestionId, false))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin2.PatchAsJsonAsync(
            ruta, new ActualizarUsuarioRequest(null, true))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin2.DeleteAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin2.PostAsJsonAsync(
            $"{Usuarios}/desde-cuenta/{cuentaId}", new CrearUsuarioDesdeCuentaRequest(RolesDeSistema.TecnicoId, null))).StatusCode);

        // Y el Administrador puede todo lo demás, también con otro Administrador.
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(
            Usuarios, new RegistrarUsuarioRequest("jefe3@x.com", "Jefe", RolesDeSistema.AdministradorId))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync(
            $"{Usuarios}/{jefe.Id}", new ActualizarUsuarioRequest(null, false))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Usuarios}/{jefe.Id}")).StatusCode);
    }

    [Fact]
    public async Task Nadie_asigna_un_rol_con_permisos_que_no_tiene()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var encargado = await CrearRolAsync(admin, "Encargado", Permisos.UsuariosVer, Permisos.UsuariosGestionar, Permisos.ClientesVer);
        var lector = await CrearRolAsync(admin, "Lector", Permisos.ClientesVer);
        var cliente = api.Cliente(await api.RegistrarUsuarioAsync("encargado@x.com", encargado.Id));
        await api.RegistrarUsuarioAsync("otro@x.com", lector.Id);
        var otro = await BuscarAsync(admin, "otro@x.com");

        await EsAsync(HttpStatusCode.Forbidden, "rol_con_mas_permisos", await cliente.PostAsJsonAsync(
            Usuarios, new RegistrarUsuarioRequest("a@x.com", "A", RolesDeSistema.GestionId)));
        await EsAsync(HttpStatusCode.Forbidden, "rol_con_mas_permisos", await cliente.PatchAsJsonAsync(
            $"{Usuarios}/{otro.Id}", new ActualizarUsuarioRequest(RolesDeSistema.TecnicoId, null)));
        Assert.Equal(HttpStatusCode.Created, (await cliente.PostAsJsonAsync(
            Usuarios, new RegistrarUsuarioRequest("b@x.com", "B", lector.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.PatchAsJsonAsync(
            $"{Usuarios}/{otro.Id}", new ActualizarUsuarioRequest(encargado.Id, null))).StatusCode);
    }

    [Fact]
    public async Task Nadie_crea_ni_edita_un_rol_sumandole_permisos_que_no_tiene()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var propio = await CrearRolAsync(admin, "Arma roles", Permisos.RolesVer, Permisos.RolesGestionar, Permisos.ClientesVer);
        var ajeno = await CrearRolAsync(admin, "Con retiros", Permisos.FinanzasRetiros);
        var cliente = api.Cliente(await api.RegistrarUsuarioAsync("roles@x.com", propio.Id));

        await EsAsync(HttpStatusCode.Forbidden, "permiso_que_no_tenes", await cliente.PostAsJsonAsync(
            Roles, new CrearRolRequest("Trampa", "", [Permisos.UsuariosGestionar])));
        await EsAsync(HttpStatusCode.Forbidden, "permiso_que_no_tenes", await cliente.PutAsJsonAsync(
            $"{Roles}/{propio.Id}",
            new ActualizarRolRequest(propio.Nombre, "", [.. propio.Permisos, Permisos.FinanzasRetiros], propio.Version)));

        // Lo que el rol ya tenía se conserva: solo se controla lo que se agrega.
        var ok = await cliente.PutAsJsonAsync(
            $"{Roles}/{ajeno.Id}",
            new ActualizarRolRequest("Con retiros y clientes", "", [Permisos.FinanzasRetiros, Permisos.ClientesVer], ajeno.Version));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await cliente.PostAsJsonAsync(
            Roles, new CrearRolRequest("Solo mira", "", [Permisos.ClientesVer]))).StatusCode);
    }

    [Fact]
    public async Task Nadie_cambia_su_propio_rol_ni_se_desactiva()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));
        var yo = await BuscarAsync(admin, "admin2@x.com");

        await EsAsync(HttpStatusCode.Conflict, "no_podes_cambiarte", await admin2.PatchAsJsonAsync(
            $"{Usuarios}/{yo.Id}", new ActualizarUsuarioRequest(RolesDeSistema.TecnicoId, null)));
        await EsAsync(HttpStatusCode.Conflict, "no_podes_cambiarte", await admin2.PatchAsJsonAsync(
            $"{Usuarios}/{yo.Id}", new ActualizarUsuarioRequest(null, false)));

        // Mandar lo mismo que ya tiene no es un cambio.
        Assert.Equal(HttpStatusCode.OK, (await admin2.PatchAsJsonAsync(
            $"{Usuarios}/{yo.Id}", new ActualizarUsuarioRequest(RolesDeSistema.Admin2Id, true))).StatusCode);
    }

    [Theory]
    [InlineData("degradar")]
    [InlineData("desactivar")]
    [InlineData("eliminar")]
    public async Task Dos_administradores_que_se_sacan_a_la_vez_nunca_dejan_el_sistema_sin_administrador(string accion)
    {
        using var api = await TestApi.CrearAsync(postgres);
        var a = api.ClienteAdministrador();
        var b = api.Cliente(await api.RegistrarUsuarioAsync("jefe2@x.com", RolesDeSistema.AdministradorId));
        Assert.Equal(HttpStatusCode.OK, (await b.GetAsync("/api/v1/me")).StatusCode);

        for (var vuelta = 0; vuelta < 5; vuelta++)
        {
            var idA = (await BuscarAsync(a, TestApi.EmailAdministrador)).Id;
            var idB = (await BuscarAsync(a, "jefe2@x.com")).Id;
            var respuestas = await Task.WhenAll(SacarAsync(a, idB, accion), SacarAsync(b, idA, accion));

            await using var scope = api.Servicios.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            Assert.Equal(1, await db.Usuarios.CountAsync(u => u.Activo && u.RolId == RolesDeSistema.AdministradorId));
            Assert.Single(respuestas, r => r.IsSuccessStatusCode);

            // Se vuelve a dejar como estaba para la próxima vuelta.
            var rol = await db.Roles.SingleAsync(r => r.Id == RolesDeSistema.AdministradorId);
            foreach (var (email, uid) in new[] { (TestApi.EmailAdministrador, TestApi.UidAdministrador), ("jefe2@x.com", "uid-jefe2@x.com") })
            {
                var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == email);
                if (usuario is null)
                {
                    usuario = Usuario.Registrar(email, email, rol, DateTimeOffset.UtcNow);
                    usuario.VincularFirebase(uid, DateTimeOffset.UtcNow);
                    db.Usuarios.Add(usuario);
                }

                usuario.CambiarRol(rol);
                usuario.Activar();
            }

            // Sin su rastro en la auditoría se los puede volver a eliminar en la vuelta que sigue.
            db.Auditoria.RemoveRange(await db.Auditoria.IgnoreQueryFilters().ToListAsync());
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Pasar_a_personal_una_cuenta_con_el_email_sin_verificar_responde_409()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var cuentaId = await CrearCuentaAsync(api, "uid-trucho", "dueno-de-otro@x.com", verificado: false);
        var ruta = $"{Usuarios}/desde-cuenta/{cuentaId}";
        var pedido = new CrearUsuarioDesdeCuentaRequest(RolesDeSistema.TecnicoId, null);

        await EsAsync(HttpStatusCode.Conflict, "email_sin_verificar", await admin.PostAsJsonAsync(ruta, pedido));
        Assert.DoesNotContain(
            (await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>(Usuarios))!.Items, u => u.Email == "dueno-de-otro@x.com");

        // La misma persona verifica su email, vuelve a entrar y ahí sí.
        Assert.Equal(cuentaId, await CrearCuentaAsync(api, "uid-trucho", "dueno-de-otro@x.com"));
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(ruta, pedido)).StatusCode);
    }

    [Fact]
    public async Task El_alta_los_cambios_y_la_baja_de_personal_quedan_en_la_auditoria()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var alta = await admin.PostAsJsonAsync(Usuarios, new RegistrarUsuarioRequest("nueva.persona@x.com", "Nueva", RolesDeSistema.TecnicoId));
        var id = (await alta.Content.ReadFromJsonAsync<UsuarioDto>())!.Id;
        var ruta = $"{Usuarios}/{id}";

        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync(ruta, new ActualizarUsuarioRequest(RolesDeSistema.GestionId, null))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync(ruta, new ActualizarUsuarioRequest(null, false))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync(ruta, new ActualizarUsuarioRequest(null, false))).StatusCode); // sin cambios: no se anota
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync(ruta, new ActualizarUsuarioRequest(null, true))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(ruta)).StatusCode);

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var registros = await db.Auditoria.IgnoreQueryFilters()
            .Where(r => r.Entidad == "usuario" && r.EntidadId == id).OrderBy(r => r.Fecha).ThenBy(r => r.Id).ToListAsync();
        var autor = (await db.Usuarios.SingleAsync(u => u.Email == TestApi.EmailAdministrador)).Id;

        Assert.Equal(["creado", "editado", "editado", "editado", "eliminado"], registros.Select(r => r.Accion));
        Assert.All(registros, r => Assert.Equal(autor, r.UsuarioId));
        Assert.Contains(new CambioDeCampo("rol", null, RolesDeSistema.Tecnico), registros[0].Cambios);
        Assert.Contains(new CambioDeCampo("nombre", null, "Nueva"), registros[0].Cambios);
        Assert.Contains(new CambioDeCampo("email", null, "nu***@x.com"), registros[0].Cambios);
        Assert.Equal([new CambioDeCampo("rol", RolesDeSistema.Tecnico, RolesDeSistema.Gestion)], registros[1].Cambios);
        Assert.Equal([new CambioDeCampo("activo", "si", "no")], registros[2].Cambios);
        Assert.Equal([new CambioDeCampo("activo", "no", "si")], registros[3].Cambios);
        Assert.Contains(new CambioDeCampo("rol", RolesDeSistema.Gestion, null), registros[4].Cambios);
        Assert.Contains(new CambioDeCampo("email", "nu***@x.com", null), registros[4].Cambios);
        Assert.DoesNotContain(registros.SelectMany(r => r.Cambios), c =>
            (c.Anterior + c.Nuevo).Contains("nueva.persona@x.com", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cambiar_los_ajustes_del_presupuesto_queda_en_la_auditoria()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        const string ruta = "/api/v1/reparaciones/presupuesto/ajustes";

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(ruta, new { multiplicadorRepuesto = 2.5m, manoDeObraBase = 25000m, bloqueado = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(ruta, new { multiplicadorRepuesto = 2.5m, manoDeObraBase = 30000m })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(ruta, new { multiplicadorRepuesto = 2.5m, manoDeObraBase = 30000m })).StatusCode); // sin cambios

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var registros = await db.Auditoria.IgnoreQueryFilters()
            .Where(r => r.Entidad == EntidadesAuditadas.Local && r.Accion == AccionesAuditadas.Editado).OrderBy(r => r.Fecha).ToListAsync();

        Assert.Equal(2, registros.Count);
        Assert.All(registros, r =>
        {
            Assert.Equal(LocalesDeSistema.PrincipalId, r.EntidadId);
            Assert.NotNull(r.UsuarioId);
        });
        Assert.Contains(new CambioDeCampo("multiplicador_repuesto", "2.00", "2.50"), registros[0].Cambios);
        Assert.Contains(new CambioDeCampo("mano_de_obra_base", "20000.00", "25000.00"), registros[0].Cambios);
        Assert.Contains(new CambioDeCampo("bloqueado", "no", "si"), registros[0].Cambios);
        Assert.Equal([new CambioDeCampo("mano_de_obra_base", "25000.00", "30000.00")], registros[1].Cambios);
    }

    private static Task<HttpResponseMessage> SacarAsync(HttpClient cliente, Guid id, string accion) => accion switch
    {
        "degradar" => cliente.PatchAsJsonAsync($"{Usuarios}/{id}", new ActualizarUsuarioRequest(RolesDeSistema.TecnicoId, null)),
        "desactivar" => cliente.PatchAsJsonAsync($"{Usuarios}/{id}", new ActualizarUsuarioRequest(null, false)),
        _ => cliente.DeleteAsync($"{Usuarios}/{id}"),
    };

    private static async Task<RolDto> CrearRolAsync(HttpClient admin, string nombre, params string[] permisos)
    {
        var respuesta = await admin.PostAsJsonAsync(Roles, new CrearRolRequest(nombre, "", permisos));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<RolDto>())!;
    }

    private static async Task<Guid> CrearCuentaAsync(TestApi api, string uid, string email, bool verificado = true)
    {
        var sesion = await api.Cliente(TestApi.CrearToken(uid, email, emailVerificado: verificado)).GetAsync("/api/v1/sesion");
        Assert.Equal(HttpStatusCode.OK, sesion.StatusCode);
        await using var scope = api.Servicios.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>()
            .CuentasCliente.SingleAsync(c => c.FirebaseUid == uid)).Id;
    }

    private static async Task<UsuarioDto> BuscarAsync(HttpClient admin, string email) =>
        (await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>(Usuarios))!.Items.Single(u => u.Email == email);

    private static async Task EsAsync(HttpStatusCode estado, string codigo, HttpResponseMessage respuesta)
    {
        Assert.Equal(
            (estado, codigo),
            (respuesta.StatusCode, (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString()));
    }
}
