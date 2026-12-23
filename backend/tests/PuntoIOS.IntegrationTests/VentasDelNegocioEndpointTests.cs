using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Finanzas.Gastos;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Finanzas.Ventas;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Sección Ventas contra PostgreSQL real: los totales por canal son los del resumen financiero, también con costos sin
/// cargar; un iPhone de un pedido cuenta una sola vez (en Web y por lo cobrado), cada venta cae en su día de Argentina y
/// nada muestra IMEI ni clientes.
/// </summary>
public class VentasDelNegocioEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = $"{AyudasFinanzas.Ruta}/ventas";
    private const string ImeiAMano = "355260181590838";
    private const string ImeiDelPedido = "350166131860913";

    private static readonly DateOnly Dia = new(2026, 12, 10);

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    /// <summary>Límites altos: todas las solicitudes de la prueba salen de la misma "IP".</summary>
    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["CatalogoPublico:FotosPorMinutoPorIp"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
        ["Pedidos:PedidosPorMinutoPorIp"] = "10000",
    };

    /// <summary>La misma lista en los dos lados: los registros comparan las listas por referencia.</summary>
    private static readonly IReadOnlyList<CelularSinCosto> SinCelulares = [];

    private static string Texto(DateOnly dia) => dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Hora de Argentina de ese día, en UTC como se guarda.</summary>
    private static DateTimeOffset Hora(DateOnly dia, int hora, int minuto) =>
        new DateTimeOffset(dia.ToDateTime(new TimeOnly(hora, minuto)), TimeSpan.FromHours(-3)).ToUniversalTime();

    private static async Task<HttpResponseMessage> OkAsync(Task<HttpResponseMessage> solicitud)
    {
        var respuesta = await solicitud;
        Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return respuesta;
    }

    private static async Task<VentasDelPeriodoDto> PeriodoAsync(HttpClient http, string canal, DateOnly desde, DateOnly hasta) =>
        (await http.GetFromJsonAsync<VentasDelPeriodoDto>($"{Ruta}?desde={Texto(desde)}&hasta={Texto(hasta)}&canal={canal}"))!;

    private static async Task<VentasDelDiaDto> DelDiaAsync(HttpClient http, string canal, DateOnly dia) =>
        (await http.GetFromJsonAsync<VentasDelDiaDto>($"{Ruta}/dia?fecha={Texto(dia)}&canal={canal}"))!;

    /// <summary>iPhone 13 128 GB Azul publicado a $ 900.000 con ese costo de compra (null = sin cargar) y ese gasto.</summary>
    private static async Task<Guid> IphoneAsync(HttpClient admin, string imei, decimal? costo, decimal? gasto = null)
    {
        var id = (await AyudasFinanzas.CelularDisponibleAsync(admin, imei)).Id;
        if (costo is { } monto)
        {
            await OkAsync(admin.PutAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/{id}/costo", new CambiarCostoCompraRequest(monto)));
        }

        if (gasto is { } arreglo)
        {
            await OkAsync(admin.PostAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/{id}/gastos", new AgregarGastoRequest("Batería", arreglo)));
        }

        return id;
    }

    /// <summary>
    /// Pedido web de un iPhone de $ 900.000 (costo 550.000,50) y dos fundas de $ 25.000 (costo 9.000 cada una), total
    /// 950.000, entregado cobrando <paramref name="cobrado"/>.
    /// </summary>
    private static async Task<PedidoDto> PedidoConIphoneAsync(TestApi api, HttpClient admin, decimal cobrado)
    {
        var iphone = await IphoneAsync(admin, ImeiDelPedido, 550_000.50m);
        var producto = (await (await OkAsync(admin.PostAsJsonAsync(
            "/api/v1/accesorios", new ProductoRequest("funda", "Funda de silicona", "Apple", null, [])))).Content.ReadFromJsonAsync<ProductoDto>())!;
        var funda = (await (await OkAsync(admin.PostAsJsonAsync(
            $"/api/v1/accesorios/{producto.Id}/variantes",
            new AgregarVarianteRequest("Negro", null, 25_000m, 9_000m, 0, 5)))).Content.ReadFromJsonAsync<ProductoDto>())!.Variantes.Single().Id;
        using (var contenido = new MultipartFormDataContent())
        {
            var archivo = new ByteArrayContent(Jpeg);
            archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            contenido.Add(archivo, "foto", "funda.jpg");
            await OkAsync(admin.PostAsync($"/api/v1/accesorios/{producto.Id}/fotos", contenido));
        }

        await OkAsync(admin.PostAsJsonAsync($"/api/v1/accesorios/{producto.Id}/estado", new CambiarEstadoProductoRequest("publicado")));

        var ana = api.Cliente(TestApi.CrearToken("uid-ana", "uid-ana@x.com"));
        await OkAsync(ana.GetAsync("/api/v1/sesion"));
        await OkAsync(ana.PutAsJsonAsync(
            "/api/v1/mi-cuenta/perfil", new PerfilRequest("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe")));
        await OkAsync(ana.PutAsJsonAsync(
            "/api/v1/mi-cuenta/carrito", new CarritoRequest([new ItemDeCarritoRequest(funda, 2)], [iphone])));
        var pedido = (await (await OkAsync(ana.PostAsJsonAsync(
            "/api/v1/mi-cuenta/pedidos",
            new CrearPedidoRequest("retiro", null, "Paso el lunes", 950_000m, "whatsapp", [iphone])))).Content.ReadFromJsonAsync<PedidoDto>())!;
        await OkAsync(admin.PostAsJsonAsync(
            $"/api/v1/pedidos/{pedido.Id}/estado",
            new CambiarEstadoPedidoRequest("entregado", null, cobrado, "mercado_pago", [new GarantiaDeCelularRequest(iphone, "30_dias")])));
        return pedido;
    }

    private static Task MoverMostradorAsync(TestApi api, Guid id, DateTimeOffset fecha) => AyudasCompras.EnLaBaseAsync(
        api, db => db.VentasMostrador.Where(v => v.Id == id).ExecuteUpdateAsync(s => s.SetProperty(v => v.RegistradaEn, fecha)));

    private static Task MoverCelularAsync(TestApi api, Guid id, DateTimeOffset fecha) => AyudasCompras.EnLaBaseAsync(
        api, db => db.VentasCelular.Where(v => v.Id == id).ExecuteUpdateAsync(s => s.SetProperty(v => v.VendidaEn, fecha)));

    /// <summary>Mueve la entrega del pedido y la venta de su iPhone, que se registran juntas.</summary>
    private static Task MoverPedidoAsync(TestApi api, Guid id, DateTimeOffset fecha) => AyudasCompras.EnLaBaseAsync(api, async db =>
    {
        await db.VentasCelular.Where(v => v.PedidoId == id).ExecuteUpdateAsync(s => s.SetProperty(v => v.VendidaEn, fecha));
        return await db.PedidosTienda.Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.EntregadoEn, fecha));
    });

    [Fact]
    public async Task Los_totales_coinciden_con_el_resumen()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        // Mostrador 2 × 10.000 (costo 4.000) y una anulada; celular con seña a 900.000 (costo 620.000); pedido de 950.000
        // cobrado 910.000 (costo 568.000,50). Una reparación y un gasto, que esta sección no mira.
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda transparente", stockInicial: 10, costo: 4_000m);
        await AyudasFinanzas.VentaMostradorAsync(admin, funda, 2, "efectivo");
        var anulada = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 1, "efectivo");
        await OkAsync(AyudasFinanzas.AnularMostradorAsync(admin, anulada.Id));
        var celular = await IphoneAsync(admin, ImeiAMano, 600_000m, 20_000m);
        await AyudasFinanzas.ReservarAsync(admin, celular, 100_000m, "efectivo");
        await AyudasFinanzas.VenderCelularAsync(api, admin, celular, 900_000m, "transferencia_bancaria");
        await PedidoConIphoneAsync(api, admin, cobrado: 910_000m);
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 45_000m, "efectivo");
        await OkAsync(admin.PostAsJsonAsync($"{AyudasFinanzas.Ruta}/gastos", new RegistrarGastoRequest(
            null, await AyudasFinanzas.CuentaIdAsync(api, "efectivo"), CategoriasDeGasto.Servicios, 15_000m, "Luz")));

        // Ayer, hoy y mañana de Argentina: la prueba no depende de cruzar la medianoche.
        var hoy = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime);
        var (desde, hasta) = (hoy.AddDays(-1), hoy.AddDays(1));
        var resumen = (await admin.GetFromJsonAsync<ResumenFinancieroDto>(
            $"{AyudasFinanzas.Ruta}/resumen?desde={Texto(desde)}&hasta={Texto(hasta)}"))!;
        var locales = await PeriodoAsync(admin, "locales", desde, hasta);
        var web = await PeriodoAsync(admin, "web", desde, hasta);
        var todas = await PeriodoAsync(admin, "todas", desde, hasta);

        Assert.Equal((920_000m, 628_000m, 292_000m, 2), (locales.Vendido, locales.Costo, locales.Ganancia, locales.Cantidad));
        Assert.Equal((910_000m, 568_000.50m, 341_999.50m, 1), (web.Vendido, web.Costo, web.Ganancia, web.Cantidad));
        Assert.Equal((1_830_000m, 1_196_000.50m, 633_999.50m, 3), (todas.Vendido, todas.Costo, todas.Ganancia, todas.Cantidad));
        var (ventas, costo) = (resumen.Ventas, resumen.CostoDeLoVendido);
        Assert.Equal((ventas.Mostrador + ventas.Celulares, costo.Mostrador + costo.Celulares), (locales.Vendido, locales.Costo));
        Assert.Equal((ventas.PedidosWeb, costo.PedidosWeb), (web.Vendido, web.Costo));
        Assert.Equal((ventas.Total - ventas.Reparaciones, costo.Total - costo.Reparaciones), (todas.Vendido, todas.Costo));
        Assert.Equal(45_000m, ventas.Reparaciones);
        Assert.Equal((1, 10_000m), (resumen.VentasAnuladas.Cantidad, resumen.VentasAnuladas.Monto));

        foreach (var periodo in new[] { locales, web, todas })
        {
            Assert.Equal(new VentasSinCostoDto(0, 0m), periodo.SinCosto);
            Assert.Equal([desde, hoy, hasta], periodo.SerieDiaria.Select(d => d.Fecha));
            await AssertLosDiasSumanElPeriodoAsync(admin, periodo);
        }
    }

    /// <summary>La serie y las listas de cada día suman lo mismo que los totales del período.</summary>
    private static async Task AssertLosDiasSumanElPeriodoAsync(HttpClient http, VentasDelPeriodoDto periodo)
    {
        Assert.Equal(
            (periodo.Vendido, periodo.Ganancia, periodo.Cantidad, periodo.SinCosto.Cantidad),
            (periodo.SerieDiaria.Sum(d => d.VendidoLocales + d.VendidoWeb), periodo.SerieDiaria.Sum(d => d.Ganancia),
             periodo.SerieDiaria.Sum(d => d.Cantidad), periodo.SerieDiaria.Sum(d => d.SinCosto)));
        Assert.Equal(periodo.Ganancia, periodo.Vendido - periodo.SinCosto.Monto - periodo.Costo);
        foreach (var dia in periodo.SerieDiaria)
        {
            var lista = await DelDiaAsync(http, periodo.Canal, dia.Fecha);
            Assert.Equal((dia.VendidoLocales + dia.VendidoWeb, dia.Ganancia, dia.Cantidad), (lista.Vendido, lista.Ganancia, lista.Ventas.Count));
            Assert.Equal(dia.VendidoWeb, lista.Ventas.Where(v => v.Canal == "web").Sum(v => v.Monto));
            Assert.Equal(dia.SinCosto, lista.Ventas.Count(v => v.CostoFaltante));
            Assert.Equal(lista.Ganancia, lista.Vendido - lista.Ventas.Sum(v => v.MontoSinCosto) - lista.Ventas.Sum(v => v.Costo ?? 0m));
            Assert.Equal(lista.Ganancia, lista.Ventas.LastOrDefault()?.GananciaDespues ?? 0m);
        }
    }

    [Fact]
    public async Task El_dia_lista_cada_venta_una_vez_con_su_acumulado_y_sin_imei_ni_cliente()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda transparente", stockInicial: 10, costo: 4_000m);
        var (_, templado) = await AyudasCompras.ProductoConVarianteAsync(admin, "Templado sin costo", stockInicial: 5);
        var primera = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 3, "efectivo");
        // Le falta el costo de un solo ítem: ese queda aparte y el resto de la venta da ganancia.
        var sinCosto = (await (await OkAsync(admin.PostAsJsonAsync(
            "/api/v1/mostrador/ventas",
            new RegistrarVentaRequest([new ItemDeVentaRequest(funda, 1, null), new ItemDeVentaRequest(templado, 2, null)], "efectivo"))))
            .Content.ReadFromJsonAsync<VentaDeMostradorDto>())!;
        var anulada = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 1, "efectivo");
        await OkAsync(AyudasFinanzas.AnularMostradorAsync(admin, anulada.Id));
        var celular = await IphoneAsync(admin, ImeiAMano, 600_000m);
        await AyudasFinanzas.ReservarAsync(admin, celular, 100_000m, "efectivo");
        var ventaCelular = await AyudasFinanzas.VenderCelularAsync(api, admin, celular, 880_000m, "efectivo");
        var pedido = await PedidoConIphoneAsync(api, admin, cobrado: 910_000m);
        await MoverMostradorAsync(api, primera.Id, Hora(Dia, 10, 12));
        await MoverMostradorAsync(api, sinCosto.Id, Hora(Dia, 11, 0));
        await MoverMostradorAsync(api, anulada.Id, Hora(Dia, 11, 30));
        await MoverPedidoAsync(api, pedido.Id, Hora(Dia, 16, 40));
        await MoverCelularAsync(api, ventaCelular, Hora(Dia, 18, 5));

        var respuesta = await admin.GetAsync($"{Ruta}/dia?fecha={Texto(Dia)}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var texto = await respuesta.Content.ReadAsStringAsync();
        var dia = JsonSerializer.Deserialize<VentasDelDiaDto>(texto, JsonSerializerOptions.Web)!;

        Assert.Equal((Dia, "todas", 1_850_000m, 645_999.50m), (dia.Fecha, dia.Canal, dia.Vendido, dia.Ganancia));
        Assert.Equal(
            [
                new VentaDelDiaDto(
                    primera.Id, "mostrador", "locales", primera.Numero, "Funda transparente × 3", Hora(Dia, 10, 12),
                    30_000m, 12_000m, 18_000m, false, 0m, 0m, 18_000m, null, SinCelulares),
                new VentaDelDiaDto(
                    sinCosto.Id, "mostrador", "locales", sinCosto.Numero, "Funda transparente, Templado sin costo × 2", Hora(Dia, 11, 0),
                    30_000m, 4_000m, 6_000m, true, 20_000m, 18_000m, 24_000m, null, SinCelulares),
                new VentaDelDiaDto(
                    pedido.Id, "pedido_web", "web", pedido.Numero, "iPhone 13 128 GB Azul, Funda de silicona × 2", Hora(Dia, 16, 40),
                    910_000m, 568_000.50m, 341_999.50m, false, 0m, 24_000m, 365_999.50m, null, SinCelulares),
                new VentaDelDiaDto(
                    ventaCelular, "venta_celular", "locales", null, "iPhone 13 128 GB Azul", Hora(Dia, 18, 5),
                    880_000m, 600_000m, 280_000m, false, 0m, 365_999.50m, 645_999.50m, celular, SinCelulares),
            ],
            dia.Ventas.Select(v => v with { CelularesSinCosto = SinCelulares }));
        Assert.All(dia.Ventas, v => Assert.Empty(v.CelularesSinCosto)); // a la que le falta el costo es por un accesorio
        Assert.Matches("^V-\\d{6}$", primera.Numero);
        Assert.Matches("^PED-\\d{6}$", pedido.Numero);

        // Por canal: el acumulado es el de ese canal y el iPhone del pedido está solo en Web.
        var locales = await DelDiaAsync(admin, "locales", Dia);
        Assert.Equal([primera.Id, sinCosto.Id, ventaCelular], locales.Ventas.Select(v => v.Id));
        Assert.Equal((24_000m, 304_000m), (locales.Ventas[2].GananciaAntes, locales.Ventas[2].GananciaDespues));
        var web = await DelDiaAsync(admin, "web", Dia);
        Assert.Equal((pedido.Id, 0m, 341_999.50m), (Assert.Single(web.Ventas).Id, web.Ventas[0].GananciaAntes, web.Ventas[0].GananciaDespues));
        foreach (var canal in CanalesDeVenta.Todos)
        {
            await AssertLosDiasSumanElPeriodoAsync(admin, await PeriodoAsync(admin, canal, Dia.AddDays(-2), Dia.AddDays(2)));
        }

        // Sin canal es "todas"; los nombres del contrato JSON.
        var textoPeriodo = await admin.GetStringAsync($"{Ruta}?desde={Texto(Dia)}&hasta={Texto(Dia)}");
        var jsonPeriodo = JsonDocument.Parse(textoPeriodo).RootElement;
        var jsonDia = JsonDocument.Parse(texto).RootElement;
        Assert.Equal(
            ["desde", "hasta", "canal", "vendido", "costo", "ganancia", "cantidad", "sinCosto", "serieDiaria"], Campos(jsonPeriodo));
        Assert.Equal(["cantidad", "monto"], Campos(jsonPeriodo.GetProperty("sinCosto")));
        Assert.Equal(
            ["fecha", "vendidoLocales", "vendidoWeb", "ganancia", "cantidad", "sinCosto"], Campos(jsonPeriodo.GetProperty("serieDiaria")[0]));
        Assert.Equal(("todas", Texto(Dia)), (jsonPeriodo.GetProperty("canal").GetString(), jsonPeriodo.GetProperty("desde").GetString()));
        Assert.Equal((1, 20_000m), (jsonPeriodo.GetProperty("sinCosto").GetProperty("cantidad").GetInt32(), jsonPeriodo.GetProperty("sinCosto").GetProperty("monto").GetDecimal()));
        Assert.Equal(["fecha", "canal", "vendido", "ganancia", "ventas"], Campos(jsonDia));
        Assert.All(jsonDia.GetProperty("ventas").EnumerateArray(), v => Assert.Equal(
            ["id", "fuente", "canal", "numero", "descripcion", "fecha", "monto", "costo", "ganancia", "costoFaltante", "montoSinCosto",
             "gananciaAntes", "gananciaDespues", "celularId", "celularesSinCosto"],
            Campos(v)));
        Assert.Equal(20_000m, jsonDia.GetProperty("ventas")[1].GetProperty("montoSinCosto").GetDecimal());

        foreach (var privado in new[]
                 {
                     "imei", "serie\"", ImeiAMano, ImeiDelPedido, "cliente", "Ana P", "Pérez", "P\\u00E9rez", "3498 ", "uid-ana", "Paso el lunes",
                 })
        {
            Assert.DoesNotContain(privado, texto, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(privado, textoPeriodo, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Resumen y Ventas del mismo rango dicen lo mismo al centavo: sin las reparaciones, lo vendido, el costo, lo que queda sin
    /// costo y la ganancia son iguales, en total y por canal.
    /// </summary>
    private static async Task<ResumenFinancieroDto> AssertCoincidenAsync(HttpClient http, DateOnly desde, DateOnly hasta)
    {
        var resumen = (await http.GetFromJsonAsync<ResumenFinancieroDto>(
            $"{AyudasFinanzas.Ruta}/resumen?desde={Texto(desde)}&hasta={Texto(hasta)}"))!;
        var (ventas, costo, sinCosto) = (resumen.Ventas, resumen.CostoDeLoVendido, resumen.SinCostoPorFuente);
        foreach (var (canal, vendido, suCosto, suSinCosto) in new[]
                 {
                     ("todas", ventas.Total - ventas.Reparaciones, costo.Total - costo.Reparaciones, sinCosto.Total - sinCosto.Reparaciones),
                     ("locales", ventas.Celulares + ventas.Mostrador, costo.Celulares + costo.Mostrador, sinCosto.Celulares + sinCosto.Mostrador),
                     ("web", ventas.PedidosWeb, costo.PedidosWeb, sinCosto.PedidosWeb),
                 })
        {
            var periodo = await PeriodoAsync(http, canal, desde, hasta);
            Assert.Equal(
                (canal, vendido, suCosto, suSinCosto, vendido - suSinCosto - suCosto),
                (canal, periodo.Vendido, periodo.Costo, periodo.SinCosto.Monto, periodo.Ganancia));
            await AssertLosDiasSumanElPeriodoAsync(http, periodo);
        }

        Assert.Equal(resumen.SinCosto.Monto, sinCosto.Total);
        Assert.Equal(ventas.Total - sinCosto.Total - costo.Total, resumen.GananciaBruta);
        Assert.Equal(resumen.GananciaBruta - resumen.GastosOperativos.Total, resumen.GananciaNeta);
        Assert.Equal(resumen.GananciaNeta, resumen.SerieDiaria.Sum(d => d.GananciaNeta));
        return resumen;
    }

    [Fact]
    public async Task Con_todas_las_fuentes_y_costos_sin_cargar_el_resumen_y_Ventas_coinciden_al_centavo()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var hoy = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime);
        DateOnly[] dias = [hoy.AddDays(-3), hoy.AddDays(-2), hoy.AddDays(-1)];

        // Día 1, reparaciones: con repuesto, con uno sin costo (va entera aparte) y sin repuestos del stock. Hoy no se puede
        // presupuestar un repuesto sin costo: es el caso de un consumo viejo, y su costo se borra en la base.
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla", "repuesto", 5, 15_000.25m);
        var (_, bateria) = await AyudasCompras.ProductoConVarianteAsync(admin, "Batería", "repuesto", 5, 10_000m);
        await ResumenFinancieroEndpointTests.ReparacionConRepuestosAsync(admin, [pantalla], 45_000m, "efectivo");
        await ResumenFinancieroEndpointTests.ReparacionConRepuestosAsync(admin, [pantalla, bateria], 60_000m, "efectivo");
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 20_000m, "efectivo");

        // Día 2, en el local: funda sin costo con un iPhone que sí lo tiene, un templado sin costo, una venta anulada, un celular
        // vendido perdiendo y otro sin costo.
        var fundaSinCosto = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);
        var delMostrador = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, "352099001761481", "550000.50", null);
        await OkAsync(admin.PostAsJsonAsync(
            "/api/v1/mostrador/ventas",
            new RegistrarVentaRequest(
                [new ItemDeVentaRequest(fundaSinCosto, 2)], "efectivo", Celulares: [new CelularDeVentaRequest(delMostrador, 870_000m, "30_dias")])));
        var (_, templado) = await AyudasCompras.ProductoConVarianteAsync(admin, "Templado sin costo", stockInicial: 5);
        await AyudasFinanzas.VentaMostradorAsync(admin, templado, 2, "efectivo");
        await OkAsync(AyudasFinanzas.AnularMostradorAsync(admin, (await AyudasFinanzas.VentaMostradorAsync(admin, templado, 1, "efectivo")).Id));
        await AyudasFinanzas.VenderCelularAsync(api, admin, await IphoneAsync(admin, ImeiAMano, 600_000.75m), 580_000m, "efectivo");
        var sinCosto = await IphoneAsync(admin, ImeiDelPedido, null);
        await AyudasFinanzas.VenderCelularAsync(api, admin, sinCosto, 880_000m, "efectivo");
        await OkAsync(admin.PostAsJsonAsync($"{AyudasFinanzas.Ruta}/gastos", new RegistrarGastoRequest(
            dias[1], await AyudasFinanzas.CuentaIdAsync(api, "efectivo"), CategoriasDeGasto.Servicios, 15_000m, "Luz")));

        // Día 3, por la web: iPhone sin costo y funda con costo, cobrado de menos; y al revés, cobrado de más.
        var fundaConCosto = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin, 9_000m);
        var ana = await CompraDeIphonesEndpointTests.CompradorAsync(api, "uid-ana");
        foreach (var (iphone, funda, cobrado) in new[]
                 {
                     (await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, "356938035643809", null, null), fundaConCosto, 860_000.50m),
                     (await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, "490154203237518", "600000", null), fundaSinCosto, 880_000m),
                 })
        {
            await CompraDeIphonesEndpointTests.PonerEnElCarritoAsync(ana, [funda], iphone);
            var pedido = await CompraDeIphonesEndpointTests.PedidoAsync(await CompraDeIphonesEndpointTests.PedirAsync(ana, 875_000m, [iphone]));
            await OkAsync(admin.PostAsJsonAsync(
                $"/api/v1/pedidos/{pedido.Id}/estado",
                new CambiarEstadoPedidoRequest("entregado", null, cobrado, "mercado_pago", [new GarantiaDeCelularRequest(iphone, "30_dias")])));
        }

        await AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            var (uno, dos, tres) = (Hora(dias[0], 12, 0), Hora(dias[1], 12, 0), Hora(dias[2], 12, 0));
            Assert.Equal(1, await db.MovimientosStock
                .Where(m => m.VarianteId == bateria && m.Tipo == TiposDeMovimientoDeStock.ConsumoReparacion)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.CostoUnitario, (decimal?)null)));
            await db.OrdenesReparacion.ExecuteUpdateAsync(s => s.SetProperty(o => o.EntregadoEn, uno));
            await db.VentasMostrador.ExecuteUpdateAsync(s => s.SetProperty(v => v.RegistradaEn, dos));
            await db.VentasCelular.Where(v => v.PedidoId == null).ExecuteUpdateAsync(s => s.SetProperty(v => v.VendidaEn, dos));
            await db.VentasCelular.Where(v => v.PedidoId != null).ExecuteUpdateAsync(s => s.SetProperty(v => v.VendidaEn, tres));
            return await db.PedidosTienda.ExecuteUpdateAsync(s => s.SetProperty(p => p.EntregadoEn, tres));
        });

        var resumen = await AssertCoincidenAsync(admin, dias[0], hoy);

        Assert.Equal(new MontosPorFuenteDto(125_000m, 1_460_000m, 940_000m, 1_740_000.50m, 4_265_000.50m), resumen.Ventas);
        Assert.Equal(new MontosPorFuenteDto(15_000.25m, 600_000.75m, 550_000.50m, 609_000m, 1_774_001.50m), resumen.CostoDeLoVendido);
        Assert.Equal(new MontosPorFuenteDto(60_000m, 880_000m, 70_000m, 875_000m, 1_885_000m), resumen.SinCostoPorFuente);
        Assert.Equal(new SinCostoDto(6, 1_885_000m), resumen.SinCosto);
        Assert.Equal((605_999m, 590_999m), (resumen.GananciaBruta, resumen.GananciaNeta));
        Assert.Equal(new VentasAnuladasDto(1, 10_000m), resumen.VentasAnuladas);
        Assert.Equal([49_999.75m, 284_998.75m, 256_000.50m, 0m], resumen.SerieDiaria.Select(d => d.GananciaNeta));
        Assert.Equal(new VentasSinCostoDto(5, 1_825_000m), (await PeriodoAsync(admin, "todas", dias[0], hoy)).SinCosto);

        // Día por día, la serie del período dice lo mismo que cada día suelto.
        foreach (var dia in resumen.SerieDiaria)
        {
            var suelto = await AssertCoincidenAsync(admin, dia.Fecha, dia.Fecha);
            Assert.Equal(dia, Assert.Single(suelto.SerieDiaria));
            Assert.Equal(dia.GananciaNeta, suelto.GananciaNeta);
        }

        // Recalcular la ganancia del celular pasa sus 880.000 de "sin costo" a la cuenta, en las dos.
        await OkAsync(admin.PutAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/{sinCosto}/costo", new CambiarCostoCompraRequest(700_000.10m)));
        await OkAsync(admin.PostAsJsonAsync(
            $"{AyudasFinanzas.RutaCelulares}/{sinCosto}/venta/recalcular-ganancia", new RecalcularGananciaRequest(700_000.10m)));
        var despues = await AssertCoincidenAsync(admin, dias[0], hoy);
        Assert.Equal((resumen.Ventas, new SinCostoDto(5, 1_005_000m)), (despues.Ventas, despues.SinCosto));
        Assert.Equal(resumen.GananciaBruta + 179_999.90m, despues.GananciaBruta);
        await AssertCoincidenAsync(admin, dias[1], dias[1]);
    }

    private static List<string> Campos(JsonElement objeto) => objeto.EnumerateObject().Select(p => p.Name).ToList();

    [Fact]
    public async Task Las_ventas_de_las_23_30_y_las_00_10_caen_en_su_dia_de_Argentina()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda transparente", stockInicial: 10, costo: 4_000m);
        var tarde = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 1, "efectivo");
        var madrugada = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 2, "efectivo");
        var ventaCelular = await AyudasFinanzas.VenderCelularAsync(
            api, admin, await IphoneAsync(admin, ImeiAMano, 600_000m), 900_000m, "efectivo");
        var pedido = await PedidoConIphoneAsync(api, admin, cobrado: 950_000m);
        var siguiente = Dia.AddDays(1);
        await MoverMostradorAsync(api, tarde.Id, Hora(Dia, 23, 30));
        await MoverMostradorAsync(api, madrugada.Id, Hora(siguiente, 0, 10));
        await MoverCelularAsync(api, ventaCelular, Hora(siguiente, 0, 10));
        await MoverPedidoAsync(api, pedido.Id, Hora(Dia, 23, 30));

        // A igual hora, por fuente.
        Assert.Equal([tarde.Id, pedido.Id], (await DelDiaAsync(admin, "todas", Dia)).Ventas.Select(v => v.Id));
        Assert.Equal([madrugada.Id, ventaCelular], (await DelDiaAsync(admin, "todas", siguiente)).Ventas.Select(v => v.Id));
        Assert.Empty((await DelDiaAsync(admin, "web", siguiente)).Ventas);

        var periodo = await PeriodoAsync(admin, "todas", Dia, siguiente);
        Assert.Equal(
            [new DiaDeVentasDto(Dia, 10_000m, 950_000m, 387_999.50m, 2, 0), new DiaDeVentasDto(siguiente, 920_000m, 0m, 312_000m, 2, 0)],
            periodo.SerieDiaria);
        await AssertLosDiasSumanElPeriodoAsync(admin, periodo);
        Assert.Equal(960_000m, (await PeriodoAsync(admin, "todas", Dia, Dia)).Vendido);
        Assert.Equal(920_000m, (await PeriodoAsync(admin, "todas", siguiente, siguiente)).Vendido);

        // El resumen reparte igual los días.
        var resumen = (await admin.GetFromJsonAsync<ResumenFinancieroDto>(
            $"{AyudasFinanzas.Ruta}/resumen?desde={Texto(Dia)}&hasta={Texto(siguiente)}"))!;
        Assert.Equal(resumen.SerieDiaria.Select(d => d.Ventas), periodo.SerieDiaria.Select(d => d.VendidoLocales + d.VendidoWeb));
    }

    [Fact]
    public async Task Canal_y_rango_invalidos_dan_400_y_exige_finanzas_ver()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        foreach (var (consulta, codigo) in new[]
                 {
                     ("?desde=2026-12-01&hasta=2026-12-02&canal=reparacion", "canal_invalido"),
                     ("", "rango_obligatorio"),
                     ("?desde=2026-12-01&canal=web", "rango_obligatorio"),
                     ("?desde=2026-12-10&hasta=2026-12-09", "rango_invalido"),
                     ("?desde=2025-12-01&hasta=2026-12-02", "rango_demasiado_largo"),
                     ("/dia?fecha=2026-12-01&canal=mostrador", "canal_invalido"),
                     ("/dia", "rango_obligatorio"),
                     ("/dia?canal=web", "rango_obligatorio"),
                 })
        {
            var respuesta = await admin.GetAsync(Ruta + consulta);
            Assert.Equal((consulta, HttpStatusCode.BadRequest), (consulta, respuesta.StatusCode));
            Assert.Equal(codigo, await AyudasCompras.CodigoAsync(respuesta));
        }

        var sinPermiso = await AyudasCompras.UsuarioConPermisosAsync(api, "caja@x.com", Permisos.CajaOperar, Permisos.PedidosVer);
        var conPermiso = await AyudasCompras.UsuarioConPermisosAsync(api, "ver@x.com", Permisos.FinanzasVer);
        foreach (var ruta in new[] { $"{Ruta}?desde=2025-12-02&hasta=2026-12-02", $"{Ruta}/dia?fecha=2026-12-01&canal=locales" })
        {
            Assert.Equal(HttpStatusCode.OK, (await conPermiso.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinPermiso.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(ruta)).StatusCode);
        }
    }
}
