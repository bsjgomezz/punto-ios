using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Application.Features.Identidad.ListarCuentasCliente;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>S23.6: listado de cuentas de cliente y alta de personal desde una cuenta, con auditoría.</summary>
public class CuentasClienteEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Listado = "/api/v1/usuarios/cuentas-cliente";

    private static async Task<CuentaClienteDto> CrearCuentaAsync(
        TestApi api,
        string uid,
        string email,
        string nombre = "Usuario de prueba",
        bool verificado = true)
    {
        var cliente = api.Cliente(TestApi.CrearToken(uid, email, emailVerificado: verificado));
        var respuesta = await cliente.GetAsync("/api/v1/sesion");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var cuenta = await db.CuentasCliente.SingleAsync(c => c.FirebaseUid == uid);
        Assert.Equal(nombre, cuenta.Nombre);
        return new CuentaClienteDto(cuenta.Id, cuenta.Email, cuenta.Nombre, cuenta.EmailVerificado, cuenta.CreadaEn, cuenta.UltimoIngresoEn);
    }

    private static async Task<PagedResult<CuentaClienteDto>> ListarAsync(HttpClient admin, string query = "") =>
        (await admin.GetFromJsonAsync<PagedResult<CuentaClienteDto>>(Listado + query))!;

    private static async Task<string?> CodigoAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    [Fact]
    public async Task Listar_excluye_personal_busca_pagina_y_ordena_por_la_lista_blanca()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ana = await CrearCuentaAsync(api, "uid-ana", "ana@x.com");
        var belen = await CrearCuentaAsync(api, "uid-belen", "belen@x.com");
        await api.RegistrarUsuarioAsync("personal@x.com", RolesDeSistema.TecnicoId);

        var todos = await ListarAsync(admin);
        Assert.Equal(2, todos.TotalCount);
        Assert.Equal(new[] { ana.Id, belen.Id }.Order(), todos.Items.Select(c => c.Id).Order());

        var buscado = await ListarAsync(admin, "?buscar=ANA");
        Assert.Equal(ana.Id, Assert.Single(buscado.Items).Id);

        var pagina = await ListarAsync(admin, "?pagina=2&tamano=1&sortBy=email&sortDirection=asc");
        Assert.Equal(2, pagina.TotalCount);
        Assert.Equal(2, pagina.TotalPages);
        Assert.Equal(belen.Id, Assert.Single(pagina.Items).Id);

        // El sort whitelist cae a "creada desc" y el tamaño se topa en 50 aunque pidan más.
        var forzado = await ListarAsync(admin, "?sortBy=drop_table&sortDirection=xxx&tamano=200");
        Assert.Equal(50, forzado.PageSize);
        Assert.Equal(2, forzado.Items.Count);
    }

    [Fact]
    public async Task Sin_permiso_o_sin_token_responde_403_o_401()
    {
        using var api = await TestApi.CrearAsync(postgres);
        await CrearCuentaAsync(api, "uid-cliente", "cliente@x.com");
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var cliente = api.Cliente(TestApi.CrearToken("uid-cliente", "cliente@x.com"));

        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync(Listado)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.GetAsync(Listado)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Listado)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(Listado)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await tecnico.PostAsJsonAsync($"/api/v1/usuarios/desde-cuenta/{Guid.NewGuid()}",
                new CrearUsuarioDesdeCuentaRequest(RolesDeSistema.TecnicoId, null))).StatusCode);
    }

    [Fact]
    public async Task Pasar_a_personal_crea_el_usuario_vinculado_la_cuenta_se_conserva_y_se_audita()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var cuenta = await CrearCuentaAsync(api, "uid-nuevo", "nuevo@x.com");

        var respuesta = await admin.PostAsJsonAsync($"/api/v1/usuarios/desde-cuenta/{cuenta.Id}",
            new CrearUsuarioDesdeCuentaRequest(RolesDeSistema.TecnicoId, "Nombre elegido"));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var usuario = await respuesta.Content.ReadFromJsonAsync<UsuarioDto>();
        Assert.True(usuario!.Vinculado);
        Assert.Equal("nuevo@x.com", usuario.Email);
        Assert.Equal("Nombre elegido", usuario.Nombre);
        Assert.Equal(RolesDeSistema.Tecnico, usuario.Rol);

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        Assert.True(await db.CuentasCliente.AnyAsync(c => c.Id == cuenta.Id));
        var registro = await db.Auditoria.IgnoreQueryFilters()
            .SingleAsync(r => r.Entidad == "cuenta_cliente" && r.EntidadId == cuenta.Id);
        Assert.Equal("paso_a_personal", registro.Accion);
        // La auditoría registra quien ejecuta el paso (el administrador), no el usuario creado.
        Assert.Equal(
            (await db.Usuarios.SingleAsync(u => u.FirebaseUid == TestApi.UidAdministrador)).Id,
            registro.UsuarioId);
        Assert.True(await db.Usuarios.AnyAsync(u => u.Email == "nuevo@x.com"));
        Assert.Contains(registro.Cambios, c => c.Campo == "rol" && c.Nuevo == RolesDeSistema.Tecnico);

        // El listado ya no la muestra y el token de esa cuenta pasa a ser del personal.
        Assert.Empty((await ListarAsync(admin)).Items);
        var sesion = await SesionDtoPruebas.LeerAsync(
            api.Cliente(TestApi.CrearToken("uid-nuevo", "nuevo@x.com")).GetAsync("/api/v1/sesion"));
        Assert.IsType<PuntoIOS.Application.Features.Identidad.ObtenerSesion.SesionDto.Personal>(sesion);
    }

    [Fact]
    public async Task Pasar_a_personal_responde_404_409_y_422()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var cuenta = await CrearCuentaAsync(api, "uid-cliente", "cliente@x.com");
        var ruta = (Guid id) => $"/api/v1/usuarios/desde-cuenta/{id}";

        var inexistente = await admin.PostAsJsonAsync(ruta(Guid.NewGuid()),
            new CrearUsuarioDesdeCuentaRequest(RolesDeSistema.TecnicoId, null));
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("cuenta_inexistente", await CodigoAsync(inexistente));

        var rolInexistente = await admin.PostAsJsonAsync(ruta(cuenta.Id),
            new CrearUsuarioDesdeCuentaRequest(Guid.NewGuid(), null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rolInexistente.StatusCode);
        Assert.Equal("rol_inexistente", await CodigoAsync(rolInexistente));

        var ok = await admin.PostAsJsonAsync(ruta(cuenta.Id),
            new CrearUsuarioDesdeCuentaRequest(RolesDeSistema.TecnicoId, null));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        // Se comprueba otra vez en el handler: ni por uid ni por email se puede repetir.
        var repetida = await admin.PostAsJsonAsync(ruta(cuenta.Id),
            new CrearUsuarioDesdeCuentaRequest(RolesDeSistema.TecnicoId, null));
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
        Assert.Equal("ya_es_personal", await CodigoAsync(repetida));

        var otraCuenta = await CrearCuentaAsync(api, "uid-mismo-email", "cliente@x.com");
        var porEmail = await admin.PostAsJsonAsync(ruta(otraCuenta.Id),
            new CrearUsuarioDesdeCuentaRequest(RolesDeSistema.TecnicoId, null));
        Assert.Equal(HttpStatusCode.Conflict, porEmail.StatusCode);
        Assert.Equal("ya_es_personal", await CodigoAsync(porEmail));
    }

    [Fact]
    public async Task El_alta_por_email_de_usuario_existente_sigue_funcionando()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var creado = await api.ClienteAdministrador().PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("viejo@x.com", "Viejo", RolesDeSistema.TecnicoId));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
    }
}
