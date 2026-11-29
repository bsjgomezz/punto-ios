using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Dispositivos;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

public class ChecklistYFotosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/reparaciones";

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    private static async Task<(ClienteDto Cliente, DispositivoDto Equipo)> ClienteConEquipoAsync(HttpClient admin)
    {
        var cliente = (await (await admin.PostAsJsonAsync("/api/v1/clientes", new CrearClienteRequest("Ana", "Pérez", "3498 111111", null, null, null)))
            .Content.ReadFromJsonAsync<ClienteDto>())!;
        var equipo = (await (await admin.PostAsJsonAsync(
                $"/api/v1/clientes/{cliente.Id}/dispositivos", new CrearDispositivoRequest("Apple", "iPhone 13", null, null, null, null)))
            .Content.ReadFromJsonAsync<DispositivoDto>())!;
        return (cliente, equipo);
    }

    private static RecibirEquipoRequest Orden(Guid clienteId, Guid dispositivoId, ChecklistRequest? checklist = null, DateOnly? fecha = null) =>
        new(clienteId, dispositivoId, null, "No carga", ["conector_carga"], null, null, fecha, null, null, checklist);

    [Fact]
    public async Task El_checklist_viaja_completo_y_solo_los_items_revisados()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (ana, iphone) = await ClienteConEquipoAsync(admin);
        var checklist = new ChecklistRequest(
            new Dictionary<string, bool> { ["enciende"] = true, ["face_id"] = false }, 87, "Vidrio trasero astillado");

        var creada = await admin.PostAsJsonAsync(Ruta, Orden(ana.Id, iphone.Id, checklist));

        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var orden = (await creada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        Assert.Equal(checklist.Items, orden.Checklist.Items);
        Assert.Equal(87, orden.Checklist.SaludBateria);
        Assert.Equal("Vidrio trasero astillado", orden.Checklist.Notas);
        Assert.False(orden.NoEnciende);

        var releida = await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{orden.Id}");
        Assert.Equal(checklist.Items, releida!.Checklist.Items);
    }

    [Fact]
    public async Task Si_no_enciende_la_api_rechaza_la_fecha_estimada_con_el_motivo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (ana, iphone) = await ClienteConEquipoAsync(admin);
        var noEnciende = new ChecklistRequest(new Dictionary<string, bool> { ["enciende"] = false }, null, null);

        var rechazada = await admin.PostAsJsonAsync(Ruta, Orden(ana.Id, iphone.Id, noEnciende, new DateOnly(2026, 11, 20)));
        var aceptada = await admin.PostAsJsonAsync(Ruta, Orden(ana.Id, iphone.Id, noEnciende));

        Assert.Equal(HttpStatusCode.BadRequest, rechazada.StatusCode);
        var problema = await rechazada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("fecha_no_determinable", problema.GetProperty("codigo").GetString());
        Assert.Contains(ItemsDeChecklist.RazonSinFecha, problema.GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.Created, aceptada.StatusCode);
        var orden = (await aceptada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        Assert.True(orden.NoEnciende);
        Assert.Null(orden.FechaEstimadaEntrega);
    }

    [Fact]
    public async Task Sube_lista_y_descarga_una_foto_de_la_orden()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (ana, iphone) = await ClienteConEquipoAsync(admin);
        var orden = (await (await admin.PostAsJsonAsync(Ruta, Orden(ana.Id, iphone.Id))).Content.ReadFromJsonAsync<OrdenReparacionDto>())!;

        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "celular.jpg");

        var subida = await admin.PostAsync($"{Ruta}/{orden.Id}/fotos", contenido);
        Assert.Equal(HttpStatusCode.OK, subida.StatusCode);
        var fotoSubida = (await subida.Content.ReadFromJsonAsync<FotoDto>())!;

        var listado = await admin.GetFromJsonAsync<List<FotoDto>>($"{Ruta}/{orden.Id}/fotos");
        Assert.Equal(new[] { fotoSubida.Id }, listado!.Select(f => f.Id));

        var descarga = await admin.GetAsync($"{Ruta}/{orden.Id}/fotos/{fotoSubida.Id}");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal("image/jpeg", descarga.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Jpeg, await descarga.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Ruta}/{orden.Id}/fotos/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Rechaza_archivos_que_no_son_imagenes_y_sin_adjuntar_nada()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (ana, iphone) = await ClienteConEquipoAsync(admin);
        var orden = (await (await admin.PostAsJsonAsync(Ruta, Orden(ana.Id, iphone.Id))).Content.ReadFromJsonAsync<OrdenReparacionDto>())!;

        using var contenidoPdf = new MultipartFormDataContent();
        var pdf = new ByteArrayContent("%PDF-1.7 contenido"u8.ToArray());
        pdf.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
        contenidoPdf.Add(pdf, "foto", "informe.pdf");
        var noImagen = await admin.PostAsync($"{Ruta}/{orden.Id}/fotos", contenidoPdf);

        using var vacio = new MultipartFormDataContent();
        vacio.Add(new StringContent("algo"), "otroCampo");
        var sinArchivo = await admin.PostAsync($"{Ruta}/{orden.Id}/fotos", vacio);

        Assert.Equal(HttpStatusCode.BadRequest, noImagen.StatusCode);
        Assert.Equal("formato_no_admitido", (await noImagen.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, sinArchivo.StatusCode);
        Assert.Equal("foto_obligatoria", (await sinArchivo.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
    }

    private static async Task<FotoDto> SubirFotoAsync(HttpClient http, Guid ordenId)
    {
        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "celular.jpg");
        var subida = await http.PostAsync($"{Ruta}/{ordenId}/fotos", contenido);
        Assert.Equal(HttpStatusCode.OK, subida.StatusCode);
        return (await subida.Content.ReadFromJsonAsync<FotoDto>())!;
    }

    private static async Task LlevarAsync(HttpClient http, Guid ordenId, params string[] estados)
    {
        foreach (var estado in estados)
        {
            var respuesta = await http.PostAsJsonAsync($"{Ruta}/{ordenId}/estado", new CambiarEstadoRequest(estado));
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        }
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    [Fact]
    public async Task Quitar_una_foto_la_saca_de_la_lista_y_de_la_descarga_y_queda_en_el_historial()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (ana, iphone) = await ClienteConEquipoAsync(admin);
        var orden = (await (await admin.PostAsJsonAsync(Ruta, Orden(ana.Id, iphone.Id))).Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        var primera = await SubirFotoAsync(admin, orden.Id);
        var segunda = await SubirFotoAsync(admin, orden.Id);

        var quitar = await admin.DeleteAsync($"{Ruta}/{orden.Id}/fotos/{primera.Id}");

        Assert.Equal(HttpStatusCode.NoContent, quitar.StatusCode);
        var listado = await admin.GetFromJsonAsync<List<FotoDto>>($"{Ruta}/{orden.Id}/fotos");
        Assert.Equal(new[] { segunda.Id }, listado!.Select(f => f.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Ruta}/{orden.Id}/fotos/{primera.Id}")).StatusCode);

        var otraVez = await admin.DeleteAsync($"{Ruta}/{orden.Id}/fotos/{primera.Id}");
        Assert.Equal(HttpStatusCode.NotFound, otraVez.StatusCode);
        Assert.Equal("foto_inexistente", await CodigoAsync(otraVez));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"{Ruta}/{Guid.NewGuid()}/fotos/{segunda.Id}")).StatusCode);

        var historial = (await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{orden.Id}/historial"))!;
        var registro = Assert.Single(historial.Items, h => h.Accion == AccionesAuditadas.FotoEliminada);
        Assert.Equal(primera.Id.ToString(), Assert.Single(registro.Cambios).Anterior);
    }

    [Fact]
    public async Task Con_la_orden_entregada_o_cancelada_las_fotos_no_se_pueden_quitar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (ana, iphone) = await ClienteConEquipoAsync(admin);

        var cancelada = (await (await admin.PostAsJsonAsync(Ruta, Orden(ana.Id, iphone.Id))).Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        var fotoCancelada = await SubirFotoAsync(admin, cancelada.Id);
        await LlevarAsync(admin, cancelada.Id, "cancelado");

        var entregada = (await (await admin.PostAsJsonAsync(Ruta, Orden(ana.Id, iphone.Id))).Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        var fotoEntregada = await SubirFotoAsync(admin, entregada.Id);
        await LlevarAsync(admin, entregada.Id, "en_pruebas", "en_diagnostico", "irreparable");
        var entrega = await admin.PostAsJsonAsync(
            $"{Ruta}/{entregada.Id}/entrega", new EntregarOrdenRequest("sin_garantia", 0m, "efectivo"));
        Assert.Equal(HttpStatusCode.OK, entrega.StatusCode);

        foreach (var (ordenId, fotoId) in new[] { (cancelada.Id, fotoCancelada.Id), (entregada.Id, fotoEntregada.Id) })
        {
            var quitar = await admin.DeleteAsync($"{Ruta}/{ordenId}/fotos/{fotoId}");

            Assert.Equal(HttpStatusCode.Conflict, quitar.StatusCode);
            Assert.Equal("fotos_no_editables", await CodigoAsync(quitar));
            var listado = await admin.GetFromJsonAsync<List<FotoDto>>($"{Ruta}/{ordenId}/fotos");
            Assert.Equal(new[] { fotoId }, listado!.Select(f => f.Id));
        }
    }

    [Fact]
    public async Task Quitar_fotos_exige_el_permiso_de_crear_ordenes()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var anonimo = api.Cliente();
        var (ana, iphone) = await ClienteConEquipoAsync(admin);
        var orden = (await (await admin.PostAsJsonAsync(Ruta, Orden(ana.Id, iphone.Id))).Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        var foto = await SubirFotoAsync(admin, orden.Id);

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

        Assert.Equal(HttpStatusCode.OK, (await soloConsulta.GetAsync($"{Ruta}/{orden.Id}/fotos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await soloConsulta.DeleteAsync($"{Ruta}/{orden.Id}/fotos/{foto.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.DeleteAsync($"{Ruta}/{orden.Id}/fotos/{foto.Id}")).StatusCode);
        var listado = await admin.GetFromJsonAsync<List<FotoDto>>($"{Ruta}/{orden.Id}/fotos");
        Assert.Equal(new[] { foto.Id }, listado!.Select(f => f.Id));
    }
}
