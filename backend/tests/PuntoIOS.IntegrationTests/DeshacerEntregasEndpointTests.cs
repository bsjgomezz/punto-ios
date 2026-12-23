using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Clientes.SeguimientoCliente;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Identidad;
using static PuntoIOS.IntegrationTests.AyudasCompras;
using static PuntoIOS.IntegrationTests.AyudasFinanzas;
using static PuntoIOS.IntegrationTests.CompraDeIphonesEndpointTests;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Deshacer una entrega o una venta cobrada: vuelve todo lo que registró, y solo eso, aunque se deshaga y se entregue varias veces.
/// </summary>
public class DeshacerEntregasEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Motivo = "Se cobró de menos";
    private const decimal Iphone = 850_000m;
    private static readonly string Hoy = RangoDelReporte.DiaDe(DateTimeOffset.UtcNow).ToString("yyyy-MM-dd");

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    private static Task<HttpResponseMessage> DeshacerAsync(
        HttpClient http, string que, Guid id, string? motivo = Motivo, DateTimeOffset? visto = null, Guid? operacion = null) =>
        http.PostAsJsonAsync(
            que switch
            {
                "reparacion" => $"/api/v1/reparaciones/{id}/entrega/deshacer",
                "pedido" => $"/api/v1/pedidos/{id}/entrega/deshacer",
                _ => $"/api/v1/celulares/{id}/venta/deshacer",
            },
            new DeshacerRequest(motivo, visto, operacion));

    private static async Task<T> OkAsync<T>(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<ResumenFinancieroDto> ResumenDeHoyAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<ResumenFinancieroDto>($"{Ruta}/resumen?desde={Hoy}&hasta={Hoy}"))!;

    /// <summary>Saldos de efectivo y banco, y lo vendido y ganado según "Cuánto quedó".</summary>
    private static async Task<(decimal Efectivo, decimal Banco, decimal Ventas, decimal Ganancia)> CuentasAsync(HttpClient admin)
    {
        var resumen = await ResumenDeHoyAsync(admin);
        decimal Saldo(string codigo) => resumen.Cuentas.Single(c => c.Codigo == codigo).SaldoActual;
        return (Saldo("efectivo"), Saldo("banco"), resumen.Ventas.Total, resumen.GananciaNeta);
    }

    private static async Task<(int Stock, int Reservado)> FundaAsync(TestApi api, Guid id) =>
        (await CompraDeIphonesEndpointTests.StockAsync(api, id), await StockReservadoAsync(api, id));

    // ---- Pedido web

    /// <summary>Un pedido de Ana con un iPhone y una funda ($ 875.000).</summary>
    private static async Task<(HttpClient Ana, Guid Pedido, Guid Iphone, Guid Funda)> PedidoMixtoAsync(TestApi api, HttpClient admin)
    {
        var iphone = await PublicarIphoneAsync(admin, costoDeCompra: "500000", gastoDeArreglo: null);
        var funda = await PublicarFundaAsync(admin, costo: 9_000m);
        var ana = await CompradorAsync(api, "uid-ana");
        await PonerEnElCarritoAsync(ana, [funda], iphone);
        return (ana, (await PedidoAsync(await PedirAsync(ana, Iphone + 25_000m, [iphone]))).Id, iphone, funda);
    }

    [Fact]
    public async Task Un_pedido_deshecho_y_vuelto_a_entregar_varias_veces_deja_las_cuentas_exactas()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (ana, id, iphone, funda) = await PedidoMixtoAsync(api, admin);
        await ContarAsync(admin, 1_000m, 0m);

        // Se cobra otro monto que el total, con otro medio cada vez.
        foreach (var (cobrado, metodo) in new[] { (800_000m, "efectivo"), (875_000m, "transferencia_bancaria"), (900_000m, "efectivo") })
        {
            var entregado = await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, id, cobrado, metodo, (iphone, "30_dias")));
            Assert.Equal((4, 0), await FundaAsync(api, funda));

            var pedido = await OkAsync<PedidoPanelDto>(await DeshacerAsync(admin, "pedido", id, visto: entregado.EntregadoEn));

            Assert.Equal(("preparado", "sin_pagar", null, null), (pedido.Estado, pedido.EstadoDePago, pedido.MedioDePago, pedido.EntregadoEn));
            Assert.Equal(("reservado", (Guid?)id), await CelularEnLaBaseAsync(api, iphone));
            Assert.Equal((5, 1), await FundaAsync(api, funda));
            Assert.Equal((1_000m, 0m, 0m, 0m), await CuentasAsync(admin));
        }

        // Ninguna venta vigente, así que ninguna garantía; y el vencimiento no lo toca, por más tiempo que pase.
        Assert.Equal((3, 0), await EnLaBaseAsync(api, async db =>
            (await db.VentasCelular.CountAsync(), await db.VentasCelular.CountAsync(v => v.AnuladaEn == null))));
        Assert.Null((await admin.GetFromJsonAsync<CelularDto>($"{RutaCelulares}/{iphone}"))!.Venta);
        Assert.Equal(0, await VencerAsync(api, horas: 24 * 60));
        Assert.Equal("preparado", (await ana.GetFromJsonAsync<PedidoDto>($"/api/v1/mi-cuenta/pedidos/{id}"))!.Estado);

        // La última vale, y es lo único que cuenta: 875.000 cobrados − 509.000 de costo.
        await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, id, 875_000m, "efectivo", (iphone, "60_dias")));
        Assert.Equal((876_000m, 0m, 875_000m, 366_000m), await CuentasAsync(admin));
        Assert.Equal(876_000m, (await EfectivoAsync(admin)).TieneQueHaber);
        Assert.Equal((4, 0), await FundaAsync(api, funda));
        Assert.Equal("60_dias", (await admin.GetFromJsonAsync<CelularDto>($"{RutaCelulares}/{iphone}"))!.Venta!.Garantia);

        // Nada se editó ni se borró: cuatro cobros y sus tres vueltas, cada una en su cuenta.
        var libro = (await MovimientosAsync(api)).Where(m => m.Movimiento.Origen == "pedido_web").ToList();
        Assert.Equal((4, 3), (libro.Count(m => m.Movimiento.Tipo == "ingreso"), libro.Count(m => m.Movimiento.Tipo == "egreso")));
        Assert.All(
            libro.GroupBy(m => m.Movimiento.OrigenId).Where(g => g.Count() == 2),
            g => Assert.Equal((1, 1), (g.Select(m => m.Cuenta).Distinct().Count(), g.Select(m => m.Movimiento.Monto).Distinct().Count())));
    }

    [Fact]
    public async Task Una_transferencia_confirmada_antes_sigue_confirmada_y_despues_se_puede_cancelar()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (_, id, iphone, funda) = await PedidoMixtoAsync(api, admin);
        await OkAsync<PedidoPanelDto>(await admin.PostAsJsonAsync($"/api/v1/pedidos/{id}/pago/registrar", new RegistrarPagoRequest("transferencia")));
        await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, id, 875_000m, "transferencia_bancaria", (iphone, "30_dias")));

        var pedido = await OkAsync<PedidoPanelDto>(await DeshacerAsync(admin, "pedido", id));

        Assert.Equal(("preparado", "pagado", "transferencia"), (pedido.Estado, pedido.EstadoDePago, pedido.MedioDePago));
        Assert.NotNull(pedido.PagadoEn);
        Assert.Equal((0m, 0m, 0m, 0m), await CuentasAsync(admin));

        // Cancelar suelta lo que se había vuelto a apartar, una sola vez, y queda la plata por devolver.
        var cancelado = await OkAsync<PedidoPanelDto>(await admin.PostAsJsonAsync(
            $"/api/v1/pedidos/{id}/estado", new CambiarEstadoPedidoRequest("cancelado", "Se arrepintió")));
        Assert.Equal(("cancelado", "a_devolver"), (cancelado.Estado, cancelado.EstadoDePago));
        Assert.Equal((5, 0), await FundaAsync(api, funda));
        Assert.Equal(("oculto", (Guid?)null), await CelularEnLaBaseAsync(api, iphone));
        Assert.True((await admin.GetFromJsonAsync<CelularDto>($"{RutaCelulares}/{iphone}"))!.VentaCaida);
    }

    [Fact]
    public async Task Varias_a_la_vez_o_el_mismo_envio_repetido_devuelven_la_plata_una_sola_vez()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (_, id, iphone, funda) = await PedidoMixtoAsync(api, admin);
        await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, id, 875_000m, "efectivo", (iphone, "30_dias")));

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => DeshacerAsync(admin, "pedido", id)));
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var otra in respuestas.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            await ProblemaAsync(otra, HttpStatusCode.Conflict, "no_esta_entregado");
        }

        Assert.Equal(((5, 1), 0m), (await FundaAsync(api, funda), (await CuentasAsync(admin)).Efectivo));

        // Se entrega y se deshace con id; se entrega de nuevo, y el reintento viejo no toca la entrega nueva.
        await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, id, 875_000m, "efectivo", (iphone, "30_dias")));
        var operacion = Guid.NewGuid();
        await OkAsync<PedidoPanelDto>(await DeshacerAsync(admin, "pedido", id, operacion: operacion));
        await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, id, 875_000m, "efectivo", (iphone, "30_dias")));
        Assert.Equal("entregado", (await OkAsync<PedidoPanelDto>(await DeshacerAsync(admin, "pedido", id, operacion: operacion))).Estado);
        Assert.Equal(875_000m, (await CuentasAsync(admin)).Efectivo);

        // Una pantalla que muestra la entrega anterior tampoco.
        await ProblemaAsync(
            await DeshacerAsync(admin, "pedido", id, visto: DateTimeOffset.UtcNow.AddHours(-1)), HttpStatusCode.Conflict, "entrega_cambio");
        Assert.Equal(0, await TrabasCruzadasAsync(api));
    }

    [Theory]
    [InlineData("recomprado", "celular_recomprado")]
    [InlineData("recomprado_y_vendido", "celular_recomprado")]
    [InlineData("no_vendido", "celular_no_vendido")]
    [InlineData("stock", "stock_maximo")]
    public async Task Si_ya_no_se_puede_no_cambia_nada(string caso, string codigo)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (_, id, iphone, funda) = await PedidoMixtoAsync(api, admin);
        await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, id, 875_000m, "efectivo", (iphone, "30_dias")));
        switch (caso)
        {
            case "recomprado":
                await PublicarIphoneAsync(admin);
                break;
            case "recomprado_y_vendido":
                await VenderCelularAsync(api, admin, await PublicarIphoneAsync(admin), Iphone, "efectivo");
                break;
            case "no_vendido":
                await EnLaBaseAsync(api, db => db.Database.ExecuteSqlAsync(
                    $"UPDATE celulares_en_venta SET estado = 'oculto' WHERE id = {iphone}"));
                break;
            default:
                await EnLaBaseAsync(api, db => db.Database.ExecuteSqlAsync(
                    $"UPDATE variantes_producto SET stock_actual = 999999 WHERE id = {funda}"));
                break;
        }

        var antes = await FotoDeLaBaseAsync(api);
        var problema = await ProblemaAsync(await DeshacerAsync(admin, "pedido", id, operacion: Guid.NewGuid()), HttpStatusCode.Conflict, codigo);

        Assert.Equal(antes, await FotoDeLaBaseAsync(api));
        if (caso != "stock")
        {
            Assert.Equal(iphone, problema.GetProperty("celulares")[0].GetProperty("celularId").GetGuid());
        }
    }

    /// <summary>Deshacer y cargar el mismo IMEI a la vez: gana el primero, y el equipo nunca queda dos veces en stock.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Deshacer_y_recargar_el_equipo_a_la_vez_no_lo_deja_dos_veces(bool primeroDeshacer)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await PublicarIphoneAsync(admin);
        await VenderCelularAsync(api, admin, iphone, Iphone, "efectivo");
        Task<HttpResponseMessage> Cargar() => admin.PostAsJsonAsync(
            RutaCelulares, new CrearCelularRequest("Apple", "iPhone 13", "128 GB", null, "bueno", 80, Imeis[0]));

        Task<HttpResponseMessage>[] pedidos = primeroDeshacer
            ? [DeshacerAsync(admin, "venta", iphone), Cargar()]
            : [Cargar(), DeshacerAsync(admin, "venta", iphone)];
        var respuestas = await Task.WhenAll(pedidos);

        Assert.Single(respuestas, r => r.IsSuccessStatusCode);
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(1, await EnLaBaseAsync(api, db => db.CelularesEnVenta.CountAsync(c => c.Estado != "vendido")));
    }

    // ---- Reparación

    [Fact]
    public async Task Una_reparacion_vuelve_a_lista_para_retirar_sin_garantia_y_se_entrega_con_el_monto_correcto()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var orden = await AyudasOrdenes.OrdenAsync(admin, "pin", "1234");
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "listo_para_retirar");
        var codigo = (await (await admin.PostAsync($"/api/v1/clientes/{orden.Cliente.Id}/seguimiento", null))
            .Content.ReadFromJsonAsync<CodigoSeguimientoDto>())!.Codigo;

        foreach (var (monto, metodo) in new[] { (800m, "efectivo"), (80_000m, "tarjeta_debito") })
        {
            var entregada = await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.EntregarAsync(admin, orden.Id, "60_dias", monto, metodo));
            Assert.Null(entregada.DesbloqueoTipo);

            var deshecha = await OkAsync<OrdenReparacionDto>(await DeshacerAsync(admin, "reparacion", orden.Id, visto: entregada.EntregadoEn));

            Assert.Equal(("listo_para_retirar", false), (deshecha.Estado, deshecha.PlazoVencido));
            Assert.Equal((null, null, null), (deshecha.GarantiaCodigo, deshecha.GarantiaDias, deshecha.GarantiaVenceEn));
            Assert.Equal((null, null, null, null), (deshecha.MontoCobrado, deshecha.MetodoPago, deshecha.EntregadoEn, deshecha.DesbloqueoTipo));
            Assert.Equal((0m, 0m, 0m, 0m), await CuentasAsync(admin));
        }

        // El cliente ve el estado real y ninguna garantía.
        var portal = await api.Cliente().PostAsJsonAsync("/api/v1/portal/consulta", new { codigo });
        Assert.Equal(HttpStatusCode.OK, portal.StatusCode);
        var texto = await portal.Content.ReadAsStringAsync();
        Assert.Contains("listo_para_retirar", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("60_dias", texto, StringComparison.Ordinal);

        await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.EntregarAsync(admin, orden.Id, "30_dias", 8_000m));
        Assert.Equal((8_000m, 0m, 8_000m, 8_000m), await CuentasAsync(admin));
        Assert.Equal(5, (await MovimientosAsync(api)).Count);
        Assert.Equal(0, await EnLaBaseAsync(api, db => db.MovimientosStock.CountAsync())); // los repuestos no se tocan
    }

    [Fact]
    public async Task Los_repuestos_usados_siguen_usados_y_su_costo_se_cuenta_una_vez()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (_, variante) = await ProductoConVarianteAsync(admin, "Batería iPhone 13", "repuesto", 5);
        var id = (await AyudasOrdenes.OrdenAsync(admin)).Id;
        await AyudasOrdenes.IniciarDiagnosticoAsync(admin, id);
        Assert.True((await admin.PostAsJsonAsync(
            $"{AyudasOrdenes.Ruta}/{id}/presupuestos",
            new CrearVersionPresupuestoRequest([new("Batería", "repuesto", 20_000m, VarianteId: variante, Cantidad: 2)], true))).IsSuccessStatusCode);
        await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.ResponderAsync(admin, id, true));
        await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.TerminarAsync(admin, id));
        var usado = await FundaAsync(api, variante);
        Assert.Equal((3, 0), usado);

        for (var vuelta = 0; vuelta < 2; vuelta++)
        {
            await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.EntregarAsync(admin, id, "30_dias", 20_000m));
            await OkAsync<OrdenReparacionDto>(await DeshacerAsync(admin, "reparacion", id));
            Assert.Equal(usado, await FundaAsync(api, variante));
        }

        await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.EntregarAsync(admin, id, "30_dias", 20_000m));
        var resumen = await ResumenDeHoyAsync(admin);
        Assert.Equal((20_000m, 1), (resumen.Ventas.Reparaciones, await EnLaBaseAsync(
            api, db => db.MovimientosStock.CountAsync(m => m.Tipo == "consumo_reparacion"))));
    }

    [Theory]
    [InlineData("no_realizada", null)]
    [InlineData("no_realizada", 1_500)]
    [InlineData("rechazada", 1_500)]
    public async Task Una_devolucion_sin_reparar_vuelve_a_serlo(string caso, int? cobro)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var id = (await AyudasOrdenes.OrdenAsync(admin)).Id;
        if (caso == "rechazada")
        {
            await AyudasOrdenes.LlevarAsync(admin, id, "esperando_aprobacion");
            await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.ResponderAsync(admin, id, false));
        }
        else
        {
            await AyudasOrdenes.LlevarAsync(admin, id, "devolucion_sin_reparar");
        }

        await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.EntregarAsync(admin, id, null, cobro, cobro is null ? null : "efectivo"));

        Assert.Equal("devolucion_sin_reparar", (await OkAsync<OrdenReparacionDto>(await DeshacerAsync(admin, "reparacion", id))).Estado);
        Assert.Equal(0m, (await CuentasAsync(admin)).Efectivo);
        Assert.Equal(cobro is null ? 0 : 2, (await MovimientosAsync(api)).Count);
    }

    // ---- Celular desde la ficha

    [Fact]
    public async Task Una_venta_directa_vuelve_a_quedar_para_publicar_y_no_toca_lo_pagado_por_equipos()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var id = await PublicarIphoneAsync(admin, costoDeCompra: null, gastoDeArreglo: null);
        await OkAsync<CostosCelularDto>(await admin.PutAsJsonAsync(
            $"{RutaCelulares}/{id}/costo", new CambiarCostoCompraRequest(500_000m, "efectivo")));

        // El que se recibió en parte de pago: entró por canje, con una diferencia.
        var usado = await PublicarIphoneAsync(admin, Imeis[1], costoDeCompra: null, gastoDeArreglo: null);
        await OkAsync<CostosCelularDto>(await admin.PutAsJsonAsync(
            $"{RutaCelulares}/{usado}/costo", new CambiarCostoCompraRequest(300_000m, "transferencia", 40_000m)));
        await VenderCelularAsync(api, admin, id, 840_000m, "efectivo");
        Assert.Equal((340_000m, -40_000m, 840_000m, 340_000m), await CuentasAsync(admin));

        var ficha = await OkAsync<CelularDto>(await DeshacerAsync(admin, "venta", id));

        Assert.Equal(("oculto", true, true), (ficha.Estado, ficha.VentaCaida, ficha.Venta is null));
        Assert.Equal((500_000m, "efectivo"), (ficha.Costos!.CostoCompra, ficha.Costos.PagoCompra!.FormaDePago));
        Assert.Equal((-500_000m, -40_000m, 0m, 0m), await CuentasAsync(admin));
        Assert.Equal(540_000m, (await ResumenDeHoyAsync(admin)).PusisteEnEquipos);
        Assert.Equal("disponible", (await CelularEnLaBaseAsync(api, usado)).Estado);

        // Se publica y se vende bien.
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync(
            $"{RutaCelulares}/{id}/estado", new CambiarEstadoCelularRequest("disponible"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(
            $"{RutaCelulares}/{id}/venta", new VenderCelularRequest(null, Iphone, "efectivo", "30_dias"))).StatusCode);
        Assert.Equal((350_000m, -40_000m, Iphone, 350_000m), await CuentasAsync(admin));
    }

    [Fact]
    public async Task Con_sena_la_plata_de_la_reserva_no_se_mueve_y_se_vuelve_a_vender_descontandola()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var id = await PublicarIphoneAsync(admin, costoDeCompra: null);
        await ReservarAsync(admin, id, 100_000m, "tarjeta_debito");
        Task<HttpResponseMessage> Vender() => admin.PostAsJsonAsync(
            $"{RutaCelulares}/{id}/venta", new VenderCelularRequest(null, null, "efectivo", "30_dias"));

        for (var vuelta = 0; vuelta < 2; vuelta++)
        {
            Assert.Equal(HttpStatusCode.Created, (await Vender()).StatusCode);
            Assert.Equal((750_000m, 100_000m, Iphone), await CuentasAsync(admin) is var c ? (c.Efectivo, c.Banco, c.Ventas) : default);

            var ficha = await OkAsync<CelularDto>(await DeshacerAsync(admin, "venta", id));

            Assert.Equal(("reservado", "activa", "pendiente"), (ficha.Estado, ficha.ReservaActiva!.Estado, ficha.ReservaActiva.DestinoSena));
            Assert.True(ficha.ReservaActiva.VenceEn > DateTimeOffset.UtcNow.AddHours(23));
            Assert.Equal((0m, 100_000m, 0m, 0m), await CuentasAsync(admin));
        }

        // O se cancela: queda para volver a publicar y la seña se decide como siempre, una vez.
        var cancelada = await OkAsync<CelularDto>(await admin.PostAsJsonAsync(
            $"{RutaCelulares}/{id}/reserva/cancelar", new CancelarReservaRequest("Se arrepintió")));
        Assert.Equal(("oculto", true, "por_decidir"), (cancelada.Estado, cancelada.VentaCaida, cancelada.Reservas[0].DestinoSena));
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync(
            $"{RutaCelulares}/reservas/{cancelada.Reservas[0].Id}/sena", new DecidirSenaRequest("devuelta"))).StatusCode);
        Assert.Equal((0m, 0m, 0m, 0m), await CuentasAsync(admin));
    }

    [Fact]
    public async Task Una_venta_de_pedido_o_de_mostrador_se_deshace_desde_ahi_y_un_equipo_que_volvio_no_se_toca()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (_, pedido, delPedido, _) = await PedidoMixtoAsync(api, admin);
        await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, pedido, 875_000m, "efectivo", (delPedido, "30_dias")));
        Assert.Equal(pedido, (await ProblemaAsync(
            await DeshacerAsync(admin, "venta", delPedido), HttpStatusCode.Conflict, "venta_de_pedido")).GetProperty("pedidoId").GetGuid());

        var delMostrador = await PublicarIphoneAsync(admin, Imeis[1]);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(
            "/api/v1/mostrador/ventas",
            new RegistrarVentaRequest(null, "efectivo", Celulares: [new CelularDeVentaRequest(delMostrador, null, "30_dias")]))).StatusCode);
        await ProblemaAsync(await DeshacerAsync(admin, "venta", delMostrador), HttpStatusCode.Conflict, "venta_de_mostrador");

        var vendido = await PublicarIphoneAsync(admin, Imeis[2]);
        await ProblemaAsync(await DeshacerAsync(admin, "venta", vendido), HttpStatusCode.Conflict, "sin_venta");
        await VenderCelularAsync(api, admin, vendido, Iphone, "efectivo");
        await PublicarIphoneAsync(admin, Imeis[2]);
        var antes = await FotoDeLaBaseAsync(api);
        await ProblemaAsync(await DeshacerAsync(admin, "venta", vendido), HttpStatusCode.Conflict, "celular_recomprado");
        Assert.Equal(antes, await FotoDeLaBaseAsync(api));
    }

    // ---- Común

    [Fact]
    public async Task Solo_el_Administrador_puede_queda_registrado_y_les_avisa_a_los_otros()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "entregado");
        foreach (var rol in new[] { RolesDeSistema.Admin2Id, RolesDeSistema.GestionId, RolesDeSistema.RecepcionVentasId, RolesDeSistema.TecnicoId })
        {
            var http = api.Cliente(await api.RegistrarUsuarioAsync($"{rol:N}@x.com", rol));
            foreach (var que in new[] { "reparacion", "pedido", "venta" })
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await DeshacerAsync(http, que, orden.Id)).StatusCode);
            }
        }

        var socio = api.Cliente(await api.RegistrarUsuarioAsync("socio@x.com", RolesDeSistema.AdministradorId));
        await api.RegistrarUsuarioAsync("exsocio@x.com", RolesDeSistema.AdministradorId, activo: false);
        foreach (var que in new[] { "reparacion", "pedido", "venta" })
        {
            await ProblemaAsync(await DeshacerAsync(admin, que, orden.Id, " "), HttpStatusCode.BadRequest, "motivo_requerido");
            await ProblemaAsync(await DeshacerAsync(admin, que, orden.Id, "abcd"), HttpStatusCode.BadRequest, "motivo_invalido");
            await ProblemaAsync(await DeshacerAsync(admin, que, orden.Id, new string('x', 301)), HttpStatusCode.BadRequest, "motivo_invalido");
            Assert.Equal(HttpStatusCode.NotFound, (await DeshacerAsync(admin, que, Guid.NewGuid())).StatusCode);
        }

        Assert.Equal(0, await EnLaBaseAsync(api, db => db.Notificaciones.CountAsync(n => n.Tipo == "entrega_deshecha")));
        await OkAsync<OrdenReparacionDto>(await DeshacerAsync(admin, "reparacion", orden.Id));

        var aviso = await EnLaBaseAsync(api, db => db.Notificaciones.AsNoTracking().SingleAsync(n => n.Tipo == "entrega_deshecha"));
        Assert.Contains(Motivo, aviso.Texto, StringComparison.Ordinal);
        Assert.Equal($"/reparaciones/{orden.Id}", aviso.Enlace);
        Assert.Equal(
            await EnLaBaseAsync(api, db => db.Usuarios.Where(u => u.Email == "socio@x.com").Select(u => u.Id).SingleAsync()), aviso.UsuarioId);
        Assert.Contains("entrega_deshecha", await socio.GetStringAsync("/api/v1/notificaciones"), StringComparison.Ordinal);

        var historial = await admin.GetFromJsonAsync<JsonElement>($"/api/v1/reparaciones/{orden.Id}/historial");
        var registro = historial.GetProperty("items").EnumerateArray().Single(r => r.GetProperty("accion").GetString() == "entrega_deshecha");
        Assert.Equal(
            ["entregado>listo_para_retirar", $">{Motivo}", ">8000.00"],
            registro.GetProperty("cambios").EnumerateArray()
                .Select(c => $"{c.GetProperty("anterior").GetString()}>{c.GetProperty("nuevo").GetString()}"));
    }

    /// <summary>El comentario de la compra deja de verse solo y vuelve si se entrega de nuevo.</summary>
    [Fact]
    public async Task El_comentario_se_ve_solo_mientras_esta_entregado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (ana, id, iphone, _) = await PedidoMixtoAsync(api, admin);
        await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, id, 875_000m, "efectivo", (iphone, "30_dias")));
        var comentario = await ana.PostAsJsonAsync(
            "/api/v1/mi-cuenta/comentarios", new ComentarRequest("pedido", id.ToString(), 5, "Excelente atención, muy rápido todo."));
        Assert.True(comentario.IsSuccessStatusCode, await comentario.Content.ReadAsStringAsync());
        async Task<bool> SeVeAsync() =>
            (await api.Cliente().GetStringAsync("/api/v1/publico/comentarios")).Contains("Excelente", StringComparison.Ordinal);
        Assert.True(await SeVeAsync());

        await OkAsync<PedidoPanelDto>(await DeshacerAsync(admin, "pedido", id));
        Assert.False(await SeVeAsync());

        await OkAsync<PedidoPanelDto>(await EntregarAsync(admin, id, 875_000m, "efectivo", (iphone, "30_dias")));
        Assert.True(await SeVeAsync());
    }
}
