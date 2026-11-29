using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>S22: precio de venta, costo de compra, gastos de reacondicionamiento y el permiso celulares.ver_costos.</summary>
public class CostosCelularesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/celulares";
    private const string Imei = "490154203237518";
    private const string OtroImei = "356938035643809";

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    private static CrearCelularRequest Celular(string imei = Imei, decimal? precio = 450_000m) =>
        new("Apple", "iPhone 13", "128 GB", "Azul", "excelente", 88, imei, null, ["caja"], null, precio);

    private static ActualizarCelularRequest Edicion(decimal? precio, string modelo = "iPhone 13") =>
        new("Apple", modelo, "128 GB", "Azul", "excelente", 88, null, ["caja"], null, PrecioVenta: precio);

    private static async Task<CelularDto> CrearAsync(HttpClient http, string imei = Imei, decimal? precio = 450_000m)
    {
        var respuesta = await http.PostAsJsonAsync(Ruta, Celular(imei, precio));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CelularDto>())!;
    }

    private static Task<HttpResponseMessage> CambiarCostoAsync(HttpClient http, Guid celularId, decimal? costo) =>
        http.PutAsJsonAsync($"{Ruta}/{celularId}/costo", new CambiarCostoCompraRequest(costo));

    private static Task<HttpResponseMessage> AgregarGastoAsync(HttpClient http, Guid celularId, string? concepto, decimal? monto) =>
        http.PostAsJsonAsync($"{Ruta}/{celularId}/gastos", new AgregarGastoRequest(concepto, monto));

    private static async Task<CostosCelularDto> GastoAsync(HttpClient http, Guid celularId, string concepto, decimal monto)
    {
        var respuesta = await AgregarGastoAsync(http, celularId, concepto, monto);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CostosCelularDto>())!;
    }

    private static async Task<HttpResponseMessage> SubirFotoAsync(HttpClient http, Guid celularId)
    {
        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "celular.jpg");
        return await http.PostAsync($"{Ruta}/{celularId}/fotos", contenido);
    }

    private static Task<HttpResponseMessage> CambiarEstadoAsync(HttpClient http, Guid celularId, string estado) =>
        http.PostAsJsonAsync($"{Ruta}/{celularId}/estado", new CambiarEstadoCelularRequest(estado));

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static async Task SqlAsync(TestApi api, string sql, params object[] parametros)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        await db.Database.ExecuteSqlRawAsync(sql, parametros);
    }

    [Fact]
    public async Task Sin_ver_costos_se_ve_el_precio_pero_no_los_costos_ni_sus_valores_en_el_historial()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var celular = await CrearAsync(admin);
        Assert.Equal(450_000m, celular.PrecioVenta);
        Assert.NotNull(celular.Costos); // el administrador tiene ver_costos

        var costo = await CambiarCostoAsync(admin, celular.Id, 300_000m);
        Assert.Equal(HttpStatusCode.OK, costo.StatusCode);
        Assert.Equal(300_000m, (await costo.Content.ReadFromJsonAsync<CostosCelularDto>())!.CostoTotal);
        var costos = await GastoAsync(admin, celular.Id, "Batería original", 20_000m);
        Assert.Equal((320_000m, 130_000m, 40.6m), (costos.CostoTotal, costos.GananciaEstimada!.Value, costos.MargenSobreCosto!.Value));

        // Recepción: el precio sí (ficha y listado), los costos no (ni en el historial).
        var ficha = await recepcion.GetStringAsync($"{Ruta}/{celular.Id}");
        var json = JsonSerializer.Deserialize<JsonElement>(ficha);
        Assert.Equal(450_000m, json.GetProperty("precioVenta").GetDecimal());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("costos").ValueKind);
        Assert.DoesNotContain("Batería", ficha);
        var fila = Assert.Single((await recepcion.GetFromJsonAsync<PagedResult<CelularResumenDto>>(Ruta))!.Items);
        Assert.Equal(450_000m, fila.PrecioVenta);
        var historialRecepcion = await recepcion.GetStringAsync($"{Ruta}/{celular.Id}/historial");
        Assert.DoesNotContain("Batería", historialRecepcion);
        var registros = JsonSerializer.Deserialize<PagedResult<RegistroHistorialDto>>(historialRecepcion, JsonSerializerOptions.Web)!;
        Assert.Equal(["gasto_agregado", "costo_compra_cambiado", "creado"], registros.Items.Select(r => r.Accion));
        Assert.All(registros.Items, r => Assert.Empty(r.Cambios));

        // Gestión tiene ver_costos: ve todo, también en el historial.
        var completa = (await gestion.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}"))!;
        Assert.Equal(300_000m, completa.Costos!.CostoCompra);
        Assert.Equal(("Batería original", 20_000m), (Assert.Single(completa.Costos.Gastos).Concepto, completa.Costos.Gastos[0].Monto));
        Assert.Equal((20_000m, 320_000m, 130_000m, 40.6m), (completa.Costos.TotalGastos, completa.Costos.CostoTotal, completa.Costos.GananciaEstimada!.Value, completa.Costos.MargenSobreCosto!.Value));
        var historialGestion = await gestion.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{celular.Id}/historial");
        Assert.Equal("Batería original", historialGestion!.Items[0].Cambios.Single(c => c.Campo == "concepto").Nuevo);
    }

    [Fact]
    public async Task Costo_y_gastos_exigen_gestionar_y_ver_costos_y_editar_sin_ver_costos_no_pisa_el_costo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await CambiarCostoAsync(admin, celular.Id, 300_000m)).StatusCode);
        var gasto = Assert.Single((await GastoAsync(admin, celular.Id, "Batería", 20_000m)).Gastos);
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));
        var quitarGasto = $"{Ruta}/{celular.Id}/gastos/{gasto.Id}";

        foreach (var sinPermiso in new[] { recepcion, tecnico })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await CambiarCostoAsync(sinPermiso, celular.Id, 1m)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await AgregarGastoAsync(sinPermiso, celular.Id, "Funda", 1m)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinPermiso.DeleteAsync(quitarGasto)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await AgregarGastoAsync(api.Cliente(), celular.Id, "Funda", 1m)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AgregarGastoAsync(gestion, celular.Id, "Funda", 1_000m)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AgregarGastoAsync(admin2, celular.Id, "Vidrio", 2_000m)).StatusCode);

        // Un rol que gestiona celulares pero no ve costos (se le saca el permiso a Gestión): 403 en costos y gastos, y al
        // editar la ficha el costo de compra queda como estaba.
        await SqlAsync(
            api,
            "DELETE FROM roles_permisos WHERE rol_id = {0} AND permiso_codigo = {1}",
            RolesDeSistema.GestionId,
            Permisos.CelularesVerCostos);
        Assert.Equal(HttpStatusCode.Forbidden, (await CambiarCostoAsync(gestion, celular.Id, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AgregarGastoAsync(gestion, celular.Id, "Funda", 1m)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.DeleteAsync(quitarGasto)).StatusCode);
        Assert.Null((await gestion.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}"))!.Costos);
        var editado = await gestion.PutAsJsonAsync($"{Ruta}/{celular.Id}", Edicion(480_000m, "iPhone 13 Pro"));
        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);
        Assert.Null((await editado.Content.ReadFromJsonAsync<CelularDto>())!.Costos);

        var final = (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}"))!;
        Assert.Equal(("iPhone 13 Pro", 480_000m), (final.Modelo, final.PrecioVenta!.Value));
        Assert.Equal(300_000m, final.Costos!.CostoCompra);
        Assert.Equal(3, final.Costos.Gastos.Count);
    }

    [Fact]
    public async Task Publicar_exige_el_precio_y_publicado_no_se_puede_borrar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var precioInvalido = await admin.PostAsJsonAsync(Ruta, Celular(precio: 0m));
        Assert.Equal(HttpStatusCode.BadRequest, precioInvalido.StatusCode);
        Assert.Equal("precio_invalido", await CodigoAsync(precioInvalido));

        var celular = await CrearAsync(admin, precio: null);
        Assert.Null(celular.PrecioVenta);
        Assert.Null(Assert.Single((await admin.GetFromJsonAsync<PagedResult<CelularResumenDto>>(Ruta))!.Items).PrecioVenta);
        Assert.Equal(HttpStatusCode.OK, (await SubirFotoAsync(admin, celular.Id)).StatusCode);

        var sinPrecio = await CambiarEstadoAsync(admin, celular.Id, "disponible");
        Assert.Equal(HttpStatusCode.Conflict, sinPrecio.StatusCode);
        var problema = await sinPrecio.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("celular_sin_precio", problema.GetProperty("codigo").GetString());
        Assert.Equal("Cargá el precio de venta antes de publicarlo.", problema.GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Ruta}/{celular.Id}", Edicion(450_000m))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, celular.Id, "disponible")).StatusCode);

        var borrar = await admin.PutAsJsonAsync($"{Ruta}/{celular.Id}", Edicion(null));
        Assert.Equal(HttpStatusCode.Conflict, borrar.StatusCode);
        Assert.Equal("precio_obligatorio", await CodigoAsync(borrar));
        Assert.Equal(450_000m, (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}"))!.PrecioVenta);

        var historial = await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{celular.Id}/historial");
        var precio = historial!.Items.Single(h => h.Accion == "editado").Cambios.Single();
        Assert.Equal(new CambioDeCampo("precio_venta", null, "450000.00"), precio);
    }

    [Fact]
    public async Task Agregar_y_quitar_gastos_recalcula_valida_y_queda_en_el_historial()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await CambiarCostoAsync(admin, celular.Id, 400_000m)).StatusCode);

        var bateria = Assert.Single((await GastoAsync(admin, celular.Id, "  Batería ", 25_000m)).Gastos);
        var conDos = await GastoAsync(admin, celular.Id, "Pantalla", 60_000.5m);
        Assert.Equal("Batería", bateria.Concepto);
        Assert.Equal((85_000.5m, 485_000.5m, -35_000.5m, -7.2m), (conDos.TotalGastos, conDos.CostoTotal, conDos.GananciaEstimada!.Value, conDos.MargenSobreCosto!.Value));

        var quitar = await admin.DeleteAsync($"{Ruta}/{celular.Id}/gastos/{bateria.Id}");
        Assert.Equal(HttpStatusCode.NoContent, quitar.StatusCode);
        var ficha = (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}"))!;
        Assert.Equal("Pantalla", Assert.Single(ficha.Costos!.Gastos).Concepto);
        Assert.Equal(460_000.5m, ficha.Costos.CostoTotal);
        var otraVez = await admin.DeleteAsync($"{Ruta}/{celular.Id}/gastos/{bateria.Id}");
        Assert.Equal(HttpStatusCode.NotFound, otraVez.StatusCode);
        Assert.Equal("gasto_inexistente", await CodigoAsync(otraVez));

        Assert.Equal("concepto_obligatorio", await CodigoAsync(await AgregarGastoAsync(admin, celular.Id, " ", 10m)));
        Assert.Equal("concepto_demasiado_largo", await CodigoAsync(await AgregarGastoAsync(admin, celular.Id, new string('x', 121), 10m)));
        Assert.Equal("monto_invalido", await CodigoAsync(await AgregarGastoAsync(admin, celular.Id, "Batería", 0m)));
        Assert.Equal("monto_invalido", await CodigoAsync(await AgregarGastoAsync(admin, celular.Id, "Batería", 1.001m)));
        var costoNegativo = await CambiarCostoAsync(admin, celular.Id, -1m);
        Assert.Equal(HttpStatusCode.BadRequest, costoNegativo.StatusCode);
        Assert.Equal("costo_invalido", await CodigoAsync(costoNegativo));
        Assert.Equal(HttpStatusCode.NotFound, (await AgregarGastoAsync(admin, Guid.NewGuid(), "Batería", 10m)).StatusCode);

        var historial = await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{celular.Id}/historial");
        Assert.Equal(
            ["gasto_eliminado", "gasto_agregado", "gasto_agregado", "costo_compra_cambiado", "creado"],
            historial!.Items.Select(h => h.Accion));
        Assert.Equal(
            [("concepto", "Batería"), ("monto", "25000.00")],
            historial.Items[0].Cambios.Select(c => (c.Campo, c.Anterior!)));
    }

    [Fact]
    public async Task Vendido_y_archivado_no_admiten_cambios_de_precio_costo_ni_gastos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var archivado = await CrearAsync(admin);
        var vendido = await CrearAsync(admin, OtroImei);
        var gastos = new Dictionary<Guid, Guid>();
        foreach (var celular in new[] { archivado, vendido })
        {
            gastos[celular.Id] = Assert.Single((await GastoAsync(admin, celular.Id, "Batería", 10_000m)).Gastos).Id;
        }

        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, archivado.Id, "archivado")).StatusCode);
        // Vendido no se alcanza a mano (lo pondrán las ventas en la Fase 9): se fuerza en la base.
        await SqlAsync(api, "UPDATE celulares_en_venta SET estado = 'vendido' WHERE id = {0}", vendido.Id);

        foreach (var (celular, nombre) in new[] { (archivado, "Archivado"), (vendido, "Vendido") })
        {
            var costo = await CambiarCostoAsync(admin, celular.Id, 1_000m);
            var agregar = await AgregarGastoAsync(admin, celular.Id, "Pantalla", 1_000m);
            var quitar = await admin.DeleteAsync($"{Ruta}/{celular.Id}/gastos/{gastos[celular.Id]}");
            var precio = await admin.PutAsJsonAsync($"{Ruta}/{celular.Id}", Edicion(500_000m));

            Assert.Equal(HttpStatusCode.Conflict, costo.StatusCode);
            var problema = await costo.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("costos_no_editables", problema.GetProperty("codigo").GetString());
            Assert.Equal(
                $"Un celular en estado \"{nombre}\" no admite cambios de costo ni de gastos.",
                problema.GetProperty("title").GetString());
            Assert.Equal(HttpStatusCode.Conflict, agregar.StatusCode);
            Assert.Equal("costos_no_editables", await CodigoAsync(agregar));
            Assert.Equal(HttpStatusCode.Conflict, quitar.StatusCode);
            Assert.Equal("costos_no_editables", await CodigoAsync(quitar));
            Assert.Equal(HttpStatusCode.Conflict, precio.StatusCode);
            Assert.Equal("celular_no_editable", await CodigoAsync(precio));

            var ficha = (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}"))!;
            Assert.Equal(450_000m, ficha.PrecioVenta);
            Assert.Null(ficha.Costos!.CostoCompra);
            Assert.Single(ficha.Costos.Gastos);
            Assert.False(ficha.Costos.Editables);
        }
    }
}
