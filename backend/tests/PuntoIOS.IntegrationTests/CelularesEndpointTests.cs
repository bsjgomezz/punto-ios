using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

public class CelularesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/celulares";
    private const string Imei = "490154203237518";
    private const string OtroImei = "356938035643809";

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    private static CrearCelularRequest Celular(
        string? imei = Imei, string? modelo = "iPhone 13", string? almacenamiento = "128 GB", string? estadoFisico = "excelente") =>
        new("Apple", modelo, almacenamiento, "Azul", estadoFisico, 88, imei, "Rayón en el marco", ["caja", "cable"], "Funda de regalo", 450_000m);

    private static ActualizarCelularRequest Edicion(string modelo = "iPhone 13 Pro") =>
        new("Apple", modelo, "128 GB", "Azul", "muy_bueno", 87, null, ["caja"], null, PrecioVenta: 450_000m);

    private static async Task<CelularDto> CrearAsync(HttpClient http, string imei = Imei, string modelo = "iPhone 13")
    {
        var respuesta = await http.PostAsJsonAsync(Ruta, Celular(imei, modelo));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CelularDto>())!;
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

    [Fact]
    public async Task Alta_listado_y_ficha_devuelven_el_imei_enmascarado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var creado = await CrearAsync(admin);

        Assert.Equal("borrador", creado.Estado);
        Assert.Equal("•••••••••••7518", creado.ImeiEnmascarado);
        Assert.Equal(["caja", "cable"], creado.Accesorios);
        Assert.Equal(["disponible", "archivado"], creado.EstadosDisponibles);
        var pagina = await admin.GetFromJsonAsync<PagedResult<CelularResumenDto>>(Ruta);
        var fila = Assert.Single(pagina!.Items);
        Assert.Equal(("•••••••••••7518", "excelente", 0), (fila.ImeiEnmascarado, fila.EstadoFisico, fila.CantidadFotos));
        Assert.Null(fila.PortadaFotoId);
        var ficha = await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{creado.Id}");
        Assert.Equal(("iPhone 13", "128 GB", 88, "Funda de regalo"), (ficha!.Modelo, ficha.Almacenamiento, ficha.SaludBateria!.Value, ficha.OtrosAccesorios));
        Assert.DoesNotContain(Imei, await admin.GetStringAsync(Ruta));
        Assert.DoesNotContain(Imei, await admin.GetStringAsync($"{Ruta}/{creado.Id}"));
    }

    [Fact]
    public async Task Validaciones_y_recursos_inexistentes()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var sinAlmacenamiento = await admin.PostAsJsonAsync(Ruta, Celular(almacenamiento: ""));
        var sinImei = await admin.PostAsJsonAsync(Ruta, Celular(imei: null));
        var imeiInvalido = await admin.PostAsJsonAsync(Ruta, Celular(imei: "490154203237519"));
        var estadoFisico = await admin.PostAsJsonAsync(Ruta, Celular(estadoFisico: "impecable"));

        Assert.Equal(HttpStatusCode.BadRequest, sinAlmacenamiento.StatusCode);
        Assert.Equal("almacenamiento_obligatorio", await CodigoAsync(sinAlmacenamiento));
        Assert.Equal("imei_obligatorio", await CodigoAsync(sinImei));
        Assert.Equal("imei_invalido", await CodigoAsync(imeiInvalido));
        Assert.Equal("estado_fisico_invalido", await CodigoAsync(estadoFisico));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"{Ruta}?estado=perdido")).StatusCode);

        var inexistente = $"{Ruta}/{Guid.NewGuid()}";
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(inexistente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{inexistente}/imei", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CambiarEstadoAsync(admin, Guid.NewGuid(), "disponible")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(inexistente, Edicion())).StatusCode);
    }

    [Fact]
    public async Task Un_imei_repetido_responde_409_salvo_que_el_otro_este_archivado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var primero = await CrearAsync(admin);

        var repetido = await admin.PostAsJsonAsync(Ruta, Celular(imei: "49 0154 2032 3751 8", modelo: "iPhone 14"));
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        var problema = await repetido.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("imei_duplicado", problema.GetProperty("codigo").GetString());
        Assert.Equal(primero.Id, problema.GetProperty("celular").GetProperty("id").GetGuid());
        Assert.DoesNotContain(Imei, problema.GetRawText());

        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, primero.Id, "archivado")).StatusCode);
        var segundo = await CrearAsync(admin, modelo: "iPhone 14");

        // Restaurar el archivado volvería a repetir el IMEI: no se permite.
        var restaurar = await CambiarEstadoAsync(admin, primero.Id, "borrador");
        Assert.Equal(HttpStatusCode.Conflict, restaurar.StatusCode);
        Assert.Equal("imei_duplicado", await CodigoAsync(restaurar));

        // Tampoco editar otro celular para ponerle un IMEI en uso.
        var tercero = await CrearAsync(admin, OtroImei);
        var edicion = await admin.PutAsJsonAsync($"{Ruta}/{tercero.Id}", Edicion() with { ActualizarImei = true, Imei = Imei });
        Assert.Equal(HttpStatusCode.Conflict, edicion.StatusCode);
        Assert.Equal(segundo.Id, (await edicion.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("celular").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Publicar_exige_una_foto_y_cada_cambio_de_estado_queda_en_el_historial()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);

        var sinFotos = await CambiarEstadoAsync(admin, celular.Id, "disponible");
        Assert.Equal(HttpStatusCode.Conflict, sinFotos.StatusCode);
        var problema = await sinFotos.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("faltan_fotos", problema.GetProperty("codigo").GetString());
        Assert.Equal("Cargá al menos una foto antes de publicarlo.", problema.GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.OK, (await SubirFotoAsync(admin, celular.Id)).StatusCode);
        var publicado = await CambiarEstadoAsync(admin, celular.Id, "disponible");
        Assert.Equal(HttpStatusCode.OK, publicado.StatusCode);
        Assert.Equal(["oculto", "borrador"], (await publicado.Content.ReadFromJsonAsync<CelularDto>())!.EstadosDisponibles);

        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, celular.Id, "oculto")).StatusCode);
        var vendido = await CambiarEstadoAsync(admin, celular.Id, "vendido");
        Assert.Equal(HttpStatusCode.Conflict, vendido.StatusCode);
        Assert.Equal("transicion_invalida", await CodigoAsync(vendido));

        var historial = await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{celular.Id}/historial");
        Assert.Equal(
            ["estado_cambiado", "estado_cambiado", "foto_agregada", "creado"],
            historial!.Items.Select(h => h.Accion));
        var ultimo = Assert.Single(historial.Items[0].Cambios);
        Assert.Equal(("disponible", "oculto"), (ultimo.Anterior, ultimo.Nuevo));
    }

    [Fact]
    public async Task Fotos_hasta_seis_portada_descarga_y_quitar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);

        var subidas = new List<FotoCelularDto>();
        for (var i = 0; i < 6; i++)
        {
            var subida = await SubirFotoAsync(admin, celular.Id);
            Assert.Equal(HttpStatusCode.OK, subida.StatusCode);
            subidas.Add((await subida.Content.ReadFromJsonAsync<FotoCelularDto>())!);
        }

        var septima = await SubirFotoAsync(admin, celular.Id);
        Assert.Equal(HttpStatusCode.Conflict, septima.StatusCode);
        var problema = await septima.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("maximo_fotos", problema.GetProperty("codigo").GetString());
        Assert.Equal("Cada celular admite hasta 6 fotos.", problema.GetProperty("title").GetString());

        var descarga = await admin.GetAsync($"{Ruta}/{celular.Id}/fotos/{subidas[0].Id}");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal("image/jpeg", descarga.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Jpeg, await descarga.Content.ReadAsByteArrayAsync());

        var fila = Assert.Single((await admin.GetFromJsonAsync<PagedResult<CelularResumenDto>>(Ruta))!.Items);
        Assert.Equal((subidas[0].Id, 6), (fila.PortadaFotoId!.Value, fila.CantidadFotos));

        var quitar = await admin.DeleteAsync($"{Ruta}/{celular.Id}/fotos/{subidas[0].Id}");
        Assert.Equal(HttpStatusCode.NoContent, quitar.StatusCode);
        var fotos = await admin.GetFromJsonAsync<List<FotoCelularDto>>($"{Ruta}/{celular.Id}/fotos");
        Assert.Equal(subidas.Skip(1).Select(f => f.Id), fotos!.Select(f => f.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Ruta}/{celular.Id}/fotos/{subidas[0].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SubirFotoAsync(admin, celular.Id)).StatusCode);
        var ficha = await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}");
        Assert.Equal(subidas[1].Id, ficha!.Fotos[0].Id);
    }

    [Fact]
    public async Task Un_archivado_no_se_puede_editar_ni_cambiar_sus_fotos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);
        var foto = (await (await SubirFotoAsync(admin, celular.Id)).Content.ReadFromJsonAsync<FotoCelularDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, celular.Id, "archivado")).StatusCode);

        var edicion = await admin.PutAsJsonAsync($"{Ruta}/{celular.Id}", Edicion());
        var subida = await SubirFotoAsync(admin, celular.Id);
        var quitar = await admin.DeleteAsync($"{Ruta}/{celular.Id}/fotos/{foto.Id}");

        Assert.Equal(HttpStatusCode.Conflict, edicion.StatusCode);
        Assert.Equal("celular_no_editable", await CodigoAsync(edicion));
        Assert.Equal("celular_no_editable", await CodigoAsync(subida));
        Assert.Equal("celular_no_editable", await CodigoAsync(quitar));

        // Restaurado vuelve a borrador y se puede editar otra vez.
        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, celular.Id, "borrador")).StatusCode);
        var editado = await admin.PutAsJsonAsync($"{Ruta}/{celular.Id}", Edicion());
        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);
        Assert.Equal("iPhone 13 Pro", (await editado.Content.ReadFromJsonAsync<CelularDto>())!.Modelo);
    }

    [Fact]
    public async Task Busqueda_por_texto_por_ultimos_digitos_del_imei_y_por_estado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var trece = await CrearAsync(admin);
        var quince = await CrearAsync(admin, OtroImei, "iPhone 15 Pro");
        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, quince.Id, "archivado")).StatusCode);

        async Task<IEnumerable<Guid>> BuscarAsync(string consulta) =>
            (await admin.GetFromJsonAsync<PagedResult<CelularResumenDto>>($"{Ruta}?{consulta}"))!.Items.Select(c => c.Id);

        Assert.Equal([quince.Id], await BuscarAsync("q=15%20pro"));
        Assert.Equal([trece.Id], await BuscarAsync("q=7518"));
        Assert.Empty(await BuscarAsync("q=37518")); // más de 4 dígitos no busca en el IMEI (no revela más que el enmascarado)
        Assert.Equal([quince.Id], await BuscarAsync("estado=archivado"));
        Assert.Equal([trece.Id], await BuscarAsync("estado=borrador&q=apple"));
    }

    [Fact]
    public async Task Revelar_el_imei_lo_devuelve_completo_y_queda_en_el_historial()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));

        var respuesta = await gestion.PostAsync($"{Ruta}/{celular.Id}/imei", null);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(Imei, (await respuesta.Content.ReadFromJsonAsync<ImeiCelularDto>())!.Imei);
        var historial = await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{celular.Id}/historial");
        Assert.Equal("imei_consultado", historial!.Items[0].Accion);
        Assert.Equal("gestion@x.com", historial.Items[0].Usuario);
    }

    [Fact]
    public async Task Matriz_de_autorizacion_de_celulares()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);
        var ficha = $"{Ruta}/{celular.Id}";
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));
        var anonimo = api.Cliente();

        foreach (var soloVe in new[] { recepcion, tecnico })
        {
            Assert.Equal(HttpStatusCode.OK, (await soloVe.GetAsync(Ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await soloVe.GetAsync(ficha)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await soloVe.GetAsync($"{ficha}/historial")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await soloVe.GetAsync($"{ficha}/fotos")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await soloVe.PostAsJsonAsync(Ruta, Celular(OtroImei))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await soloVe.PutAsJsonAsync(ficha, Edicion())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await CambiarEstadoAsync(soloVe, celular.Id, "archivado")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SubirFotoAsync(soloVe, celular.Id)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await soloVe.PostAsync($"{ficha}/imei", null)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await gestion.PutAsJsonAsync(ficha, Edicion("iPhone 13 mini"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SubirFotoAsync(gestion, celular.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestion.PostAsync($"{ficha}/imei", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin2.PostAsJsonAsync(Ruta, Celular(OtroImei))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin2.PostAsync($"{ficha}/imei", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin2, celular.Id, "disponible")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostAsync($"{ficha}/imei", null)).StatusCode);

        // Solo las consultas de quienes pueden ver el IMEI quedaron registradas.
        var historial = await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{ficha}/historial");
        Assert.Equal(2, historial!.Items.Count(h => h.Accion == "imei_consultado"));
    }

    private static Task<HttpResponseMessage> ReordenarAsync(HttpClient http, Guid celularId, params Guid[] fotoIds) =>
        http.PutAsJsonAsync($"{Ruta}/{celularId}/fotos/orden", new ReordenarFotosRequest([.. fotoIds]));

    private static async Task<List<FotoCelularDto>> SubirFotosAsync(HttpClient http, Guid celularId, int cantidad)
    {
        var subidas = new List<FotoCelularDto>();
        for (var i = 0; i < cantidad; i++)
        {
            var subida = await SubirFotoAsync(http, celularId);
            Assert.Equal(HttpStatusCode.OK, subida.StatusCode);
            subidas.Add((await subida.Content.ReadFromJsonAsync<FotoCelularDto>())!);
        }

        return subidas;
    }

    [Fact]
    public async Task Reordenar_las_fotos_cambia_la_foto_principal_y_queda_en_el_historial()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);
        var fotos = await SubirFotosAsync(admin, celular.Id, 3);
        Guid[] nuevoOrden = [fotos[2].Id, fotos[0].Id, fotos[1].Id];

        var respuesta = await ReordenarAsync(admin, celular.Id, nuevoOrden);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(nuevoOrden, (await respuesta.Content.ReadFromJsonAsync<List<FotoCelularDto>>())!.Select(f => f.Id));
        Assert.Equal(nuevoOrden, (await admin.GetFromJsonAsync<List<FotoCelularDto>>($"{Ruta}/{celular.Id}/fotos"))!.Select(f => f.Id));
        Assert.Equal(nuevoOrden, (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}"))!.Fotos.Select(f => f.Id));
        var fila = (await admin.GetFromJsonAsync<PagedResult<CelularResumenDto>>(Ruta))!.Items.Single(c => c.Id == celular.Id);
        Assert.Equal(fotos[2].Id, fila.PortadaFotoId);

        // Una foto nueva va al final, y quitar la principal deja como principal a la que seguía.
        var cuarta = (await SubirFotosAsync(admin, celular.Id, 1))[0];
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Ruta}/{celular.Id}/fotos/{fotos[2].Id}")).StatusCode);
        Assert.Equal(
            [fotos[0].Id, fotos[1].Id, cuarta.Id],
            (await admin.GetFromJsonAsync<List<FotoCelularDto>>($"{Ruta}/{celular.Id}/fotos"))!.Select(f => f.Id));

        var historial = await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Ruta}/{celular.Id}/historial");
        Assert.Single(historial!.Items, h => h.Accion == "fotos_reordenadas");
    }

    [Fact]
    public async Task Reordenar_con_fotos_de_menos_de_mas_o_repetidas_responde_400()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);
        var fotos = await SubirFotosAsync(admin, celular.Id, 3);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Ruta}/{celular.Id}/fotos/{fotos[2].Id}")).StatusCode);

        var pedidos = new[]
        {
            new[] { fotos[1].Id },
            new[] { fotos[1].Id, fotos[0].Id, fotos[2].Id },
            new[] { fotos[1].Id, fotos[1].Id },
            new[] { fotos[1].Id, Guid.NewGuid() },
        };
        foreach (var pedido in pedidos)
        {
            var respuesta = await ReordenarAsync(admin, celular.Id, pedido);
            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            Assert.Equal("orden_de_fotos_invalido", await CodigoAsync(respuesta));
        }

        var sinCuerpo = await admin.PutAsJsonAsync($"{Ruta}/{celular.Id}/fotos/orden", new ReordenarFotosRequest(null));
        Assert.Equal(HttpStatusCode.BadRequest, sinCuerpo.StatusCode);
        Assert.Equal(
            [fotos[0].Id, fotos[1].Id],
            (await admin.GetFromJsonAsync<List<FotoCelularDto>>($"{Ruta}/{celular.Id}/fotos"))!.Select(f => f.Id));
    }

    [Fact]
    public async Task Reordenar_exige_gestionar_y_una_ficha_editable()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await CrearAsync(admin);
        var fotos = await SubirFotosAsync(admin, celular.Id, 2);
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));

        foreach (var soloVe in new[] { recepcion, tecnico })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await ReordenarAsync(soloVe, celular.Id, fotos[1].Id, fotos[0].Id)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await ReordenarAsync(api.Cliente(), celular.Id, fotos[1].Id, fotos[0].Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ReordenarAsync(gestion, celular.Id, fotos[1].Id, fotos[0].Id)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, celular.Id, "archivado")).StatusCode);
        var archivado = await ReordenarAsync(admin, celular.Id, fotos[0].Id, fotos[1].Id);
        Assert.Equal(HttpStatusCode.Conflict, archivado.StatusCode);
        Assert.Equal("celular_no_editable", await CodigoAsync(archivado));
        Assert.Equal(
            [fotos[1].Id, fotos[0].Id],
            (await admin.GetFromJsonAsync<List<FotoCelularDto>>($"{Ruta}/{celular.Id}/fotos"))!.Select(f => f.Id));
    }
}
