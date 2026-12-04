using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Clientes.CuentasWeb;
using PuntoIOS.Application.Features.Clientes.SeguimientoCliente;
using PuntoIOS.Application.Features.Dispositivos;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// S23.8b contra PostgreSQL real: cuentas web sin ficha en Clientes, crear la ficha desde una cuenta, vincular y
/// desvincular por el personal y anular una ficha duplicada pasando todo a la nueva. Requiere la migración
/// <c>CuentasWebEnClientes</c>.
/// </summary>
public class CuentasWebEnClientesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/clientes";
    private const string Telefono = "3498 777777";

    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["Portal:ConsultasPorMinutoPorIp"] = "10000",
        ["Portal:ConsultasPorMinutoPorCodigo"] = "10000",
        ["Portal:IntentosInvalidosParaBloquear"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    /// <summary>Crea la cuenta web como el frontend (GET /sesion), opcionalmente guarda el perfil y devuelve su id.</summary>
    private static async Task<Guid> CuentaWebAsync(TestApi api, string email, PerfilRequest? perfil = null)
    {
        var uid = "uid-web-" + email;
        var http = api.Cliente(TestApi.CrearToken(uid, email));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        if (perfil is not null)
        {
            Assert.Equal(HttpStatusCode.OK, (await http.PutAsJsonAsync("/api/v1/mi-cuenta/perfil", perfil)).StatusCode);
        }

        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        return (await db.CuentasCliente.SingleAsync(c => c.FirebaseUid == uid)).Id;
    }

    private static CrearClienteRequest Alta(
        string nombre = "Ana",
        string apellido = "Pérez",
        string telefono = Telefono,
        bool permitirDuplicado = false,
        Guid? cuentaWebId = null,
        Guid? anularClienteId = null) =>
        new(nombre, apellido, telefono, null, null, null, permitirDuplicado, null, cuentaWebId, anularClienteId);

    private static async Task<ClienteDto> CrearAsync(HttpClient http, CrearClienteRequest alta)
    {
        var respuesta = await http.PostAsJsonAsync(Ruta, alta);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ClienteDto>())!;
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static async Task<List<string>> AccionesAsync(HttpClient admin, Guid clienteId) =>
        (await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{clienteId}/historial"))!
            .Items.Select(h => h.Accion).ToList();

    [Fact]
    public async Task Cuentas_web_sin_ficha_excluye_personal_y_vinculadas_y_busca_por_email_nombre_apellido_y_telefono()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ana = await CuentaWebAsync(
            api, "ana@x.com", new PerfilRequest("Ana", "Pérez", "+54 9 3498 55-5555", "San Justo", "santa_fe"));
        var belen = await CuentaWebAsync(api, "belen@x.com", new PerfilRequest("Belén", "Gómez", "3498 666666"));
        var luego = await CuentaWebAsync(api, "luego@x.com", new PerfilRequest("Luego", "Personal"));
        await api.RegistrarUsuarioAsync("luego@x.com", RolesDeSistema.TecnicoId);

        // Belén ya tiene ficha: deja de figurar.
        var fichaDeBelen = await CrearAsync(admin, Alta("Belén", "Gómez", "3498 666666", cuentaWebId: belen));
        Assert.Equal(belen, fichaDeBelen.CuentaWeb!.Id);

        async Task<List<Guid>> Buscar(string? q = null) =>
            (await admin.GetFromJsonAsync<PagedResult<CuentaWebDto>>(
                $"{Ruta}/cuentas-web" + (q is null ? string.Empty : $"?buscar={Uri.EscapeDataString(q)}")))!
                .Items.Select(c => c.Id).ToList();

        Assert.Equal([ana], await Buscar());
        Assert.Equal([ana], await Buscar("pérez"));
        Assert.Equal([ana], await Buscar("ANA@X"));
        Assert.Equal([ana], await Buscar("ana pérez"));
        Assert.Equal([ana], await Buscar("3498555555"));
        Assert.Equal([ana], await Buscar("555-555"));
        Assert.Empty(await Buscar("gómez"));
        Assert.Empty(await Buscar("zzz"));
        Assert.Empty(await Buscar("%"));

        var pagina = await admin.GetFromJsonAsync<PagedResult<CuentaWebDto>>($"{Ruta}/cuentas-web?page=1&pageSize=1");
        Assert.Equal(1, pagina!.TotalCount);

        var detalle = await admin.GetFromJsonAsync<CuentaWebDto>($"{Ruta}/cuentas-web/{ana}");
        Assert.Equal("ana@x.com", detalle!.Email);
        Assert.Equal("Pérez", detalle.Apellido);
        Assert.Equal("+54 9 3498 55-5555", detalle.Telefono);
        Assert.Equal("Santa Fe", detalle.ProvinciaNombre);

        var delPersonal = await admin.GetAsync($"{Ruta}/cuentas-web/{luego}");
        Assert.Equal(HttpStatusCode.NotFound, delPersonal.StatusCode);
        Assert.Equal("cuenta_inexistente", await CodigoAsync(delPersonal));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Ruta}/cuentas-web/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Crear_la_ficha_desde_una_cuenta_web_la_vincula_y_la_persona_ve_sus_reparaciones()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var cuenta = await CuentaWebAsync(api, "ana@x.com", new PerfilRequest("Ana", "Pérez", Telefono));

        var ficha = await CrearAsync(admin, Alta(cuentaWebId: cuenta));

        Assert.Equal(new CuentaWebVinculadaDto(cuenta, "ana@x.com"), ficha.CuentaWeb);
        var listado = await admin.GetFromJsonAsync<PagedResult<ClienteDto>>(Ruta);
        Assert.Equal("ana@x.com", Assert.Single(listado!.Items).CuentaWeb!.Email);
        // Las dos entradas tienen la misma fecha: se compara sin orden.
        Assert.Equal(
            new[] { "creado", "cuenta_web_vinculada" },
            (await AccionesAsync(admin, ficha.Id)).Order(StringComparer.Ordinal));

        var persona = api.Cliente(TestApi.CrearToken("uid-web-ana@x.com", "ana@x.com"));
        var perfil = await persona.GetFromJsonAsync<PerfilDto>("/api/v1/mi-cuenta/perfil");
        Assert.True(perfil!.Vinculada);
        Assert.Equal(HttpStatusCode.OK, (await persona.GetAsync("/api/v1/mi-cuenta/reparaciones")).StatusCode);

        // La misma cuenta no se vincula con una segunda ficha.
        var otra = await admin.PostAsJsonAsync(Ruta, Alta("Ana", "Gómez", "3498 888888", cuentaWebId: cuenta));
        Assert.Equal(HttpStatusCode.Conflict, otra.StatusCode);
        Assert.Equal("cuenta_ya_vinculada", await CodigoAsync(otra));

        var inexistente = await admin.PostAsJsonAsync(Ruta, Alta("Eva", "Ruiz", "3498 999999", cuentaWebId: Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("cuenta_inexistente", await CodigoAsync(inexistente));
    }

    [Fact]
    public async Task Vincular_y_desvincular_por_el_personal_queda_en_el_historial_y_respeta_un_vinculo_por_ficha()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ficha = await CrearAsync(admin, Alta());
        var cuenta = await CuentaWebAsync(api, "ana@x.com");
        var otraCuenta = await CuentaWebAsync(api, "otra@x.com");
        var rutaCuenta = $"{Ruta}/{ficha.Id}/cuenta-web";

        var vinculada = await admin.PostAsJsonAsync(rutaCuenta, new VincularCuentaWebRequest(cuenta));
        Assert.Equal(HttpStatusCode.OK, vinculada.StatusCode);
        Assert.Equal(cuenta, (await vinculada.Content.ReadFromJsonAsync<ClienteDto>())!.CuentaWeb!.Id);

        var repetida = await admin.PostAsJsonAsync(rutaCuenta, new VincularCuentaWebRequest(cuenta));
        Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);

        var otra = await admin.PostAsJsonAsync(rutaCuenta, new VincularCuentaWebRequest(otraCuenta));
        Assert.Equal(HttpStatusCode.Conflict, otra.StatusCode);
        Assert.Equal("cliente_ya_vinculado", await CodigoAsync(otra));

        var sinCuenta = await admin.PostAsJsonAsync(rutaCuenta, new VincularCuentaWebRequest(null));
        Assert.Equal(HttpStatusCode.BadRequest, sinCuenta.StatusCode);
        Assert.Equal("cuenta_obligatoria", await CodigoAsync(sinCuenta));
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await admin.PostAsJsonAsync(rutaCuenta, new VincularCuentaWebRequest(Guid.NewGuid()))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await admin.PostAsJsonAsync($"{Ruta}/{Guid.NewGuid()}/cuenta-web", new VincularCuentaWebRequest(otraCuenta))).StatusCode);

        var desvinculada = await admin.DeleteAsync(rutaCuenta);
        Assert.Equal(HttpStatusCode.OK, desvinculada.StatusCode);
        Assert.Null((await desvinculada.Content.ReadFromJsonAsync<ClienteDto>())!.CuentaWeb);
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync(rutaCuenta)).StatusCode);

        Assert.Equal(
            new[] { "creado", "cuenta_web_desvinculada", "cuenta_web_vinculada" },
            (await AccionesAsync(admin, ficha.Id)).Order(StringComparer.Ordinal));

        // Ya desvinculada, la cuenta vuelve a figurar entre las cuentas web sin ficha.
        var sinFicha = await admin.GetFromJsonAsync<PagedResult<CuentaWebDto>>($"{Ruta}/cuentas-web");
        Assert.Contains(sinFicha!.Items, c => c.Id == cuenta);
    }

    [Fact]
    public async Task Anular_y_crear_pasa_equipos_ordenes_codigo_y_cuenta_y_el_portal_sigue_con_el_mismo_codigo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var vieja = await CrearAsync(admin, Alta("Ana", "Perez"));
        var equipo = await AyudasPortal.CrearEquipoAsync(admin, vieja.Id, "490154203237518");
        var orden = await admin.PostAsJsonAsync(
            "/api/v1/reparaciones", new RecibirEquipoRequest(vieja.Id, equipo.Id, null, "No carga", ["conector_carga"]));
        Assert.Equal(HttpStatusCode.Created, orden.StatusCode);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, vieja.Id);
        var cuenta = await CuentaWebAsync(api, "ana@x.com");
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{Ruta}/{vieja.Id}/cuenta-web", new VincularCuentaWebRequest(cuenta))).StatusCode);

        // Sin anular: el aviso de siempre, con la cuenta web de la coincidencia.
        var duplicado = await admin.PostAsJsonAsync(Ruta, Alta("Ana", "Pérez"));
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);
        var problema = await duplicado.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("telefono_duplicado", problema.GetProperty("codigo").GetString());
        Assert.Equal(
            "ana@x.com",
            problema.GetProperty("coincidencias")[0].GetProperty("cuentaWeb").GetProperty("email").GetString());

        var nueva = await CrearAsync(admin, Alta("Ana", "Pérez", anularClienteId: vieja.Id));

        Assert.Equal(cuenta, nueva.CuentaWeb!.Id);
        Assert.NotNull(nueva.CodigoSeguimientoGeneradoEn);

        // La vieja sigue existiendo, anulada y reemplazada por la nueva.
        var anulada = await admin.GetFromJsonAsync<ClienteDto>($"{Ruta}/{vieja.Id}");
        Assert.Equal(nueva.Id, anulada!.Anulada!.ReemplazadaPorId);
        Assert.Equal("Pérez, Ana", anulada.Anulada.ReemplazadaPorNombre);
        Assert.Null(anulada.CuentaWeb);
        Assert.Null(anulada.CodigoSeguimientoGeneradoEn);

        // Equipos y órdenes pasaron a la nueva.
        var equipos = await admin.GetFromJsonAsync<List<DispositivoDto>>($"{Ruta}/{nueva.Id}/dispositivos");
        Assert.Equal(equipo.Id, Assert.Single(equipos!).Id);
        Assert.Empty((await admin.GetFromJsonAsync<List<DispositivoDto>>($"{Ruta}/{vieja.Id}/dispositivos"))!);
        var ordenes = await admin.GetFromJsonAsync<PagedResult<OrdenResumenDto>>($"/api/v1/reparaciones?clienteId={nueva.Id}");
        Assert.Equal(1, ordenes!.TotalCount);

        // El mismo código sigue funcionando y ahora muestra la ficha nueva.
        var portal = await AyudasPortal.ConsultarAsync(api.Cliente(), codigo);
        Assert.Equal(HttpStatusCode.OK, portal.StatusCode);
        var datos = (await portal.Content.ReadFromJsonAsync<PortalDto>())!;
        Assert.Equal("Pérez", datos.Apellido);
        Assert.Single(datos.Reparaciones);
        var consultado = await admin.PostAsync($"{Ruta}/{nueva.Id}/seguimiento/consultar", null);
        Assert.Equal(codigo, (await consultado.Content.ReadFromJsonAsync<CodigoSeguimientoDto>())!.Codigo);

        // Listados, búsqueda y duplicados ya no ven la vieja.
        var listado = await admin.GetFromJsonAsync<PagedResult<ClienteDto>>(Ruta);
        Assert.Equal(nueva.Id, Assert.Single(listado!.Items).Id);
        var porTelefono = await admin.GetFromJsonAsync<PagedResult<ClienteDto>>($"{Ruta}?q={Uri.EscapeDataString(Telefono)}");
        Assert.Equal(nueva.Id, Assert.Single(porTelefono!.Items).Id);
        var otroDuplicado = await admin.PostAsJsonAsync(Ruta, Alta("Luis", "Pérez"));
        var coincidencias = (await otroDuplicado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("coincidencias");
        Assert.Equal(1, coincidencias.GetArrayLength());
        Assert.Equal(nueva.Id, coincidencias[0].GetProperty("id").GetGuid());

        // Historial en las dos fichas.
        Assert.Contains("anulada", await AccionesAsync(admin, vieja.Id));
        Assert.Contains("reemplaza_anulada", await AccionesAsync(admin, nueva.Id));

        // La vieja queda en solo lectura.
        foreach (var respuesta in new[]
                 {
                     await admin.PutAsJsonAsync(
                         $"{Ruta}/{vieja.Id}", new ActualizarClienteRequest("Ana", "Otra", Telefono, null, null, null, true)),
                     await admin.PostAsJsonAsync(
                         $"{Ruta}/{vieja.Id}/dispositivos",
                         new CrearDispositivoRequest("Apple", "iPhone 14", null, null, null, null)),
                     await admin.PostAsJsonAsync(
                         "/api/v1/reparaciones",
                         new RecibirEquipoRequest(
                             vieja.Id, null, new EquipoNuevoRequest("Apple", "iPhone 15", null, null, null), "No carga", ["conector_carga"])),
                     await admin.PostAsync($"{Ruta}/{vieja.Id}/seguimiento", null),
                     await admin.PostAsync($"{Ruta}/{vieja.Id}/seguimiento/consultar", null),
                     await admin.DeleteAsync($"{Ruta}/{vieja.Id}/cuenta-web"),
                     await admin.PostAsJsonAsync(Ruta, Alta("Ana", "Pérez", anularClienteId: vieja.Id)),
                 })
        {
            Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
            Assert.Equal("ficha_anulada", await CodigoAsync(respuesta));
        }

        var vincularAnulada = await admin.PostAsJsonAsync(
            $"{Ruta}/{vieja.Id}/cuenta-web", new VincularCuentaWebRequest(await CuentaWebAsync(api, "otra@x.com")));
        Assert.Equal(HttpStatusCode.NotFound, vincularAnulada.StatusCode);
    }

    [Fact]
    public async Task Anular_desde_otra_cuenta_web_responde_409_y_no_cambia_nada()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var vieja = await CrearAsync(admin, Alta());
        var deLaVieja = await CuentaWebAsync(api, "ana@x.com");
        var otra = await CuentaWebAsync(api, "otra@x.com");
        await admin.PostAsJsonAsync($"{Ruta}/{vieja.Id}/cuenta-web", new VincularCuentaWebRequest(deLaVieja));

        var respuesta = await admin.PostAsJsonAsync(Ruta, Alta(cuentaWebId: otra, anularClienteId: vieja.Id));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("ficha_vinculada_a_otra_cuenta", await CodigoAsync(respuesta));
        var sinCambios = await admin.GetFromJsonAsync<ClienteDto>($"{Ruta}/{vieja.Id}");
        Assert.Null(sinCambios!.Anulada);
        Assert.Equal(deLaVieja, sinCambios.CuentaWeb!.Id);
        Assert.Equal(1, (await admin.GetFromJsonAsync<PagedResult<ClienteDto>>(Ruta))!.TotalCount);
    }

    [Fact]
    public async Task Matriz_de_autorizacion_de_cuentas_web_y_anulacion()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var vieja = await CrearAsync(admin, Alta());
        var cuenta = await CuentaWebAsync(api, "ana@x.com");

        // Un rol que crea y edita clientes pero no anula.
        var creado = await admin.PostAsJsonAsync(
            "/api/v1/roles",
            new CrearRolRequest(
                "Mostrador", "Crea y edita clientes", [Permisos.ClientesVer, Permisos.ClientesCrear, Permisos.ClientesEditar]));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var mostradorRol = (await creado.Content.ReadFromJsonAsync<RolDto>())!.Id;
        var mostrador = api.Cliente(await api.RegistrarUsuarioAsync("mostrador@x.com", mostradorRol));
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var anonimo = api.Cliente();

        var sinPermiso = await mostrador.PostAsJsonAsync(Ruta, Alta(anularClienteId: vieja.Id));
        Assert.Equal(HttpStatusCode.Forbidden, sinPermiso.StatusCode);
        Assert.Equal("sin_permiso_anular", await CodigoAsync(sinPermiso));
        Assert.Null((await admin.GetFromJsonAsync<ClienteDto>($"{Ruta}/{vieja.Id}"))!.Anulada);

        // Técnico: ve las cuentas web pero no vincula.
        Assert.Equal(HttpStatusCode.OK, (await tecnico.GetAsync($"{Ruta}/cuentas-web")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await tecnico.PostAsJsonAsync($"{Ruta}/{vieja.Id}/cuenta-web", new VincularCuentaWebRequest(cuenta))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.DeleteAsync($"{Ruta}/{vieja.Id}/cuenta-web")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"{Ruta}/cuentas-web")).StatusCode);

        // Recepción tiene clientes.anular (sembrado en los roles que editan clientes).
        Assert.Equal(HttpStatusCode.Created, (await recepcion.PostAsJsonAsync(Ruta, Alta(anularClienteId: vieja.Id))).StatusCode);
    }
}
