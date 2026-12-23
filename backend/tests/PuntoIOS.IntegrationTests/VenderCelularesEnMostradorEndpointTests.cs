using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Finanzas.Ventas;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Vender: accesorios y celulares en una misma venta de mostrador, contra PostgreSQL real. Un solo ingreso y cada importe
/// contado una vez; todo o nada; al anular, el celular queda para volver a publicar y su venta anulada no cuenta en ningún
/// lado, tampoco cuando se vuelve a vender; y dos operaciones a la vez sobre el mismo celular nunca pasan las dos.
/// </summary>
public class VenderCelularesEnMostradorEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/mostrador";
    private const string Celulares = AyudasFinanzas.RutaCelulares;
    private const string Nombre = "iPhone 13 128 GB Azul";

    /// <summary>Costo de compra + gasto de <see cref="CompraDeIphonesEndpointTests.PublicarIphoneAsync"/> (se vende a 850.000).</summary>
    private const decimal CostoIphone = 613_579.37m + 24_681.53m;

    private static readonly string[] Imeis = CompraDeIphonesEndpointTests.Imeis;

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, CompraDeIphonesEndpointTests.LimitesAltos);

    private static Task<HttpResponseMessage> CobrarAsync(
        HttpClient http, (Guid VarianteId, int Cantidad)[] accesorios, params CelularDeVentaRequest[] celulares) =>
        http.PostAsJsonAsync(
            $"{Ruta}/ventas",
            new RegistrarVentaRequest(
                accesorios.Length == 0 ? null : accesorios.Select(a => new ItemDeVentaRequest(a.VarianteId, a.Cantidad)).ToList(),
                "efectivo",
                Celulares: [.. celulares]));

    private static CelularDeVentaRequest Con(Guid celularId, decimal? precio = null, string? garantia = "30_dias") =>
        new(celularId, precio, garantia);

    private static async Task<VentaDeMostradorDto> VentaAsync(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<VentaDeMostradorDto>())!;
    }

    private static Task<JsonElement> ProblemaAsync(HttpResponseMessage respuesta, HttpStatusCode estado, string codigo) =>
        CompraDeIphonesEndpointTests.ProblemaAsync(respuesta, estado, codigo);

    private static async Task<List<Guid>> CelularesDelProblemaAsync(HttpResponseMessage respuesta, string codigo) =>
        (await ProblemaAsync(respuesta, HttpStatusCode.Conflict, codigo)).GetProperty("celulares").EnumerateArray()
            .Select(c => c.GetProperty("celularId").GetGuid()).ToList();

    private static Task<HttpResponseMessage> AnularAsync(HttpClient http, Guid ventaId) => AyudasFinanzas.AnularMostradorAsync(http, ventaId);

    private static async Task<CelularDto> FichaAsync(HttpClient http, Guid id) =>
        (await http.GetFromJsonAsync<CelularDto>($"{Celulares}/{id}"))!;

    private static async Task PublicarAsync(HttpClient http, Guid id) =>
        Assert.Equal(
            HttpStatusCode.OK,
            (await http.PostAsJsonAsync($"{Celulares}/{id}/estado", new CambiarEstadoCelularRequest("disponible"))).StatusCode);

    private static async Task<PagedResult<VentaResumenDto>> VentasDeCelularesAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<PagedResult<VentaResumenDto>>($"{Celulares}/ventas"))!;

    private static async Task<List<Guid>> PendientesAsync(HttpClient http, string pendiente) =>
        (await http.GetFromJsonAsync<PagedResult<CelularResumenDto>>($"{Celulares}?pendiente={pendiente}"))!.Items.Select(c => c.Id).ToList();

    private static async Task<Dictionary<string, int>> PanelAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<JsonElement>("/api/v1/panel/pendientes")).GetProperty("pendientes").EnumerateArray()
            .ToDictionary(p => p.GetProperty("codigo").GetString()!, p => p.GetProperty("cantidad").GetInt32());

    private static string Dia(int desdeHoy = 0) =>
        ErroresDeMostrador.Hoy(DateTimeOffset.UtcNow).AddDays(desdeHoy).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>De ayer a mañana de Argentina: no depende de cruzar la medianoche.</summary>
    private static string Rango => $"desde={Dia(-1)}&hasta={Dia(1)}";

    private static async Task<ResumenFinancieroDto> ResumenAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<ResumenFinancieroDto>($"{AyudasFinanzas.Ruta}/resumen?{Rango}"))!;

    private static async Task<VentasDelPeriodoDto> PeriodoAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<VentasDelPeriodoDto>($"{AyudasFinanzas.Ruta}/ventas?{Rango}"))!;

    private static async Task<VentasDelDiaDto> DelDiaAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<VentasDelDiaDto>($"{AyudasFinanzas.Ruta}/ventas/dia?fecha={Dia()}"))!;

    [Fact]
    public async Task Un_celular_y_una_funda_son_una_sola_venta_y_un_solo_ingreso()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin, costo: 9_000m);
        var cliente = await AyudasFinanzas.ClienteAsync(admin);

        var respuesta = await admin.PostAsJsonAsync(
            $"{Ruta}/ventas",
            new RegistrarVentaRequest([new ItemDeVentaRequest(funda, 2)], "efectivo", cliente, null, [Con(iphone, 870_000m)]));

        var venta = await VentaAsync(respuesta);
        Assert.Equal((920_000m, 3, "Ana Pérez"), (venta.Total, venta.Unidades, venta.Cliente));
        Assert.Equal((funda, 2), (Assert.Single(venta.Items).VarianteId, venta.Items[0].Cantidad));
        var vendido = Assert.Single(venta.Celulares);
        Assert.Equal(
            (iphone, Nombre, 870_000m, "30_dias", OpcionesDeGarantia.VenceEn(30, DateTimeOffset.UtcNow)),
            (vendido.CelularId, vendido.Nombre, vendido.Precio, vendido.Garantia, vendido.GarantiaVenceEn));

        // El libro: un solo movimiento, el de la venta de mostrador, por el total.
        var (ingreso, cuenta) = Assert.Single(await AyudasFinanzas.MovimientosAsync(api));
        Assert.Equal(
            (OrigenesDeMovimientoDeDinero.Mostrador, venta.Id, TiposDeMovimientoDeDinero.Ingreso, 920_000m, "efectivo"),
            (ingreso.Origen, ingreso.OrigenId, ingreso.Tipo, ingreso.Monto, cuenta));

        // El stock y el celular, con su venta y su ganancia.
        Assert.Equal(3, await CompraDeIphonesEndpointTests.StockAsync(api, funda));
        var ficha = await FichaAsync(admin, iphone);
        Assert.Equal("vendido", ficha.Estado);
        Assert.Equal(
            ((Guid?)venta.Id, 870_000m, (Guid?)cliente, (decimal?)CostoIphone, (decimal?)(870_000m - CostoIphone)),
            (ficha.Venta!.VentaMostradorId, ficha.Venta.PrecioFinal, ficha.Venta.Cliente?.Id, ficha.Venta.CostoTotal, ficha.Venta.Ganancia));
        var fila = Assert.Single((await VentasDeCelularesAsync(admin)).Items);
        Assert.Equal((iphone, (Guid?)venta.Id), (fila.CelularId, fila.VentaMostradorId));

        // Cada importe se cuenta una vez, dentro del mostrador, con el costo de los dos.
        var resumen = await ResumenAsync(admin);
        Assert.Equal(new MontosPorFuenteDto(0m, 0m, 920_000m, 0m, 920_000m), resumen.Ventas);
        Assert.Equal(new MontosPorFuenteDto(0m, 0m, 18_000m + CostoIphone, 0m, 18_000m + CostoIphone), resumen.CostoDeLoVendido);
        Assert.Empty(resumen.Advertencias);
        var periodo = await PeriodoAsync(admin);
        Assert.Equal(
            (920_000m, 18_000m + CostoIphone, 902_000m - CostoIphone, 1, 0),
            (periodo.Vendido, periodo.Costo, periodo.Ganancia, periodo.Cantidad, periodo.SinCosto.Cantidad));
        var delDia = Assert.Single((await DelDiaAsync(admin)).Ventas);
        Assert.Equal(
            (venta.Id, "mostrador", (string?)venta.Numero, $"{Nombre}, Funda MagSafe × 2", false),
            (delDia.Id, delDia.Fuente, delDia.Numero, delDia.Descripcion, delDia.CostoFaltante));

        // Lista y ficha de la venta dicen lo mismo; la lista suma el total una vez.
        var listado = (await admin.GetFromJsonAsync<ListadoDeVentasDto>($"{Ruta}/ventas"))!;
        Assert.Equal((1, 920_000m), (listado.Resumen.Ventas, listado.Resumen.Total));
        Assert.Equal(vendido, Assert.Single(Assert.Single(listado.Ventas.Items).Celulares));
        Assert.Equal(vendido, Assert.Single((await admin.GetFromJsonAsync<VentaDeMostradorDto>($"{Ruta}/ventas/{venta.Id}"))!.Celulares));

        // Auditoría del celular, sin costos.
        var auditado = await AyudasCompras.EnLaBaseAsync(api, db => db.Auditoria.AsNoTracking()
            .SingleAsync(a => a.EntidadId == iphone && a.Accion == AccionesAuditadas.Vendido));
        Assert.Equal(
            ["venta", "venta_mostrador", "cliente", "precio_final", "garantia", "estado"], auditado.Cambios.Select(c => c.Campo));
    }

    [Fact]
    public async Task Ninguna_respuesta_del_mostrador_lleva_imei_ni_costos()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var otro = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[1]);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin, costo: 9_123m);
        var textos = new List<string>
        {
            await admin.GetStringAsync($"{Ruta}/celulares"),
            await admin.GetStringAsync($"{Ruta}/productos?page=1"),
            await admin.GetStringAsync($"{Ruta}/productos?q=funda"),
        };

        var alta = await CobrarAsync(admin, [(funda, 1)], Con(iphone));
        var venta = await VentaAsync(alta);
        textos.Add(await alta.Content.ReadAsStringAsync());
        textos.Add(await (await CobrarAsync(admin, [], Con(iphone), Con(otro))).Content.ReadAsStringAsync());
        textos.Add(await admin.GetStringAsync($"{Ruta}/ventas"));
        textos.Add(await admin.GetStringAsync($"{Ruta}/ventas/{venta.Id}"));
        textos.Add(await (await AnularAsync(admin, venta.Id)).Content.ReadAsStringAsync());

        Assert.All(textos, texto =>
        {
            Assert.DoesNotContain("costo", texto, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("ganancia", texto, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("imei", texto, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Imeis[0], texto, StringComparison.Ordinal);
            Assert.DoesNotContain(Imeis[0][^4..], texto, StringComparison.Ordinal);
            Assert.DoesNotContain("613579", texto, StringComparison.Ordinal);
            Assert.DoesNotContain("9123", texto, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Las_validaciones_no_guardan_nada()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);

        const HttpStatusCode Malo = HttpStatusCode.BadRequest;
        await ProblemaAsync(await CobrarAsync(admin, []), Malo, "items_invalidos");
        await ProblemaAsync(await CobrarAsync(admin, [], Con(Guid.Empty)), Malo, "celular_obligatorio");
        await ProblemaAsync(await CobrarAsync(admin, [], Con(iphone, garantia: null)), Malo, "garantia_invalida");
        await ProblemaAsync(await CobrarAsync(admin, [], Con(iphone, garantia: "eterna")), Malo, "garantia_invalida");
        await ProblemaAsync(await CobrarAsync(admin, [], Con(iphone, 0m)), Malo, "precio_invalido");
        await ProblemaAsync(await CobrarAsync(admin, [], Con(iphone, 1.001m)), Malo, "precio_invalido");
        await ProblemaAsync(await CobrarAsync(admin, [], Con(iphone), Con(iphone)), Malo, "celulares_repetidos");
        var demasiados = Enumerable.Range(0, 50).Select(_ => Con(Guid.NewGuid())).ToArray();
        await ProblemaAsync(await CobrarAsync(admin, [(funda, 1)], demasiados), Malo, "items_invalidos");

        Assert.Equal(0, await AyudasCompras.EnLaBaseAsync(api, db => db.VentasMostrador.CountAsync()));
        Assert.Equal("disponible", (await FichaAsync(admin, iphone)).Estado);
    }

    [Fact]
    public async Task Todo_o_nada_y_se_dice_cuales_celulares_no_estan()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var conSena = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[1]);
        await AyudasFinanzas.ReservarAsync(admin, conSena, 50_000m, "efectivo");
        var oculto = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[2]);
        await admin.PostAsJsonAsync($"{Celulares}/{oculto}/estado", new CambiarEstadoCelularRequest("oculto"));
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);
        var inexistente = Guid.NewGuid();

        var respuesta = await CobrarAsync(admin, [(funda, 1)], Con(iphone), Con(conSena), Con(oculto), Con(inexistente));

        Assert.Equal([conSena, oculto, inexistente], await CelularesDelProblemaAsync(respuesta, "celulares_no_disponibles"));
        var nombre = (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("celulares")[0].GetProperty("nombre").GetString();
        Assert.Equal(Nombre, nombre);

        // Si lo que falta es el accesorio, el celular tampoco se vende.
        await ProblemaAsync(await CobrarAsync(admin, [(funda, 6)], Con(iphone)), HttpStatusCode.Conflict, "sin_stock_suficiente");

        Assert.Equal(("disponible", (Guid?)null), await CompraDeIphonesEndpointTests.CelularEnLaBaseAsync(api, iphone));
        Assert.Equal(5, await CompraDeIphonesEndpointTests.StockAsync(api, funda));
        Assert.Equal((0, 0, 1), (
            await AyudasCompras.EnLaBaseAsync(api, db => db.VentasMostrador.CountAsync()),
            await AyudasCompras.EnLaBaseAsync(api, db => db.VentasCelular.CountAsync()),
            await AyudasCompras.EnLaBaseAsync(api, db => db.MovimientosDeDinero.CountAsync()))); // solo la seña
    }

    [Fact]
    public async Task Un_repuesto_no_se_vende_pero_una_venta_vieja_que_lo_lleva_se_ve_y_se_anula()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", stockInicial: 3);
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);

        var problema = await ProblemaAsync(
            await CobrarAsync(admin, [(pantalla, 1)], Con(iphone)), HttpStatusCode.Conflict, "repuesto_no_se_vende");
        Assert.Equal(pantalla, problema.GetProperty("varianteId").GetGuid());
        Assert.Equal((3, (decimal?)null, 3), await AyudasCompras.StockAsync(api, pantalla));
        Assert.Equal("disponible", (await FichaAsync(admin, iphone)).Estado);

        // Vendido antes de la regla: el producto era un repuesto y quedó copiado así, sin las claves nuevas del JSON.
        var (productoId, viejo) = await AyudasCompras.ProductoConVarianteAsync(admin, "Batería iPhone 11", "bateria", stockInicial: 5);
        var venta = await AyudasFinanzas.VentaMostradorAsync(admin, viejo, 2, "efectivo");
        await AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            await db.Database.ExecuteSqlAsync($"UPDATE productos SET tipo = 'repuesto' WHERE id = {productoId}");
            return await db.Database.ExecuteSqlAsync($$"""
                UPDATE ventas_mostrador
                SET items = jsonb_build_array(((items -> 0) || '{"TipoProducto":"repuesto"}') - 'CelularId' - 'Almacenamiento' - 'Color')
                WHERE id = {{venta.Id}}
                """);
        });

        var leida = (await admin.GetFromJsonAsync<VentaDeMostradorDto>($"{Ruta}/ventas/{venta.Id}"))!;
        Assert.Equal(("repuesto", 2), (Assert.Single(leida.Items).TipoProducto, leida.Items[0].Cantidad));
        Assert.Empty(leida.Celulares);
        Assert.Equal(HttpStatusCode.OK, (await AnularAsync(admin, venta.Id)).StatusCode);
        Assert.Equal((5, (decimal?)null, 5), await AyudasCompras.StockAsync(api, viejo));
    }

    [Fact]
    public async Task Anular_deja_el_celular_para_volver_a_publicar_y_no_cuenta_en_ningun_lado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        // Sin costo cargado: mientras está vendido es un pendiente, y anulado no.
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, costoDeCompra: null, gastoDeArreglo: null);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin, costo: 9_000m);
        var venta = await VentaAsync(await CobrarAsync(admin, [(funda, 2)], Con(iphone)));

        Assert.Equal([iphone], await PendientesAsync(admin, "costo"));
        Assert.Equal(1, (await PanelAsync(admin)).GetValueOrDefault("celulares_sin_costo"));
        var delDia = Assert.Single((await DelDiaAsync(admin)).Ventas);
        Assert.Equal(
            (900_000m, 18_000m, 32_000m, true, 850_000m), // las fundas dan ganancia; el iPhone queda aparte
            (delDia.Monto, delDia.Costo, delDia.Ganancia, delDia.CostoFaltante, delDia.MontoSinCosto));
        Assert.Equal((iphone, Nombre), (Assert.Single(delDia.CelularesSinCosto).Id, delDia.CelularesSinCosto[0].Nombre));
        var sinCosto = await ResumenAsync(admin);
        Assert.Equal(
            (900_000m, 18_000m, 850_000m, 32_000m),
            (sinCosto.Ventas.Total, sinCosto.CostoDeLoVendido.Total, sinCosto.SinCosto.Monto, sinCosto.GananciaBruta));
        Assert.Equal((OrigenesDeMovimientoDeDinero.Mostrador, 1), (Assert.Single(sinCosto.Advertencias).Fuente, sinCosto.Advertencias[0].Cantidad));

        var respuesta = await AnularAsync(admin, venta.Id);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var anulada = (await respuesta.Content.ReadFromJsonAsync<VentaDeMostradorDto>())!;
        Assert.Equal(
            ("anulada", iphone, "30_dias", (DateOnly?)null),
            (anulada.Estado, Assert.Single(anulada.Celulares).CelularId, anulada.Celulares[0].Garantia, anulada.Celulares[0].GarantiaVenceEn));
        var ficha = await FichaAsync(admin, iphone);
        Assert.Equal(("oculto", true, (decimal?)850_000m, 1), (ficha.Estado, ficha.VentaCaida, ficha.PrecioVenta, ficha.Fotos.Count));
        Assert.Null(ficha.Venta);
        Assert.Equal([iphone], await PendientesAsync(admin, "publicar"));
        Assert.Empty(await PendientesAsync(admin, "costo"));
        var panel = await PanelAsync(admin);
        Assert.Equal((1, 0), (panel.GetValueOrDefault("celulares_para_publicar"), panel.GetValueOrDefault("celulares_sin_costo")));
        Assert.Empty((await VentasDeCelularesAsync(admin)).Items);
        Assert.Equal(5, await CompraDeIphonesEndpointTests.StockAsync(api, funda));

        var resumen = await ResumenAsync(admin);
        Assert.Equal((0m, 0m, 1, 900_000m), (resumen.Ventas.Total, resumen.CostoDeLoVendido.Total, resumen.VentasAnuladas.Cantidad, resumen.VentasAnuladas.Monto));
        Assert.Empty(resumen.Advertencias);
        Assert.Equal(new SinCostoDto(0, 0m), resumen.SinCosto);
        Assert.Equal((0m, 0), ((await PeriodoAsync(admin)).Vendido, (await PeriodoAsync(admin)).Cantidad));
        Assert.Empty((await DelDiaAsync(admin)).Ventas);
        Assert.Equal(
            [("ingreso", 900_000m), ("egreso", 900_000m)],
            (await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Mostrador, venta.Id))
                .Select(m => (m.Movimiento.Tipo, m.Movimiento.Monto)));
        Assert.Equal(2, (await AyudasFinanzas.MovimientosAsync(api)).Count);

        await ProblemaAsync(await AnularAsync(admin, venta.Id), HttpStatusCode.Conflict, "venta_ya_anulada");
    }

    [Fact]
    public async Task Vuelto_a_vender_despues_de_anular_vale_solo_la_venta_vigente()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, costoDeCompra: null, gastoDeArreglo: null);
        var primera = await VentaAsync(await CobrarAsync(admin, [], Con(iphone, 800_000m, "60_dias")));
        Assert.Equal(HttpStatusCode.OK, (await AnularAsync(admin, primera.Id)).StatusCode);
        // Anulado se le carga el costo: la segunda venta nace con costo aunque la primera haya quedado sin él.
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Celulares}/{iphone}/costo", new CambiarCostoCompraRequest(600_000m))).StatusCode);
        await PublicarAsync(admin, iphone);
        Assert.False((await FichaAsync(admin, iphone)).VentaCaida);

        var segunda = await VentaAsync(await CobrarAsync(admin, [], Con(iphone, 840_000m, "15_dias")));

        Assert.Equal(2, await AyudasCompras.EnLaBaseAsync(api, db => db.VentasCelular.CountAsync(v => v.CelularId == iphone)));
        var ficha = await FichaAsync(admin, iphone);
        Assert.Equal(
            ("vendido", (Guid?)segunda.Id, 840_000m, "15_dias", (decimal?)600_000m, (decimal?)240_000m),
            (ficha.Estado, ficha.Venta!.VentaMostradorId, ficha.Venta.PrecioFinal, ficha.Venta.Garantia, ficha.Venta.CostoTotal, ficha.Venta.Ganancia));
        Assert.Equal((decimal?)240_000m, ficha.Costos!.GananciaEstimada);
        Assert.False(ficha.Costos.Editables);

        var listado = await VentasDeCelularesAsync(admin);
        Assert.Equal((1, (Guid?)segunda.Id), (listado.TotalCount, Assert.Single(listado.Items).VentaMostradorId));
        // La primera quedó sin costo, pero está anulada: no es un pendiente.
        Assert.Empty(await PendientesAsync(admin, "costo"));
        Assert.False((await PanelAsync(admin)).ContainsKey("celulares_sin_costo"));

        var resumen = await ResumenAsync(admin);
        Assert.Equal((840_000m, 600_000m, 240_000m), (resumen.Ventas.Total, resumen.CostoDeLoVendido.Total, resumen.GananciaBruta));
        Assert.Empty(resumen.Advertencias);
        var periodo = await PeriodoAsync(admin);
        Assert.Equal((840_000m, 240_000m, 1, 0), (periodo.Vendido, periodo.Ganancia, periodo.Cantidad, periodo.SinCosto.Cantidad));
        Assert.Equal(segunda.Id, Assert.Single((await DelDiaAsync(admin)).Ventas).Id);

        await ProblemaAsync(
            await admin.PostAsJsonAsync($"{Celulares}/{iphone}/venta/recalcular-ganancia", new RecalcularGananciaRequest(600_000m)),
            HttpStatusCode.Conflict,
            "ganancia_ya_calculada");

        // Cada venta de mostrador muestra su propia garantía: la anulada, sin vencimiento.
        var vieja = Assert.Single((await admin.GetFromJsonAsync<VentaDeMostradorDto>($"{Ruta}/ventas/{primera.Id}"))!.Celulares);
        Assert.Equal((800_000m, "60_dias", (DateOnly?)null), (vieja.Precio, vieja.Garantia, vieja.GarantiaVenceEn));
        Assert.NotNull(Assert.Single((await admin.GetFromJsonAsync<VentaDeMostradorDto>($"{Ruta}/ventas/{segunda.Id}"))!.Celulares).GarantiaVenceEn);
    }

    [Fact]
    public async Task Recalcular_la_ganancia_completa_solo_la_venta_vigente()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, costoDeCompra: null, gastoDeArreglo: null);
        var primera = await VentaAsync(await CobrarAsync(admin, [], Con(iphone)));
        await AnularAsync(admin, primera.Id);
        await PublicarAsync(admin, iphone);
        // Se vuelve a vender a mano, por su ficha: tampoco se mezcla con la anulada.
        Assert.Equal(
            HttpStatusCode.Created,
            (await admin.PostAsJsonAsync($"{Celulares}/{iphone}/venta", new VenderCelularRequest(null, 830_000m, "efectivo", "30_dias"))).StatusCode);
        Assert.Equal([iphone], await PendientesAsync(admin, "costo"));

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Celulares}/{iphone}/costo", new CambiarCostoCompraRequest(500_000m))).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{Celulares}/{iphone}/venta/recalcular-ganancia", new RecalcularGananciaRequest(500_000m))).StatusCode);

        var filas = await AyudasCompras.EnLaBaseAsync(api, db => db.VentasCelular.AsNoTracking()
            .OrderBy(v => v.VendidaEn).Select(v => new { v.VentaMostradorId, v.CostoTotalSnapshot, v.GananciaSnapshot }).ToListAsync());
        Assert.Equal(
            [((Guid?)primera.Id, (decimal?)null, (decimal?)null), (null, 500_000m, 330_000m)],
            filas.Select(f => (f.VentaMostradorId, f.CostoTotalSnapshot, f.GananciaSnapshot)));
        Assert.Empty(await PendientesAsync(admin, "costo"));
        var resumen = await ResumenAsync(admin);
        Assert.Equal((830_000m, 0m, 830_000m, 500_000m), (resumen.Ventas.Celulares, resumen.Ventas.Mostrador, resumen.Ventas.Total, resumen.CostoDeLoVendido.Total));
    }

    [Fact]
    public async Task Recalcular_la_ganancia_de_un_celular_vendido_en_el_mostrador()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, costoDeCompra: null, gastoDeArreglo: null);
        await VentaAsync(await CobrarAsync(admin, [], Con(iphone)));

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Celulares}/{iphone}/costo", new CambiarCostoCompraRequest(500_000m))).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{Celulares}/{iphone}/venta/recalcular-ganancia", new RecalcularGananciaRequest(500_000m))).StatusCode);

        var periodo = await PeriodoAsync(admin);
        Assert.Equal((850_000m, 500_000m, 350_000m, 0), (periodo.Vendido, periodo.Costo, periodo.Ganancia, periodo.SinCosto.Cantidad));
        Assert.Empty(await PendientesAsync(admin, "costo"));
        Assert.Single(await AyudasFinanzas.MovimientosAsync(api));
    }

    [Fact]
    public async Task No_se_anula_si_un_celular_ya_no_esta_vendido_por_ella()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);
        var venta = await VentaAsync(await CobrarAsync(admin, [(funda, 1)], Con(iphone)));
        // No se llega por la aplicación: se fuerza en la base.
        await AyudasCompras.EnLaBaseAsync(api, db =>
            db.CelularesEnVenta.Where(c => c.Id == iphone).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, "oculto")));

        Assert.Equal([iphone], await CelularesDelProblemaAsync(await AnularAsync(admin, venta.Id), "celular_no_vendido"));

        Assert.Equal("registrada", (await admin.GetFromJsonAsync<VentaDeMostradorDto>($"{Ruta}/ventas/{venta.Id}"))!.Estado);
        Assert.Equal(4, await CompraDeIphonesEndpointTests.StockAsync(api, funda));
        Assert.Single(await AyudasFinanzas.MovimientosAsync(api));
    }

    [Fact]
    public async Task Permisos_sin_celulares_vender_se_venden_solo_accesorios()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);
        var caja = await AyudasCompras.UsuarioConPermisosAsync(api, "caja@x.com", Permisos.VentasMostradorRegistrar);
        var celulares = await AyudasCompras.UsuarioConPermisosAsync(api, "celulares@x.com", Permisos.CelularesVender);
        var vendedor = await AyudasCompras.UsuarioConPermisosAsync(
            api, "vende@x.com", Permisos.VentasMostradorRegistrar, Permisos.CelularesVender, Permisos.PreciosDefinir);

        Assert.Equal(HttpStatusCode.Forbidden, (await caja.GetAsync($"{Ruta}/celulares")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await celulares.GetAsync($"{Ruta}/celulares")).StatusCode);
        await ProblemaAsync(await CobrarAsync(caja, [(funda, 1)], Con(iphone)), HttpStatusCode.Forbidden, "sin_permiso_celulares");
        await VentaAsync(await CobrarAsync(caja, [(funda, 1)]));

        // Otro precio en un celular pide poder poner precios, no el permiso de descuento de los accesorios.
        Assert.Equal(700_000m, (await VentaAsync(await CobrarAsync(vendedor, [], Con(iphone, 700_000m)))).Total);
        // Quien solo registra ve la venta entera, sin datos sensibles.
        Assert.Equal(2, (await caja.GetFromJsonAsync<ListadoDeVentasDto>($"{Ruta}/ventas"))!.Ventas.TotalCount);
    }

    [Fact]
    public async Task El_buscador_de_celulares_trae_los_disponibles_con_precio_del_mas_nuevo_al_mas_viejo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var viejo = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var nuevo = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[1]);
        var reservado = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[2]);
        await AyudasFinanzas.ReservarAsync(admin, reservado, 50_000m, "efectivo");

        async Task<PagedResult<CelularParaVenderDto>> BuscarAsync(string filtro) =>
            (await admin.GetFromJsonAsync<PagedResult<CelularParaVenderDto>>($"{Ruta}/celulares?{filtro}"))!;

        var todos = await BuscarAsync("");
        Assert.Equal([nuevo, viejo], todos.Items.Select(c => c.CelularId));
        var portada = (await FichaAsync(admin, nuevo)).Fotos[0].Id;
        Assert.Equal(new CelularParaVenderDto(nuevo, "iPhone 13", "128 GB", "Azul", "muy_bueno", 90, 850_000m, portada), todos.Items[0]);
        var pagina = await BuscarAsync("page=2&pageSize=1");
        Assert.Equal((viejo, 2, 2), (Assert.Single(pagina.Items).CelularId, pagina.TotalCount, pagina.TotalPages));
        Assert.Equal(2, (await BuscarAsync("q=iphone azul")).TotalCount);
        Assert.Equal(viejo, Assert.Single((await BuscarAsync($"q={Imeis[0][^4..]}")).Items).CelularId);
        Assert.Empty((await BuscarAsync("q=samsung")).Items);
        Assert.Equal(viejo, Assert.Single((await BuscarAsync($"id={viejo}")).Items).CelularId);
        Assert.Empty((await BuscarAsync($"id={reservado}")).Items);
    }

    [Fact]
    public async Task El_buscador_de_accesorios_con_pagina_y_el_de_la_version_anterior()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (_, sinStock) = await AyudasCompras.ProductoConVarianteAsync(admin, "Auricular", "auricular");
        var (_, vidrio) = await AyudasCompras.ProductoConVarianteAsync(admin, "Vidrio", "vidrio", stockInicial: 1);
        var (_, cable) = await AyudasCompras.ProductoConVarianteAsync(admin, "Cable", "cable", stockInicial: 1);
        await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla", "repuesto", stockInicial: 5);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);

        var pagina = (await admin.GetFromJsonAsync<PagedResult<VarianteParaVenderDto>>($"{Ruta}/productos?page=1&pageSize=3"))!;
        Assert.Equal([cable, funda, vidrio], pagina.Items.Select(v => v.VarianteId));
        Assert.Equal((1, 3, 4, 2), (pagina.Page, pagina.PageSize, pagina.TotalCount, pagina.TotalPages));
        Assert.Null(pagina.Items[0].PortadaFotoId);
        Assert.NotNull(pagina.Items[1].PortadaFotoId);
        var segunda = (await admin.GetFromJsonAsync<PagedResult<VarianteParaVenderDto>>($"{Ruta}/productos?q=&page=2&pageSize=3"))!;
        Assert.Equal((sinStock, 0), (Assert.Single(segunda.Items).VarianteId, segunda.Items[0].Disponible));

        // Un SKU exacto va primero aunque no tenga stock; el texto filtra; un repuesto no aparece ni por su nombre.
        var porSku = (await admin.GetFromJsonAsync<PagedResult<VarianteParaVenderDto>>(
            $"{Ruta}/productos?page=1&q={segunda.Items[0].Sku.ToLowerInvariant()}"))!;
        Assert.Equal(sinStock, porSku.Items[0].VarianteId);
        Assert.Equal(vidrio, Assert.Single((await admin.GetFromJsonAsync<PagedResult<VarianteParaVenderDto>>($"{Ruta}/productos?page=1&q=vidr"))!.Items).VarianteId);
        Assert.Empty((await admin.GetFromJsonAsync<PagedResult<VarianteParaVenderDto>>($"{Ruta}/productos?page=1&q=pantalla"))!.Items);
        await ProblemaAsync(await admin.GetAsync($"{Ruta}/productos?page=1&q={new string('x', 61)}"), HttpStatusCode.BadRequest, "texto_invalido");

        // Sin page, la lista de siempre: un arreglo, por nombre y con el texto obligatorio.
        var lista = await admin.GetFromJsonAsync<JsonElement>($"{Ruta}/productos?q=a");
        Assert.Equal(JsonValueKind.Array, lista.ValueKind);
        Assert.Equal([sinStock, cable, funda, vidrio], lista.EnumerateArray().Select(v => v.GetProperty("varianteId").GetGuid()));
        await ProblemaAsync(await admin.GetAsync($"{Ruta}/productos"), HttpStatusCode.BadRequest, "texto_invalido");
    }

    [Fact]
    public async Task La_version_anterior_de_la_pagina_sigue_vendiendo_sin_mandar_celulares()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);

        var respuesta = await admin.PostAsync($"{Ruta}/ventas", JsonContent.Create(new
        {
            items = new[] { new { varianteId = funda, cantidad = 1 } },
            metodoPago = "efectivo",
        }));

        var venta = await VentaAsync(respuesta);
        Assert.Equal((25_000m, 1, 0), (venta.Total, venta.Items.Count, venta.Celulares.Count));
    }

    [Fact]
    public async Task Dos_ventas_a_la_vez_del_mismo_celular_una_gana_y_la_otra_no_guarda_nada()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var otro = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[1]);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);
        var cable = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);

        // Los renglones van en orden cruzado: el bloqueo por id evita que se traben.
        var respuestas = await CompraDeIphonesEndpointTests.ALaVezAsync(
            api,
            iphone,
            () => CobrarAsync(admin, [(funda, 1), (cable, 1)], Con(iphone)),
            () => CobrarAsync(admin, [(cable, 1), (funda, 1)], Con(otro), Con(iphone)));

        var ganadora = await VentaAsync(respuestas[0]);
        Assert.Equal([iphone], await CelularesDelProblemaAsync(respuestas[1], "celulares_no_disponibles"));
        Assert.Equal("disponible", (await FichaAsync(admin, otro)).Estado);
        Assert.Equal((4, 4), (await CompraDeIphonesEndpointTests.StockAsync(api, funda), await CompraDeIphonesEndpointTests.StockAsync(api, cable)));
        Assert.Equal(ganadora.Id, Assert.Single(await AyudasFinanzas.MovimientosAsync(api)).Movimiento.OrigenId);
        Assert.Equal(0L, await CompraDeIphonesEndpointTests.TrabasCruzadasAsync(api));
    }

    [Fact]
    public async Task Muchas_ventas_cruzadas_a_la_vez_venden_cada_celular_una_sola_vez_sin_trabarse()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var a = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var b = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[1]);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => i % 2 == 0
            ? CobrarAsync(admin, [(funda, 1)], Con(a), Con(b))
            : CobrarAsync(admin, [(funda, 1)], Con(b), Con(a))));

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(9, respuestas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal((2, 4), (
            await AyudasCompras.EnLaBaseAsync(api, db => db.VentasCelular.CountAsync()),
            await CompraDeIphonesEndpointTests.StockAsync(api, funda)));
        Assert.Single(await AyudasFinanzas.MovimientosAsync(api));
        Assert.Equal(0L, await CompraDeIphonesEndpointTests.TrabasCruzadasAsync(api));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task El_mostrador_y_un_pedido_web_a_la_vez_por_el_mismo_celular_gana_el_primero(bool primeroElMostrador)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);
        var ana = await CompraDeIphonesEndpointTests.CompradorAsync(api, "uid-ana");
        await CompraDeIphonesEndpointTests.PonerEnElCarritoAsync(ana, [funda], iphone);
        Func<Task<HttpResponseMessage>> cobrar = () => CobrarAsync(admin, [(funda, 1)], Con(iphone));
        Func<Task<HttpResponseMessage>> pedir = () => CompraDeIphonesEndpointTests.PedirAsync(ana, 875_000m, [iphone]);

        var respuestas = await (primeroElMostrador
            ? CompraDeIphonesEndpointTests.ALaVezAsync(api, iphone, cobrar, pedir)
            : CompraDeIphonesEndpointTests.ALaVezAsync(api, iphone, pedir, cobrar));

        Assert.Equal([iphone], await CelularesDelProblemaAsync(respuestas[1], "celulares_no_disponibles"));
        var (estado, pedidoId) = await CompraDeIphonesEndpointTests.CelularEnLaBaseAsync(api, iphone);
        var stock = (await CompraDeIphonesEndpointTests.StockAsync(api, funda), await CompraDeIphonesEndpointTests.StockReservadoAsync(api, funda));
        var cobros = (await AyudasFinanzas.MovimientosAsync(api)).Count;
        if (primeroElMostrador)
        {
            await VentaAsync(respuestas[0]);
            Assert.Equal(("vendido", (Guid?)null, (4, 0), 1), (estado, pedidoId, stock, cobros));
        }
        else
        {
            var pedido = await CompraDeIphonesEndpointTests.PedidoAsync(respuestas[0]);
            Assert.Equal(("reservado", (Guid?)pedido.Id, (5, 1), 0), (estado, pedidoId, stock, cobros));
        }

        Assert.Equal(0L, await CompraDeIphonesEndpointTests.TrabasCruzadasAsync(api));
    }

    [Fact]
    public async Task Dos_anulaciones_a_la_vez_devuelven_la_plata_y_el_stock_una_sola_vez()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var iphone = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);
        var venta = await VentaAsync(await CobrarAsync(admin, [(funda, 1)], Con(iphone)));

        var respuestas = await CompraDeIphonesEndpointTests.ALaVezAsync(
            api, iphone, () => AnularAsync(admin, venta.Id), () => AnularAsync(admin, venta.Id));

        Assert.Equal(HttpStatusCode.OK, respuestas[0].StatusCode);
        await ProblemaAsync(respuestas[1], HttpStatusCode.Conflict, "venta_ya_anulada");
        Assert.Equal(5, await CompraDeIphonesEndpointTests.StockAsync(api, funda));
        Assert.Equal(2, (await AyudasFinanzas.MovimientosAsync(api)).Count);
        Assert.Equal(0L, await CompraDeIphonesEndpointTests.TrabasCruzadasAsync(api));
    }
}
