using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Proveedores;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>Ayudas para las pruebas que presupuestan repuestos (cada repuesto necesita marca y proveedor).</summary>
internal static class AyudasProveedores
{
    public const string Ruta = "/api/v1/proveedores";

    public const string NombrePorDefecto = "Repuestos del Litoral";

    /// <summary>
    /// Id del proveedor con ese nombre: lo da de alta o, si ya estaba (409 proveedor_existente), usa el existente que
    /// devuelve el conflicto.
    /// </summary>
    public static async Task<Guid> ProveedorIdAsync(HttpClient cliente, string nombre = NombrePorDefecto)
    {
        var respuesta = await cliente.PostAsJsonAsync(Ruta, new CrearProveedorRequest(nombre));
        if (respuesta.StatusCode == HttpStatusCode.Conflict)
        {
            return (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("proveedor").GetProperty("id").GetGuid();
        }

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ProveedorDto>())!.Id;
    }

    /// <summary>Ítem de repuesto válido, con marca y el proveedor por defecto.</summary>
    public static async Task<ItemPresupuestoRequest> RepuestoAsync(
        HttpClient cliente, string descripcion, decimal monto, string marca = "Genérica", string? calidad = null) =>
        new(descripcion, "repuesto", monto, marca, calidad, await ProveedorIdAsync(cliente));
}

public class ProveedoresEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasProveedores.Ruta;

    private static Task<HttpResponseMessage> CrearAsync(HttpClient cliente, string? nombre) =>
        cliente.PostAsJsonAsync(Ruta, new CrearProveedorRequest(nombre));

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    [Fact]
    public async Task Crear_responde_201_con_el_proveedor_y_el_nombre_sin_espacios_de_mas()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var respuesta = await CrearAsync(admin, "  Repuestos   Ñandú ");

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var creado = (await respuesta.Content.ReadFromJsonAsync<ProveedorDto>())!;
        Assert.NotEqual(Guid.Empty, creado.Id);
        Assert.Equal("Repuestos Ñandú", creado.Nombre);

        await using var scope = api.Servicios.CreateAsyncScope();
        var guardado = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>().Proveedores.Single(p => p.Id == creado.Id);
        Assert.Equal("repuestos nandu", guardado.NombreNormalizado);
        Assert.NotNull(guardado.CreadoPorUsuarioId);
    }

    [Fact]
    public async Task El_mismo_nombre_con_otras_mayusculas_tildes_o_espacios_responde_409_con_el_existente()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var original = (await (await CrearAsync(admin, "Repuestos Ñandú")).Content.ReadFromJsonAsync<ProveedorDto>())!;

        foreach (var repetido in new[] { "repuestos nandu", "REPUESTOS   ÑANDÚ", " Repuestos Nandú " })
        {
            var respuesta = await CrearAsync(admin, repetido);

            Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
            var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("proveedor_existente", problema.GetProperty("codigo").GetString());
            var existente = problema.GetProperty("proveedor");
            Assert.Equal(original.Id, existente.GetProperty("id").GetGuid());
            Assert.Equal("Repuestos Ñandú", existente.GetProperty("nombre").GetString());
        }

        Assert.Single((await admin.GetFromJsonAsync<List<ProveedorDto>>(Ruta))!);
    }

    [Fact]
    public async Task Buscar_ignora_mayusculas_y_tildes_y_sin_texto_lista_por_orden_alfabetico_hasta_20()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        foreach (var nombre in new[] { "Repuestos Ñandú", "Celulares Güemes", "Distribuidora Norte" })
        {
            Assert.Equal(HttpStatusCode.Created, (await CrearAsync(admin, nombre)).StatusCode);
        }

        var nandu = (await admin.GetFromJsonAsync<List<ProveedorDto>>($"{Ruta}?buscar={Uri.EscapeDataString("ÑANDU")}"))!;
        Assert.Equal(["Repuestos Ñandú"], nandu.Select(p => p.Nombre));
        var guemes = (await admin.GetFromJsonAsync<List<ProveedorDto>>($"{Ruta}?buscar=guemes"))!;
        Assert.Equal(["Celulares Güemes"], guemes.Select(p => p.Nombre));
        Assert.Empty((await admin.GetFromJsonAsync<List<ProveedorDto>>($"{Ruta}?buscar=inexistente"))!);

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await CrearAsync(admin, $"Mayorista {i:D2}")).StatusCode);
        }

        var todos = (await admin.GetFromJsonAsync<List<ProveedorDto>>(Ruta))!;
        Assert.Equal(20, todos.Count);
        Assert.Equal(
            ["Celulares Güemes", "Distribuidora Norte", .. Enumerable.Range(0, 18).Select(i => $"Mayorista {i:D2}")],
            todos.Select(p => p.Nombre));
    }

    [Fact]
    public async Task Un_nombre_vacio_o_demasiado_largo_responde_400()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        foreach (var nombre in new[] { null, "", "   ", new string('x', 101) })
        {
            var respuesta = await CrearAsync(admin, nombre);

            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            Assert.Equal("proveedor_invalido", await CodigoAsync(respuesta));
        }

        Assert.Empty((await admin.GetFromJsonAsync<List<ProveedorDto>>(Ruta))!);
    }

    [Fact]
    public async Task Matriz_de_autorizacion_igual_que_presupuestar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var anonimo = api.Cliente();

        // Los tres roles de sistema pueden presupuestar: para el 403 hace falta un rol que solo pueda ver reparaciones.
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

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await CrearAsync(anonimo, "Repuestos Ñandú")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await soloConsulta.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CrearAsync(soloConsulta, "Repuestos Ñandú")).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await CrearAsync(recepcion, "Repuestos Ñandú")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await CrearAsync(tecnico, "Celulares Güemes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tecnico.GetAsync(Ruta)).StatusCode);
        Assert.Equal(2, (await recepcion.GetFromJsonAsync<List<ProveedorDto>>(Ruta))!.Count);
    }
}
