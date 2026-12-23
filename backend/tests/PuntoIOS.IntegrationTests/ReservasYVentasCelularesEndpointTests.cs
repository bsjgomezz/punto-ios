using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.CatalogoPublico;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Fase 9 (S24–S26): reservas con seña y ventas de celulares contra PostgreSQL real: el recorrido completo, el catálogo
/// público, los permisos, los ajustes, el vigilante y la concurrencia (reservas y ventas simultáneas, venta cruzada con el
/// vencimiento).
/// </summary>
public class ReservasYVentasCelularesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/celulares";
    private const string RutaPublica = "/api/v1/publico/celulares";

    /// <summary>IMEI válidos (Luhn) y distintos.</summary>
    private static readonly string[] Imeis =
    [
        "355260181590838",
        "350166131860913",
        "353909960308240",
        "356281948219932",
        "355181909378654",
        "357975432319483",
    ];

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    /// <summary>Celular con una foto, publicado (disponible) a $ 900.000.</summary>
    private static async Task<CelularDto> PublicarAsync(HttpClient admin, string imei)
    {
        var alta = await admin.PostAsJsonAsync(
            Ruta,
            new CrearCelularRequest("Apple", "iPhone 13", "128 GB", "Azul", "muy_bueno", 90, imei, null, ["caja"], null, 900_000m));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var celular = (await alta.Content.ReadFromJsonAsync<CelularDto>())!;

        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "celular.jpg");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Ruta}/{celular.Id}/fotos", contenido)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{Ruta}/{celular.Id}/estado", new CambiarEstadoCelularRequest("disponible"))).StatusCode);
        return celular;
    }

    private static async Task<ClienteDto> ClienteAsync(HttpClient admin, string nombre = "Ana", string telefono = "3498 111111")
    {
        var respuesta = await admin.PostAsJsonAsync(
            "/api/v1/clientes", new CrearClienteRequest(nombre, "Pérez", telefono, null, null, null));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ClienteDto>())!;
    }

    private static Task<HttpResponseMessage> ReservarAsync(
        HttpClient http, Guid celularId, Guid clienteId, decimal sena = 180_000m, DateTimeOffset? venceEn = null) =>
        http.PostAsJsonAsync(
            $"{Ruta}/{celularId}/reserva",
            new ReservarCelularRequest(clienteId, sena, "efectivo", venceEn, "Pasa el sábado"));

    private static Task<HttpResponseMessage> VenderAsync(
        HttpClient http, Guid celularId, decimal? precio = null, string? metodo = "transferencia_bancaria", Guid? clienteId = null) =>
        http.PostAsJsonAsync($"{Ruta}/{celularId}/venta", new VenderCelularRequest(clienteId, precio, metodo, "30_dias"));

    private static async Task CambiarEstadoAsync(HttpClient http, Guid celularId, string estado) =>
        Assert.Equal(
            HttpStatusCode.OK,
            (await http.PostAsJsonAsync($"{Ruta}/{celularId}/estado", new CambiarEstadoCelularRequest(estado))).StatusCode);

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static async Task<T> EnLaBaseAsync<T>(TestApi api, Func<PuntoIosDbContext, Task<T>> consulta)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>());
    }

    private static async Task<int> VencerAsync(TestApi api)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VencerReservasHandler>().HandleAsync(default);
    }

    private static async Task<List<CelularPublicoDto>> CatalogoAsync(TestApi api)
    {
        var respuesta = await api.Cliente().GetAsync(RutaPublica);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<List<CelularPublicoDto>>())!;
    }

    private static void SinErroresInternos(IEnumerable<HttpResponseMessage> respuestas) =>
        Assert.All(respuestas, r => Assert.True((int)r.StatusCode < 500, $"Respuesta {(int)r.StatusCode}"));

    [Fact]
    public async Task Reservar_extender_cancelar_decidir_la_sena_y_vender_con_reserva()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await PublicarAsync(admin, Imeis[0]);
        var ana = await ClienteAsync(admin);

        // Reservar: 201 con la ficha, el celular reservado y la reserva activa (vence con las 72 h de los ajustes).
        var antes = DateTimeOffset.UtcNow;
        var respuesta = await ReservarAsync(admin, celular.Id, ana.Id);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var reservado = (await respuesta.Content.ReadFromJsonAsync<CelularDto>())!;
        Assert.Equal("reservado", reservado.Estado);
        var activa = reservado.ReservaActiva!;
        Assert.Equal((900_000m, 180_000m, "efectivo", "activa", "pendiente"), (activa.PrecioAcordado, activa.MontoSena, activa.MetodoPagoSena, activa.Estado, activa.DestinoSena));
        Assert.Equal((ana.Id, "Ana Pérez", "3498 111111"), (activa.Cliente.Id, activa.Cliente.Nombre, activa.Cliente.Telefono));
        Assert.InRange(activa.VenceEn, antes.AddHours(72).AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(72).AddMinutes(1));
        Assert.Single(reservado.Reservas);

        // La web pública sigue mostrándolo, como "reservado".
        Assert.Equal("reservado", (await CatalogoAsync(api)).Single(c => c.Id == celular.Id).Estado);

        // No se edita ni se cambia de estado a mano.
        var aMano = await admin.PostAsJsonAsync($"{Ruta}/{celular.Id}/estado", new CambiarEstadoCelularRequest("oculto"));
        Assert.Equal(HttpStatusCode.Conflict, aMano.StatusCode);
        Assert.Equal("usar_reserva", await CodigoAsync(aMano));

        // Extender.
        var nuevoVencimiento = DateTimeOffset.UtcNow.AddDays(5);
        var extendida = await admin.PutAsJsonAsync($"{Ruta}/{celular.Id}/reserva/vencimiento", new ExtenderReservaRequest(nuevoVencimiento));
        Assert.Equal(HttpStatusCode.OK, extendida.StatusCode);
        Assert.Equal(
            nuevoVencimiento.ToUnixTimeMilliseconds(),
            (await extendida.Content.ReadFromJsonAsync<CelularDto>())!.ReservaActiva!.VenceEn.ToUnixTimeMilliseconds());
        var lejos = await admin.PutAsJsonAsync($"{Ruta}/{celular.Id}/reserva/vencimiento", new ExtenderReservaRequest(DateTimeOffset.UtcNow.AddDays(31)));
        Assert.Equal(HttpStatusCode.BadRequest, lejos.StatusCode);
        Assert.Equal("vencimiento_invalido", await CodigoAsync(lejos));

        // Cancelar: queda oculto (fuera de la tienda, con sus datos y fotos) y la seña, por decidir.
        var sinMotivo = await admin.PostAsJsonAsync($"{Ruta}/{celular.Id}/reserva/cancelar", new CancelarReservaRequest(null));
        Assert.Equal("motivo_requerido", await CodigoAsync(sinMotivo));
        var cancelada = await admin.PostAsJsonAsync($"{Ruta}/{celular.Id}/reserva/cancelar", new CancelarReservaRequest("Se arrepintió"));
        Assert.Equal(HttpStatusCode.OK, cancelada.StatusCode);
        var libre = (await cancelada.Content.ReadFromJsonAsync<CelularDto>())!;
        Assert.Equal(("oculto", true), (libre.Estado, libre.VentaCaida));
        Assert.Equal((900_000m, 1), (libre.PrecioVenta!.Value, libre.Fotos.Count));
        Assert.DoesNotContain(await CatalogoAsync(api), c => c.Id == celular.Id);
        Assert.Null(libre.ReservaActiva);
        var historial = Assert.Single(libre.Reservas);
        Assert.Equal(("cancelada", "por_decidir", "Se arrepintió"), (historial.Estado, historial.DestinoSena, historial.MotivoCancelacion));
        var otraCancelacion = await admin.PostAsJsonAsync($"{Ruta}/{celular.Id}/reserva/cancelar", new CancelarReservaRequest("Otra vez"));
        Assert.Equal(HttpStatusCode.Conflict, otraCancelacion.StatusCode);
        Assert.Equal("reserva_no_activa", await CodigoAsync(otraCancelacion));

        var porDecidir = await admin.GetFromJsonAsync<PagedResult<ReservaResumenDto>>($"{Ruta}/reservas?estado=por_decidir");
        Assert.Equal((historial.Id, celular.Id, "iPhone 13"), (porDecidir!.Items.Single().Id, porDecidir.Items.Single().CelularId, porDecidir.Items.Single().Modelo));

        // Decidir la seña: una sola vez.
        var retenida = await admin.PostAsJsonAsync($"{Ruta}/reservas/{historial.Id}/sena", new DecidirSenaRequest("retenida"));
        Assert.Equal(HttpStatusCode.OK, retenida.StatusCode);
        Assert.Equal("retenida", (await retenida.Content.ReadFromJsonAsync<ReservaDto>())!.DestinoSena);
        var otraVez = await admin.PostAsJsonAsync($"{Ruta}/reservas/{historial.Id}/sena", new DecidirSenaRequest("devuelta"));
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
        Assert.Equal("sena_ya_decidida", await CodigoAsync(otraVez));
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await admin.PostAsJsonAsync($"{Ruta}/reservas/{Guid.NewGuid()}/sena", new DecidirSenaRequest("devuelta"))).StatusCode);
        Assert.Empty((await admin.GetFromJsonAsync<PagedResult<ReservaResumenDto>>($"{Ruta}/reservas?estado=por_decidir"))!.Items);

        // Volver a publicar, reservar de nuevo y vender: la seña se aplica y se cobra solo el saldo.
        Assert.Equal("celular_no_disponible", await CodigoAsync(await ReservarAsync(admin, celular.Id, ana.Id)));
        await CambiarEstadoAsync(admin, celular.Id, "disponible");
        Assert.Equal(HttpStatusCode.Created, (await ReservarAsync(admin, celular.Id, ana.Id, 100_000m)).StatusCode);
        var menor = await VenderAsync(admin, celular.Id, precio: 90_000m);
        Assert.Equal("precio_menor_que_sena", await CodigoAsync(menor));
        var sinMetodo = await VenderAsync(admin, celular.Id, metodo: null);
        Assert.Equal("metodo_pago_requerido", await CodigoAsync(sinMetodo));
        var venta = await VenderAsync(admin, celular.Id, precio: 880_000m);
        Assert.Equal(HttpStatusCode.Created, venta.StatusCode);
        var vendido = (await venta.Content.ReadFromJsonAsync<CelularDto>())!;
        Assert.Equal("vendido", vendido.Estado);
        var dto = vendido.Venta!;
        Assert.Equal((880_000m, 100_000m, 780_000m, "transferencia_bancaria", "30_dias"), (dto.PrecioFinal, dto.SenaAplicada, dto.Saldo, dto.MetodoPagoSaldo, dto.Garantia));
        Assert.Equal(ana.Id, dto.Cliente!.Id);
        Assert.Equal(OpcionesDeGarantia.VenceEn(30, DateTimeOffset.UtcNow), dto.GarantiaVenceEn);
        Assert.Equal(["convertida", "cancelada"], vendido.Reservas.Select(r => r.Estado));
        Assert.Equal("aplicada", vendido.Reservas[0].DestinoSena);

        // Sale del catálogo público y no se vuelve a vender ni a reservar.
        Assert.DoesNotContain(await CatalogoAsync(api), c => c.Id == celular.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Cliente().GetAsync($"{RutaPublica}/{celular.Id}")).StatusCode);
        Assert.Equal("celular_no_disponible", await CodigoAsync(await VenderAsync(admin, celular.Id)));
        Assert.Equal("celular_no_disponible", await CodigoAsync(await ReservarAsync(admin, celular.Id, ana.Id)));
        var aVendido = await admin.PostAsJsonAsync($"{Ruta}/{celular.Id}/estado", new CambiarEstadoCelularRequest("archivado"));
        Assert.Equal("usar_venta", await CodigoAsync(aVendido));

        // Listado de ventas (sin costos no hay ganancia; el admin sí la ve) y auditoría con todas las acciones.
        var ventas = await admin.GetFromJsonAsync<PagedResult<VentaResumenDto>>($"{Ruta}/ventas");
        var fila = Assert.Single(ventas!.Items);
        Assert.Equal((celular.Id, 780_000m, "Ana Pérez"), (fila.CelularId, fila.Saldo, fila.Cliente!.Nombre));
        var hoyEnArgentina = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime);
        Assert.Single((await admin.GetFromJsonAsync<PagedResult<VentaResumenDto>>(
            $"{Ruta}/ventas?desde={hoyEnArgentina:yyyy-MM-dd}&hasta={hoyEnArgentina:yyyy-MM-dd}"))!.Items);
        Assert.Empty((await admin.GetFromJsonAsync<PagedResult<VentaResumenDto>>(
            $"{Ruta}/ventas?desde={hoyEnArgentina.AddDays(1):yyyy-MM-dd}"))!.Items);
        var rango = await admin.GetAsync($"{Ruta}/ventas?desde=2026-12-10&hasta=2026-12-01");
        Assert.Equal(HttpStatusCode.BadRequest, rango.StatusCode);
        Assert.Equal("rango_invalido", await CodigoAsync(rango));
        var acciones = await EnLaBaseAsync(api, db => db.Auditoria
            .Where(r => r.Entidad == EntidadesAuditadas.Celular && r.EntidadId == celular.Id)
            .Select(r => r.Accion)
            .ToListAsync());
        Assert.Equal(2, acciones.Count(a => a == AccionesAuditadas.Reservado));
        Assert.Contains(AccionesAuditadas.ReservaExtendida, acciones);
        Assert.Contains(AccionesAuditadas.ReservaCancelada, acciones);
        Assert.Contains(AccionesAuditadas.SenaRetenida, acciones);
        Assert.Contains(AccionesAuditadas.Vendido, acciones);
        var historialDelCelular = await admin.GetStringAsync($"{Ruta}/{celular.Id}/historial");
        Assert.Contains("reserva_cancelada", historialDelCelular);
    }

    [Fact]
    public async Task Venta_directa_a_consumidor_final_copia_el_costo_y_solo_lo_ve_quien_tiene_ver_costos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@puntoios.test", RolesDeSistema.RecepcionVentasId));
        var celular = await PublicarAsync(admin, Imeis[1]);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Ruta}/{celular.Id}/costo", new CambiarCostoCompraRequest(600_000m))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"{Ruta}/{celular.Id}/gastos", new AgregarGastoRequest("Batería", 50_000m))).StatusCode);

        var venta = await VenderAsync(recepcion, celular.Id, metodo: "efectivo");

        Assert.Equal(HttpStatusCode.Created, venta.StatusCode);
        var sinCostos = (await venta.Content.ReadFromJsonAsync<CelularDto>())!.Venta!;
        Assert.Equal((900_000m, 0m, 900_000m), (sinCostos.PrecioFinal, sinCostos.SenaAplicada, sinCostos.Saldo));
        Assert.Null(sinCostos.Cliente);
        Assert.Null(sinCostos.CostoTotal);
        Assert.Null(sinCostos.Ganancia);
        Assert.Null((await recepcion.GetFromJsonAsync<PagedResult<VentaResumenDto>>($"{Ruta}/ventas"))!.Items.Single().Ganancia);
        var conCostos = (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}"))!.Venta!;
        Assert.Equal((650_000m, 250_000m), (conCostos.CostoTotal!.Value, conCostos.Ganancia!.Value));

        // Un gasto posterior no cambia la venta (snapshot): con el celular vendido ni siquiera se puede cargar.
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"{Ruta}/{celular.Id}/gastos", new AgregarGastoRequest("Otro", 1m))).StatusCode);
        Assert.Equal(650_000m, (await admin.GetFromJsonAsync<PagedResult<VentaResumenDto>>($"{Ruta}/ventas"))!.Items.Single().CostoTotal);
    }

    [Fact]
    public async Task Permisos_ajustes_y_validaciones()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@puntoios.test", RolesDeSistema.TecnicoId));
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@puntoios.test", RolesDeSistema.RecepcionVentasId));
        var celular = await PublicarAsync(admin, Imeis[2]);
        var ana = await ClienteAsync(admin);

        // La migración dejó los ajustes por defecto en el local existente.
        Assert.Equal(new AjustesDeReservasDto(20, 72), await tecnico.GetFromJsonAsync<AjustesDeReservasDto>($"{Ruta}/ajustes-reservas"));

        // El técnico ve pero no reserva ni vende; Recepción reserva y vende pero no cambia los ajustes (no ve costos).
        Assert.Equal(HttpStatusCode.Forbidden, (await ReservarAsync(tecnico, celular.Id, ana.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await VenderAsync(tecnico, celular.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tecnico.GetAsync($"{Ruta}/reservas")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tecnico.GetAsync($"{Ruta}/ventas")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await recepcion.PutAsJsonAsync($"{Ruta}/ajustes-reservas", new AjustesDeReservasRequest(30, 48))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await tecnico.PutAsJsonAsync($"{Ruta}/ajustes-reservas", new AjustesDeReservasRequest(30, 48))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync($"{Ruta}/reservas")).StatusCode);

        // Ajustes: 400 por campo con "errors" estilo ValidationProblem.
        var invalidos = await admin.PutAsJsonAsync($"{Ruta}/ajustes-reservas", new AjustesDeReservasRequest(101, 0));
        Assert.Equal(HttpStatusCode.BadRequest, invalidos.StatusCode);
        var problema = await invalidos.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("porcentaje_sena_invalido", problema.GetProperty("codigo").GetString());
        var claves = problema.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Equal(["porcentajeSena", "horasDeReserva"], claves);
        var soloHoras = await (await admin.PutAsJsonAsync($"{Ruta}/ajustes-reservas", new AjustesDeReservasRequest(30, 721)))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("horas_de_reserva_invalidas", soloHoras.GetProperty("codigo").GetString());
        Assert.Equal(["horasDeReserva"], soloHoras.GetProperty("errors").EnumerateObject().Select(p => p.Name));
        var cambiados = await admin.PutAsJsonAsync($"{Ruta}/ajustes-reservas", new AjustesDeReservasRequest(30, 24));
        Assert.Equal(new AjustesDeReservasDto(30, 24), await cambiados.Content.ReadFromJsonAsync<AjustesDeReservasDto>());

        // Reservar sin vencimiento usa las horas nuevas.
        var antes = DateTimeOffset.UtcNow;
        var reservado = (await (await ReservarAsync(recepcion, celular.Id, ana.Id)).Content.ReadFromJsonAsync<CelularDto>())!;
        Assert.InRange(reservado.ReservaActiva!.VenceEn, antes.AddHours(24).AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(24).AddMinutes(1));

        // Validaciones de la reserva.
        var otro = await PublicarAsync(admin, Imeis[3]);
        Assert.Equal("sena_invalida", await CodigoAsync(await ReservarAsync(admin, otro.Id, ana.Id, sena: 900_000.01m)));
        Assert.Equal("sena_invalida", await CodigoAsync(await ReservarAsync(admin, otro.Id, ana.Id, sena: 0m)));
        Assert.Equal(
            "vencimiento_invalido",
            await CodigoAsync(await ReservarAsync(admin, otro.Id, ana.Id, venceEn: DateTimeOffset.UtcNow.AddMinutes(-5))));
        var inexistente = await ReservarAsync(admin, otro.Id, Guid.NewGuid());
        Assert.Equal((HttpStatusCode.NotFound, "cliente_inexistente"), (inexistente.StatusCode, await CodigoAsync(inexistente)));
        Assert.Equal(HttpStatusCode.NotFound, (await ReservarAsync(admin, Guid.NewGuid(), ana.Id)).StatusCode);
        var invalidoFiltro = await admin.GetAsync($"{Ruta}/reservas?estado=vencidas");
        Assert.Equal("estado_invalido", await CodigoAsync(invalidoFiltro));

        // Una ficha anulada no puede reservar.
        var nueva = await admin.PostAsJsonAsync(
            "/api/v1/clientes", new CrearClienteRequest("Ana", "Pérez", "3498 222222", null, null, null, AnularClienteId: ana.Id));
        Assert.Equal(HttpStatusCode.Created, nueva.StatusCode);
        var anulada = await ReservarAsync(admin, otro.Id, ana.Id);
        Assert.Equal((HttpStatusCode.Conflict, "ficha_anulada"), (anulada.StatusCode, await CodigoAsync(anulada)));

        // Listado paginado: pageSize por encima de 100 se recorta a 100.
        var pagina = await admin.GetFromJsonAsync<PagedResult<ReservaResumenDto>>($"{Ruta}/reservas?estado=todas&pageSize=500");
        Assert.Equal((1, 100), (pagina!.TotalCount, pagina.PageSize));
        Assert.Equal(celular.Id, pagina.Items.Single().CelularId);
        var ventas = await admin.GetFromJsonAsync<PagedResult<VentaResumenDto>>($"{Ruta}/ventas?pageSize=500&page=1");
        Assert.Equal(100, ventas!.PageSize);
        Assert.Equal(5, (await admin.GetFromJsonAsync<PagedResult<VentaResumenDto>>($"{Ruta}/ventas?pageSize=5"))!.PageSize);
    }

    [Fact]
    public async Task El_vigilante_vence_la_reserva_oculta_el_celular_y_avisa_a_quienes_venden()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("recepcion@puntoios.test", RolesDeSistema.RecepcionVentasId);
        await api.RegistrarUsuarioAsync("tecnico@puntoios.test", RolesDeSistema.TecnicoId);
        var vencido = await PublicarAsync(admin, Imeis[0]);
        var vigente = await PublicarAsync(admin, Imeis[1]);
        var ana = await ClienteAsync(admin);
        Assert.Equal(HttpStatusCode.Created, (await ReservarAsync(admin, vencido.Id, ana.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ReservarAsync(admin, vigente.Id, ana.Id)).StatusCode);
        await EnLaBaseAsync(api, db => db.Database.ExecuteSqlRawAsync(
            "UPDATE reservas_celular SET vence_en = now() - interval '1 minute' WHERE celular_id = {0}", vencido.Id));

        Assert.Equal(1, await VencerAsync(api));

        var ficha = (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{vencido.Id}"))!;
        Assert.Equal(("oculto", true), (ficha.Estado, ficha.VentaCaida));
        Assert.Equal(("vencida", "por_decidir"), (ficha.Reservas[0].Estado, ficha.Reservas[0].DestinoSena));
        Assert.Equal("reservado", (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{vigente.Id}"))!.Estado);
        var avisos = await EnLaBaseAsync(api, db => db.Notificaciones
            .Where(n => n.Tipo == TiposDeNotificacion.ReservaVencida)
            .ToListAsync());
        Assert.Equal(2, avisos.Count); // administrador y Recepción; el técnico no vende
        Assert.All(avisos, a => Assert.Equal($"/celulares/{vencido.Id}", a.Enlace));
        Assert.Equal(
            "Venció la reserva del iPhone 13 128 GB de Ana Pérez: decidí qué hacer con la seña. El celular quedó fuera de la tienda",
            avisos[0].Texto);
        Assert.Equal(AccionesAuditadas.ReservaVencida, await EnLaBaseAsync(api, db => db.Auditoria
            .Where(r => r.EntidadId == vencido.Id)
            .OrderByDescending(r => r.Fecha)
            .Select(r => r.Accion)
            .FirstAsync()));
        Assert.Equal(0, await VencerAsync(api));
    }

    [Fact]
    public async Task La_venta_caida_se_distingue_de_un_oculto_a_proposito_hasta_volver_a_publicar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ana = await ClienteAsync(admin);
        var caido = await PublicarAsync(admin, Imeis[0]);
        var aProposito = await PublicarAsync(admin, Imeis[1]);
        await CambiarEstadoAsync(admin, aProposito.Id, "oculto");

        async Task<List<Guid>> CaidosEnLaListaAsync() =>
            (await admin.GetFromJsonAsync<PagedResult<CelularResumenDto>>(Ruta))!.Items.Where(c => c.VentaCaida).Select(c => c.Id).ToList();
        async Task<bool> CaidoEnLaFichaAsync(Guid id) => (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{id}"))!.VentaCaida;

        Assert.Empty(await CaidosEnLaListaAsync());
        Assert.Equal(HttpStatusCode.Created, (await ReservarAsync(admin, caido.Id, ana.Id)).StatusCode);
        Assert.False(await CaidoEnLaFichaAsync(caido.Id));
        var cancelada = await admin.PostAsJsonAsync($"{Ruta}/{caido.Id}/reserva/cancelar", new CancelarReservaRequest("No vino"));
        Assert.Equal(HttpStatusCode.OK, cancelada.StatusCode);

        // Decidir la seña o editar los datos no lo saca de la espera.
        var reservaId = (await cancelada.Content.ReadFromJsonAsync<CelularDto>())!.Reservas[0].Id;
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"{Ruta}/reservas/{reservaId}/sena", new DecidirSenaRequest("devuelta"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Ruta}/{caido.Id}/costo", new CambiarCostoCompraRequest(1m))).StatusCode);
        Assert.Equal([caido.Id], await CaidosEnLaListaAsync());
        Assert.True(await CaidoEnLaFichaAsync(caido.Id));
        Assert.False(await CaidoEnLaFichaAsync(aProposito.Id));

        // Volver a publicar: otra vez en la tienda. Si después lo ocultan a propósito, ya no cuenta como venta caída.
        await CambiarEstadoAsync(admin, caido.Id, "disponible");
        Assert.Contains(await CatalogoAsync(api), c => c.Id == caido.Id);
        Assert.Empty(await CaidosEnLaListaAsync());
        await CambiarEstadoAsync(admin, caido.Id, "oculto");
        Assert.Empty(await CaidosEnLaListaAsync());
        Assert.False(await CaidoEnLaFichaAsync(caido.Id));
    }

    [Fact]
    public async Task Dos_reservas_simultaneas_del_mismo_equipo_una_201_y_otra_409()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ana = await ClienteAsync(admin);
        var beto = await ClienteAsync(admin, "Beto", "3498 333333");

        for (var ronda = 0; ronda < 3; ronda++)
        {
            var celular = await PublicarAsync(admin, Imeis[ronda]);

            var respuestas = await Task.WhenAll(
                ReservarAsync(api.ClienteAdministrador(), celular.Id, ana.Id),
                ReservarAsync(api.ClienteAdministrador(), celular.Id, beto.Id));

            SinErroresInternos(respuestas);
            Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created);
            var rechazada = Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Conflict);
            Assert.Equal("celular_no_disponible", await CodigoAsync(rechazada));
            Assert.Equal(1, await EnLaBaseAsync(api, db => db.ReservasCelular.CountAsync(
                r => r.CelularId == celular.Id && r.Estado == EstadosDeReserva.Activa)));
        }
    }

    [Fact]
    public async Task Dos_ventas_simultaneas_una_201_y_otra_409()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var celular = await PublicarAsync(admin, Imeis[4]);

        var respuestas = await Task.WhenAll(
            VenderAsync(api.ClienteAdministrador(), celular.Id),
            VenderAsync(api.ClienteAdministrador(), celular.Id));

        SinErroresInternos(respuestas);
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal("celular_no_disponible", await CodigoAsync(Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Conflict)));
        Assert.Equal(1, await EnLaBaseAsync(api, db => db.VentasCelular.CountAsync(v => v.CelularId == celular.Id)));
    }

    [Fact]
    public async Task Venta_y_vencimiento_cruzados_terminan_en_un_estado_coherente()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ana = await ClienteAsync(admin);

        for (var ronda = 0; ronda < 3; ronda++)
        {
            var celular = await PublicarAsync(admin, Imeis[ronda]);
            Assert.Equal(HttpStatusCode.Created, (await ReservarAsync(admin, celular.Id, ana.Id)).StatusCode);
            await EnLaBaseAsync(api, db => db.Database.ExecuteSqlRawAsync(
                "UPDATE reservas_celular SET vence_en = now() - interval '1 minute' WHERE celular_id = {0}", celular.Id));

            var venta = VenderAsync(api.ClienteAdministrador(), celular.Id);
            var vencimiento = VencerAsync(api);
            await Task.WhenAll(venta, vencimiento);
            var respuesta = await venta;
            var vencidas = await vencimiento;

            // Gana uno solo: o la venta (con la reserva convertida), o el vencimiento (oculto, sin venta y con un 409).
            var reserva = await EnLaBaseAsync(api, db => db.ReservasCelular.SingleAsync(r => r.CelularId == celular.Id));
            var registrada = await EnLaBaseAsync(api, db => db.VentasCelular.SingleOrDefaultAsync(v => v.CelularId == celular.Id));
            var estado = (await admin.GetFromJsonAsync<CelularDto>($"{Ruta}/{celular.Id}"))!.Estado;
            if (vencidas == 1)
            {
                Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
                Assert.Equal("celular_no_disponible", await CodigoAsync(respuesta));
                Assert.Equal((EstadosDeReserva.Vencida, DestinosDeSena.PorDecidir), (reserva.Estado, reserva.DestinoSena));
                Assert.Null(registrada);
                Assert.Equal("oculto", estado);
            }
            else
            {
                Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
                Assert.Equal((EstadosDeReserva.Convertida, DestinosDeSena.Aplicada), (reserva.Estado, reserva.DestinoSena));
                Assert.Equal((180_000m, (Guid?)reserva.Id), (registrada!.SenaAplicada, registrada.ReservaId));
                Assert.Equal("vendido", estado);
            }
        }
    }
}
