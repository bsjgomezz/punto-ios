using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Api.Pedidos;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Infrastructure.Persistence;
using static PuntoIOS.IntegrationTests.CompraDeIphonesEndpointTests;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Comprobantes que nadie revisa, contra PostgreSQL real y con el reloj de toda la API controlado: primero el recordatorio, 48
/// horas después de ese aviso el iPhone vuelve a la venta, y al revisar el comprobante se aparta de nuevo o el pedido queda con un
/// iPhone que falta. Un pedido nunca libera, vende ni aparta un celular que es de otro.
/// </summary>
public class ComprobantesSinRevisarEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string RutaPedidos = "/api/v1/mi-cuenta/pedidos";
    private const string RutaPanel = "/api/v1/pedidos";
    private const decimal Precio = 850_000m;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    private readonly RelojMovible _reloj = new();

    /// <summary>El reloj real más lo que se lo adelantó.</summary>
    private sealed class RelojMovible : TimeProvider
    {
        private TimeSpan _adelanto;

        public void Adelantar(double horas) => _adelanto += TimeSpan.FromHours(horas);

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _adelanto;
    }

    private async Task<(TestApi Api, HttpClient Admin)> CrearTiendaAsync()
    {
        var api = await TestApi.CrearAsync(
            postgres, LimitesAltos, servicios: s => s.Replace(ServiceDescriptor.Singleton<TimeProvider>(_reloj)));
        var admin = api.ClienteAdministrador();
        var datos = await admin.PutAsJsonAsync(
            "/api/v1/tienda/datos-para-transferir",
            new DatosParaTransferirRequest("punto.ios", "2850590940090418135201", "Punto iOS SRL", "Macro", null));
        Assert.Equal(HttpStatusCode.OK, datos.StatusCode);
        return (api, admin);
    }

    private static async Task<PedidoDto> PedirAsync(HttpClient cliente, decimal total, params Guid[] iphones) =>
        await PedidoAsync(await CompraDeIphonesEndpointTests.PedirAsync(cliente, total, iphones, "transferencia"));

    private static async Task<HttpResponseMessage> SubirAsync(HttpClient cliente, Guid pedidoId)
    {
        var archivo = new ByteArrayContent(Png);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var formulario = new MultipartFormDataContent { { archivo, "archivo", "comprobante.png" } };
        return await cliente.PostAsync($"{RutaPedidos}/{pedidoId}/comprobante", formulario);
    }

    /// <summary>Ana pide esos iPhones y sube el comprobante.</summary>
    private static async Task<(HttpClient Ana, Guid PedidoId)> PedidoInformadoAsync(TestApi api, params Guid[] iphones)
    {
        var ana = await CompradorAsync(api, "uid-ana", iphones);
        var pedido = await PedirAsync(ana, Precio * iphones.Length, iphones);
        Assert.Equal(HttpStatusCode.OK, (await SubirAsync(ana, pedido.Id)).StatusCode);
        return (ana, pedido.Id);
    }

    private static async Task<int> RecordarAsync(TestApi api)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<RecordarComprobantesHandler>().HandleAsync(default);
    }

    private static async Task<int> LiberarAsync(TestApi api)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<LiberarCelularesSinRevisarHandler>().HandleAsync(default);
    }

    /// <summary>Pasa el tiempo sin que nadie revise: el recordatorio y, dos días después, la liberación.</summary>
    private async Task LiberarSinRevisarAsync(TestApi api)
    {
        _reloj.Adelantar(24);
        Assert.Equal(1, await RecordarAsync(api));
        _reloj.Adelantar(48);
        Assert.Equal(1, await LiberarAsync(api));
    }

    private static async Task<T> EnLaBaseAsync<T>(TestApi api, Func<PuntoIosDbContext, Task<T>> consulta)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>());
    }

    private static Task<PedidoDeTienda> PedidoEnLaBaseAsync(TestApi api, Guid id) =>
        EnLaBaseAsync(api, db => db.PedidosTienda.AsNoTracking().SingleAsync(p => p.Id == id));

    private static Task<List<Notificacion>> AvisosAsync(TestApi api, string tipo) =>
        EnLaBaseAsync(api, db => db.Notificaciones.AsNoTracking().Where(n => n.Tipo == tipo).ToListAsync());

    private static Task<int> AuditadosAsync(TestApi api, Guid entidadId, string accion) =>
        EnLaBaseAsync(api, db => db.Auditoria.CountAsync(r => r.EntidadId == entidadId && r.Accion == accion && r.UsuarioId == null));

    private static async Task<PedidoPanelDto> FichaAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<PedidoPanelDto>($"{RutaPanel}/{id}"))!;

    private static async Task<PedidoPanelDto> OkAsync(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<PedidoPanelDto>())!;
    }

    private static async Task<HttpResponseMessage> RevisarAsync(TestApi api, HttpClient admin, Guid id, bool confirmar)
    {
        var comprobanteId = (await PedidoEnLaBaseAsync(api, id)).Comprobantes[^1].Id;
        return confirmar
            ? await admin.PostAsJsonAsync($"{RutaPanel}/{id}/pago/confirmar", new { comprobanteId })
            : await admin.PostAsJsonAsync($"{RutaPanel}/{id}/pago/rechazar", new { comprobanteId, motivo = "No se lee el monto" });
    }

    private static Task<HttpResponseMessage> EstadoAsync(HttpClient admin, Guid id, string estado, string? motivo = null) =>
        admin.PostAsJsonAsync($"{RutaPanel}/{id}/estado", new CambiarEstadoPedidoRequest(estado, motivo));

    private static Task<HttpResponseMessage> EntregarAsync(HttpClient admin, Guid id, Guid iphoneId) =>
        admin.PostAsJsonAsync(
            $"{RutaPanel}/{id}/estado",
            new CambiarEstadoPedidoRequest(
                "entregado", null, Precio, "transferencia_bancaria", [new GarantiaDeCelularRequest(iphoneId, "sin_garantia")]));

    /// <summary>Otro cliente pide el iPhone liberado.</summary>
    private static async Task<Guid> OtroLoPideAsync(TestApi api, Guid iphoneId)
    {
        var beto = await CompradorAsync(api, "uid-beto", iphoneId);
        return (await PedirAsync(beto, Precio, iphoneId)).Id;
    }

    [Fact]
    public async Task El_recordatorio_sale_a_las_24_horas_una_sola_vez_y_dice_desde_cuando_vuelve_a_la_venta()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var (_, id) = await PedidoInformadoAsync(api, await PublicarIphoneAsync(admin));

        _reloj.Adelantar(23.9);
        Assert.Equal(0, await RecordarAsync(api));
        _reloj.Adelantar(0.2);
        Assert.Equal(1, await RecordarAsync(api));
        Assert.Equal(0, await RecordarAsync(api));
        _reloj.Adelantar(30);
        Assert.Equal(0, await RecordarAsync(api));

        var pedido = await PedidoEnLaBaseAsync(api, id);
        var aviso = Assert.Single(await AvisosAsync(api, "comprobante_sin_revisar"));
        Assert.Equal(($"/pedidos/{id}", $"Falta revisar el pago del pedido {pedido.Numero}"), (aviso.Enlace, aviso.Titulo));
        var desde = pedido.RecordatorioDeComprobanteEn!.Value.AddHours(48).ToOffset(TimeSpan.FromHours(-3));
        Assert.EndsWith($"el iPhone vuelve a la venta desde el {desde:dd/MM} a las {desde:HH:mm}.", aviso.Texto, StringComparison.Ordinal);
        Assert.Equal(1, await AuditadosAsync(api, id, "comprobante_recordado"));
    }

    [Fact]
    public async Task Un_pedido_sin_iphone_o_preparado_tambien_se_recuerda_pero_no_promete_ni_libera_nada()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var (iphoneId, fundaId) = (await PublicarIphoneAsync(admin), await PublicarFundaAsync(admin));
        var (_, preparado) = await PedidoInformadoAsync(api, iphoneId);
        await OkAsync(await EstadoAsync(admin, preparado, "preparado"));
        var beto = await CompradorAsync(api, "uid-beto");
        await PonerEnElCarritoAsync(beto, [fundaId]);
        var deAccesorios = (await PedirAsync(beto, 25_000m)).Id;
        Assert.Equal(HttpStatusCode.OK, (await SubirAsync(beto, deAccesorios)).StatusCode);

        _reloj.Adelantar(25);
        Assert.Equal(2, await RecordarAsync(api));
        _reloj.Adelantar(500);
        Assert.Equal(0, await LiberarAsync(api));

        Assert.All(
            await AvisosAsync(api, "comprobante_sin_revisar"),
            a => Assert.DoesNotContain("venta", a.Texto, StringComparison.Ordinal));
        Assert.Equal(("reservado", (Guid?)preparado), await CelularEnLaBaseAsync(api, iphoneId));
        Assert.Equal(1, await StockReservadoAsync(api, fundaId));
        Assert.Empty(await AvisosAsync(api, "iphone_liberado"));
    }

    [Fact]
    public async Task Un_comprobante_de_hace_10_dias_recibe_primero_el_recordatorio_y_recien_48_horas_despues_se_libera()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var iphoneId = await PublicarIphoneAsync(admin);
        var (_, id) = await PedidoInformadoAsync(api, iphoneId);

        _reloj.Adelantar(240);
        Assert.Equal(0, await LiberarAsync(api));
        Assert.Equal(1, await RecordarAsync(api));
        Assert.Equal(0, await LiberarAsync(api));
        _reloj.Adelantar(47.9);
        Assert.Equal(0, await LiberarAsync(api));
        Assert.Equal(("reservado", (Guid?)id), await CelularEnLaBaseAsync(api, iphoneId));

        _reloj.Adelantar(0.2);
        Assert.Equal(1, await LiberarAsync(api));
        Assert.Equal(0, await LiberarAsync(api));
        Assert.Equal(("disponible", (Guid?)null), await CelularEnLaBaseAsync(api, iphoneId));
        Assert.Single(await AvisosAsync(api, "iphone_liberado"));
        Assert.Equal((1, 1), (
            await AuditadosAsync(api, id, "celulares_liberados"), await AuditadosAsync(api, iphoneId, "reserva_vencida")));
    }

    [Fact]
    public async Task Al_liberar_el_pedido_sigue_a_revisar_con_sus_accesorios_apartados_y_lo_ven_el_local_y_el_cliente()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var (iphoneId, fundaId) = (await PublicarIphoneAsync(admin), await PublicarFundaAsync(admin));
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [fundaId], iphoneId);
        var id = (await PedirAsync(ana, 875_000m, iphoneId)).Id;
        Assert.Equal(HttpStatusCode.OK, (await SubirAsync(ana, id)).StatusCode);

        await LiberarSinRevisarAsync(api);
        _reloj.Adelantar(100);
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<VencerPedidosHandler>().HandleAsync(default));
        }

        var ficha = await FichaAsync(admin, id);
        Assert.Equal(("pendiente", "informado", "en_venta"), (ficha.Estado, ficha.EstadoDePago, ficha.Celulares[0].Situacion));
        Assert.NotNull(ficha.CelularesLiberadosEn);
        var fila = Assert.Single((await admin.GetFromJsonAsync<PagedResult<PedidoPanelResumenDto>>(RutaPanel))!.Items);
        Assert.Equal((ficha.CelularesLiberadosEn, "en_venta"), (fila.CelularesLiberadosEn, fila.Celulares[0].Situacion));
        var mio = (await ana.GetFromJsonAsync<PedidoDto>($"{RutaPedidos}/{id}"))!;
        Assert.Equal(("en_venta", (DatosParaTransferirDto?)null), (mio.Celulares[0].Situacion, mio.DatosParaTransferir));
        Assert.NotNull(Assert.Single((await ana.GetFromJsonAsync<PagedResult<PedidoResumenDto>>(RutaPedidos))!.Items).CelularesLiberadosEn);
        Assert.Equal(1, await StockReservadoAsync(api, fundaId));

        // Sin revisar el comprobante no se separa ni se entrega algo que se está vendiendo.
        await ProblemaAsync(await EstadoAsync(admin, id, "preparado"), HttpStatusCode.Conflict, "pago_por_revisar");
        await ProblemaAsync(await EntregarAsync(admin, id, iphoneId), HttpStatusCode.Conflict, "pago_por_revisar");

        // Otro lo pide mientras tanto: el local y el cliente lo ven antes de que nadie confirme.
        await OtroLoPideAsync(api, iphoneId);
        Assert.Equal("no_disponible", (await FichaAsync(admin, id)).Celulares[0].Situacion);
        Assert.Equal("no_disponible", (await ana.GetFromJsonAsync<PedidoDto>($"{RutaPedidos}/{id}"))!.Celulares[0].Situacion);
    }

    [Fact]
    public async Task Confirmar_despues_de_liberado_lo_aparta_de_nuevo_y_se_entrega_al_precio_del_pedido()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var iphoneId = await PublicarIphoneAsync(admin);
        var (_, id) = await PedidoInformadoAsync(api, iphoneId);
        await LiberarSinRevisarAsync(api);
        await EnLaBaseAsync(
            api, db => db.Database.ExecuteSqlAsync($"UPDATE celulares_en_venta SET precio_venta = 990000 WHERE id = {iphoneId}"));

        var ficha = await OkAsync(await RevisarAsync(api, admin, id, confirmar: true));

        Assert.Equal(
            ("pagado", (DateTimeOffset?)null, (string?)null, Precio),
            (ficha.EstadoDePago, ficha.CelularesLiberadosEn, ficha.Celulares[0].Situacion, ficha.Total));
        Assert.Equal(("reservado", (Guid?)id), await CelularEnLaBaseAsync(api, iphoneId));
        await OkAsync(await EstadoAsync(admin, id, "preparado"));
        await OkAsync(await EntregarAsync(admin, id, iphoneId));
        Assert.Equal(Precio, await EnLaBaseAsync(
            api, db => db.VentasCelular.Where(v => v.CelularId == iphoneId).Select(v => v.PrecioFinal).SingleAsync()));
    }

    [Fact]
    public async Task Confirmar_con_el_iphone_de_otro_queda_pagado_no_se_entrega_y_cancelar_lo_deja_a_devolver()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var iphoneId = await PublicarIphoneAsync(admin);
        var (ana, id) = await PedidoInformadoAsync(api, iphoneId);
        await LiberarSinRevisarAsync(api);
        var deBeto = await OtroLoPideAsync(api, iphoneId);

        var ficha = await OkAsync(await RevisarAsync(api, admin, id, confirmar: true));

        Assert.Equal(("pendiente", "pagado", "no_disponible"), (ficha.Estado, ficha.EstadoDePago, ficha.Celulares[0].Situacion));
        await ProblemaAsync(await EstadoAsync(admin, id, "preparado"), HttpStatusCode.Conflict, "celular_no_reservado");
        await ProblemaAsync(await EntregarAsync(admin, id, iphoneId), HttpStatusCode.Conflict, "celular_no_reservado");
        var mio = (await ana.GetFromJsonAsync<PedidoDto>($"{RutaPedidos}/{id}"))!;
        Assert.Equal(("pagado", "no_disponible"), (mio.EstadoDePago, mio.Celulares[0].Situacion));
        Assert.Equal(("reservado", (Guid?)deBeto), await CelularEnLaBaseAsync(api, iphoneId));

        // Cancelar el viejo no le toca el equipo a Beto, que se lo lleva.
        var cancelado = await OkAsync(await EstadoAsync(admin, id, "cancelado", "No quedó otro igual"));
        Assert.Equal(
            ("cancelado", "a_devolver", (string?)null), (cancelado.Estado, cancelado.EstadoDePago, cancelado.Celulares[0].Situacion));
        Assert.Equal(("reservado", (Guid?)deBeto), await CelularEnLaBaseAsync(api, iphoneId));
        await OkAsync(await EntregarAsync(admin, deBeto, iphoneId));
        Assert.Equal("devuelto", (await OkAsync(await admin.PostAsync($"{RutaPanel}/{id}/pago/devolucion", null))).EstadoDePago);
        Assert.Equal("vendido", (await CelularEnLaBaseAsync(api, iphoneId)).Estado);
    }

    [Fact]
    public async Task Rechazar_con_el_iphone_en_venta_lo_aparta_y_subir_otro_empieza_los_plazos_de_cero()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var iphoneId = await PublicarIphoneAsync(admin);
        var (ana, id) = await PedidoInformadoAsync(api, iphoneId);
        await LiberarSinRevisarAsync(api);

        Assert.Equal("rechazado", (await OkAsync(await RevisarAsync(api, admin, id, confirmar: false))).EstadoDePago);
        Assert.Equal(("reservado", (Guid?)id), await CelularEnLaBaseAsync(api, iphoneId));
        Assert.NotNull((await ana.GetFromJsonAsync<PedidoDto>($"{RutaPedidos}/{id}"))!.DatosParaTransferir);
        _reloj.Adelantar(1);
        Assert.Equal(HttpStatusCode.OK, (await SubirAsync(ana, id)).StatusCode);

        var pedido = await PedidoEnLaBaseAsync(api, id);
        Assert.Null(pedido.RecordatorioDeComprobanteEn);
        Assert.Null(pedido.CelularesLiberadosEn);
        Assert.Empty(pedido.CelularesSinApartar);
        _reloj.Adelantar(23);
        Assert.Equal((0, 0), (await RecordarAsync(api), await LiberarAsync(api)));
        await LiberarSinRevisarAsync(api);
        Assert.Equal(2, (await AvisosAsync(api, "comprobante_sin_revisar")).Count);
        Assert.Equal(2, (await AvisosAsync(api, "iphone_liberado")).Count);
    }

    [Fact]
    public async Task Rechazar_con_el_iphone_de_otro_no_deja_subir_otro_comprobante_y_el_pedido_vence_solo()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var iphoneId = await PublicarIphoneAsync(admin);
        var (ana, id) = await PedidoInformadoAsync(api, iphoneId);
        await LiberarSinRevisarAsync(api);
        var deBeto = await OtroLoPideAsync(api, iphoneId);

        await OkAsync(await RevisarAsync(api, admin, id, confirmar: false));

        var mio = (await ana.GetFromJsonAsync<PedidoDto>($"{RutaPedidos}/{id}"))!;
        Assert.Equal(("rechazado", "no_disponible", (DatosParaTransferirDto?)null), (mio.EstadoDePago, mio.Celulares[0].Situacion, mio.DatosParaTransferir));
        await ProblemaAsync(await SubirAsync(ana, id), HttpStatusCode.Conflict, "pago_no_admite_comprobante");
        _reloj.Adelantar(2.1);
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<VencerPedidosHandler>().HandleAsync(default));
        }

        Assert.Equal("cancelado", (await PedidoEnLaBaseAsync(api, id)).Estado);
        Assert.Equal(("reservado", (Guid?)deBeto), await CelularEnLaBaseAsync(api, iphoneId));
    }

    [Fact]
    public async Task Con_dos_iphones_aparta_el_que_queda_y_avisa_cual_falta()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var (uno, dos) = (await PublicarIphoneAsync(admin, Imeis[0]), await PublicarIphoneAsync(admin, Imeis[1]));
        var (_, id) = await PedidoInformadoAsync(api, uno, dos);
        await LiberarSinRevisarAsync(api);
        var deBeto = await OtroLoPideAsync(api, dos);

        var ficha = await OkAsync(await RevisarAsync(api, admin, id, confirmar: true));

        Assert.Equal((null, "no_disponible"), (
            ficha.Celulares.Single(c => c.CelularId == uno).Situacion, ficha.Celulares.Single(c => c.CelularId == dos).Situacion));
        Assert.Equal(("reservado", (Guid?)id), await CelularEnLaBaseAsync(api, uno));
        Assert.Equal(("reservado", (Guid?)deBeto), await CelularEnLaBaseAsync(api, dos));
        await ProblemaAsync(await EstadoAsync(admin, id, "preparado"), HttpStatusCode.Conflict, "celular_no_reservado");
        await OkAsync(await EstadoAsync(admin, id, "cancelado", "No quedó otro igual"));
        Assert.Equal(("oculto", (Guid?)null), await CelularEnLaBaseAsync(api, uno));
        Assert.Equal(("reservado", (Guid?)deBeto), await CelularEnLaBaseAsync(api, dos));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Una_corrida_a_la_vez_que_confirmar_nunca_libera_algo_confirmado(bool primeroConfirmar)
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var iphoneId = await PublicarIphoneAsync(admin);
        var (_, id) = await PedidoInformadoAsync(api, iphoneId);
        _reloj.Adelantar(24);
        Assert.Equal(1, await RecordarAsync(api));
        _reloj.Adelantar(48);

        Task<HttpResponseMessage>? confirmacion = null;
        Task<int>? corrida = null;
        await ConLaFilaBloqueadaAsync(api, "pedidos_tienda", id, async esperarBloqueadas =>
        {
            for (var turno = 1; turno <= 2; turno++)
            {
                if ((turno == 1) == primeroConfirmar)
                {
                    confirmacion = RevisarAsync(api, admin, id, confirmar: true);
                }
                else
                {
                    corrida = LiberarAsync(api);
                }

                await esperarBloqueadas(turno);
            }
        });

        await OkAsync(await confirmacion!);
        Assert.Equal(primeroConfirmar ? 0 : 1, await corrida!);
        Assert.Equal(("reservado", (Guid?)id), await CelularEnLaBaseAsync(api, iphoneId));
        Assert.Equal(primeroConfirmar ? 0 : 1, (await AvisosAsync(api, "iphone_liberado")).Count);
        Assert.Equal(0, await TrabasCruzadasAsync(api));
    }

    [Fact]
    public async Task Dos_corridas_a_la_vez_no_repiten_avisos()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        var (_, id) = await PedidoInformadoAsync(api, await PublicarIphoneAsync(admin));
        _reloj.Adelantar(24);

        foreach (var (correr, tipo) in new (Func<TestApi, Task<int>>, string)[]
        {
            (RecordarAsync, "comprobante_sin_revisar"), (LiberarAsync, "iphone_liberado"),
        })
        {
            Task<int>[] corridas = [];
            await ConLaFilaBloqueadaAsync(api, "pedidos_tienda", id, async esperarBloqueadas =>
            {
                corridas = [correr(api), correr(api)];
                await esperarBloqueadas(2);
            });
            Assert.Equal(1, (await Task.WhenAll(corridas)).Sum());
            Assert.Single(await AvisosAsync(api, tipo));
            _reloj.Adelantar(48);
        }
    }

    [Fact]
    public async Task Los_liberados_no_cuentan_para_el_tope_y_el_mismo_cliente_puede_volver_a_pedirlos()
    {
        var (api, admin) = await CrearTiendaAsync();
        using var _ = api;
        Guid[] iphones = [await PublicarIphoneAsync(admin, Imeis[0]), await PublicarIphoneAsync(admin, Imeis[1])];
        var (ana, viejo) = await PedidoInformadoAsync(api, iphones);
        await PublicarIphoneAsync(admin, Imeis[2]);
        await LiberarSinRevisarAsync(api);

        await PonerEnElCarritoAsync(ana, [], iphones);
        var nuevo = (await PedirAsync(ana, Precio * 2, iphones)).Id;

        Assert.All(iphones, id => Assert.Equal(("reservado", (Guid?)nuevo), CelularEnLaBaseAsync(api, id).Result));
        await OkAsync(await RevisarAsync(api, admin, viejo, confirmar: true));
        Assert.All(iphones, id => Assert.Equal(("reservado", (Guid?)nuevo), CelularEnLaBaseAsync(api, id).Result));
    }

    [Fact]
    public async Task Si_falla_una_tarea_del_vigilante_las_otras_corren_igual()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos, servicios: s =>
        {
            s.Replace(ServiceDescriptor.Singleton<TimeProvider>(_reloj));
            s.RemoveAll<VencerPedidosHandler>();
        });
        var admin = api.ClienteAdministrador();
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(
            "/api/v1/tienda/datos-para-transferir",
            new DatosParaTransferirRequest("punto.ios", "2850590940090418135201", "Punto iOS SRL", "Macro", null))).StatusCode);
        await PedidoInformadoAsync(api, await PublicarIphoneAsync(admin));
        _reloj.Adelantar(24);

        using var vigilante = new VigilanteDePedidosVencidos(
            api.Servicios.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new PedidosOptions()),
            NullLogger<VigilanteDePedidosVencidos>.Instance);
        await vigilante.StartAsync(default);
        for (var intento = 0; intento < 200 && (await AvisosAsync(api, "comprobante_sin_revisar")).Count == 0; intento++)
        {
            await Task.Delay(50);
        }

        await vigilante.StopAsync(default);
        Assert.Single(await AvisosAsync(api, "comprobante_sin_revisar"));
    }
}
