using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Finanzas.Gastos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// S33 (resumen y ganancias, ADR-0002) y S34 backend (CSV del libro): datos armados por la API (reparaciones con repuestos
/// del stock, celular con seña y costo, mostrador con una anulada, pedido web, compra pagada, gastos, retiro,
/// transferencia y un conteo en el que sobró plata) y cifras exactas del resumen y del archivo. Costo en las líneas de
/// mostrador y de pedidos web (migración <c>CostoEnLineasDeVenta</c>).
/// </summary>
public class ResumenFinancieroEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasFinanzas.Ruta;
    private const string RutaCuenta = "/api/v1/mi-cuenta";

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    /// <summary>Límites altos: todas las solicitudes de la prueba salen de la misma "IP" (como las pruebas de pedidos).</summary>
    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["CatalogoPublico:FotosPorMinutoPorIp"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
        ["Pedidos:PedidosPorMinutoPorIp"] = "10000",
    };

    /// <summary>Ayer, hoy y mañana de Argentina: la prueba no depende de cruzar la medianoche.</summary>
    private static (DateOnly Desde, DateOnly Hasta) Rango()
    {
        var hoy = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime);
        return (hoy.AddDays(-1), hoy.AddDays(1));
    }

    private static string Dia(DateOnly dia) => dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static async Task<T> CreadoAsync<T>(Task<HttpResponseMessage> solicitud)
    {
        var respuesta = await solicitud;
        Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task Ok(Task<HttpResponseMessage> solicitud)
    {
        var respuesta = await solicitud;
        Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
    }

    /// <summary>Reparación con repuestos del stock (consumidos al terminar) entregada con ese cobro; devuelve la orden.</summary>
    internal static async Task<Guid> ReparacionConRepuestosAsync(HttpClient admin, Guid[] variantes, decimal monto, string metodo)
    {
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "diagnosticando");
        await Ok(admin.PostAsJsonAsync(
            $"{AyudasOrdenes.Ruta}/{orden.Id}/presupuestos",
            new CrearVersionPresupuestoRequest(
                [.. variantes.Select(v => new ItemPresupuestoRequest(null, "repuesto", 0m, VarianteId: v))], true)));
        await Ok(AyudasOrdenes.ResponderAsync(admin, orden.Id, true));
        await Ok(AyudasOrdenes.TerminarAsync(admin, orden.Id));
        await Ok(AyudasOrdenes.EntregarAsync(admin, orden.Id, "30_dias", monto, metodo));
        return orden.Id;
    }

    /// <summary>
    /// Pedido web de 2 unidades a $ 25.000 (total 50.000) de un producto nuevo publicado (<paramref name="nombre"/>, con
    /// ese <paramref name="costo"/> y 5 de stock), hecho por la cuenta de cliente "uid-ana". Si
    /// <paramref name="cobrado"/> tiene valor se entrega cobrando ese monto con <paramref name="metodo"/>; si no, queda
    /// pendiente.
    /// </summary>
    internal static async Task<(Guid PedidoId, Guid VarianteId)> PedidoWebAsync(
        TestApi api, HttpClient admin, string nombre, decimal? costo, decimal? cobrado, string metodo = "mercado_pago")
    {
        var producto = await CreadoAsync<ProductoDto>(admin.PostAsJsonAsync(
            "/api/v1/accesorios", new ProductoRequest("funda", nombre, "Apple", null, [])));
        var conVariante = await CreadoAsync<ProductoDto>(admin.PostAsJsonAsync(
            $"/api/v1/accesorios/{producto.Id}/variantes", new AgregarVarianteRequest("Negro", null, 25_000m, costo, 0, 5)));
        var varianteId = conVariante.Variantes.Single().Id;
        using (var contenido = new MultipartFormDataContent())
        {
            var archivo = new ByteArrayContent(Jpeg);
            archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            contenido.Add(archivo, "foto", "funda.jpg");
            await Ok(admin.PostAsync($"/api/v1/accesorios/{producto.Id}/fotos", contenido));
        }

        await Ok(admin.PostAsJsonAsync($"/api/v1/accesorios/{producto.Id}/estado", new CambiarEstadoProductoRequest("publicado")));

        var cliente = api.Cliente(TestApi.CrearToken("uid-ana", "uid-ana@x.com"));
        await Ok(cliente.GetAsync("/api/v1/sesion"));
        await Ok(cliente.PutAsJsonAsync(
            $"{RutaCuenta}/perfil", new PerfilRequest("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe")));
        await Ok(cliente.PutAsJsonAsync($"{RutaCuenta}/carrito", new CarritoRequest([new ItemDeCarritoRequest(varianteId, 2)])));
        var pedido = await CreadoAsync<PedidoDto>(cliente.PostAsJsonAsync(
            $"{RutaCuenta}/pedidos", new CrearPedidoRequest("retiro", null, "Paso el lunes", 50_000m)));

        if (cobrado is { } monto)
        {
            await EntregarPedidoAsync(admin, pedido.Id, monto, metodo);
        }

        return (pedido.Id, varianteId);
    }

    private static Task EntregarPedidoAsync(HttpClient admin, Guid pedidoId, decimal cobrado, string metodo) =>
        Ok(admin.PostAsJsonAsync($"/api/v1/pedidos/{pedidoId}/estado", new CambiarEstadoPedidoRequest("entregado", null, cobrado, metodo)));

    /// <summary>
    /// Arma un período completo por la API. Ventas: reparaciones 45.000 (repuesto de 15.000) + 20.000 (sin repuesto del
    /// stock); celular 900.000 (costo 600.000 + gasto 20.000, seña 100.000 aplicada); mostrador 20.000 (más una de 10.000
    /// anulada), con costo 4.000 por unidad copiado en la línea; pedido web cobrado 48.500 (total 50.000), 2 unidades con
    /// costo 9.000 copiado al entregar. Otra seña de 50.000 sin venta. Compra pagada 20.000. Gastos:
    /// Alquiler 100.000 (banco), Servicios 15.000 y uno de Insumos 3.000 anulado (efectivo). Retiro 50.000. Transferencia
    /// 10.000 de efectivo a banco. Se contó 0 al empezar y al final sobraron 700.
    /// </summary>
    private static async Task ArmarPeriodoAsync(TestApi api, HttpClient admin)
    {
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");
        await AyudasFinanzas.ContarAsync(admin, 0m, 0m);

        // Reparaciones.
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 3, 15_000m);
        await ReparacionConRepuestosAsync(admin, [pantalla], 45_000m, "efectivo");
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 20_000m, "tarjeta_debito");

        // Celular con costo y gasto, reservado con seña y vendido; otro solo reservado.
        var celular = await AyudasFinanzas.CelularDisponibleAsync(admin, "355260181590838");
        await Ok(admin.PutAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/{celular.Id}/costo", new CambiarCostoCompraRequest(600_000m)));
        await Ok(admin.PostAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/{celular.Id}/gastos", new AgregarGastoRequest("Batería original", 20_000m)));
        await AyudasFinanzas.ReservarAsync(admin, celular.Id, 100_000m, "efectivo");
        await AyudasFinanzas.VenderCelularAsync(api, admin, celular.Id, 900_000m, "transferencia_bancaria");
        var otro = await AyudasFinanzas.CelularDisponibleAsync(admin, "350166131860913");
        await AyudasFinanzas.ReservarAsync(admin, otro.Id, 50_000m, "mercado_pago");

        // Mostrador: una venta y otra anulada.
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda transparente", stockInicial: 10, costo: 4_000m);
        await AyudasFinanzas.VentaMostradorAsync(admin, funda, 2, "efectivo");
        var anulada = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 1, "efectivo");
        await Ok(AyudasFinanzas.AnularMostradorAsync(admin, anulada.Id));

        await PedidoWebAsync(api, admin, "Funda de silicona MagSafe", 9_000m, 48_500m);

        // Compra de mercadería pagada desde el banco: egreso, no gasto.
        var proveedor = await AyudasCompras.ProveedorAsync(admin, "Distribuidora Rosario");
        await Ok(admin.PostAsJsonAsync(
            AyudasCompras.RutaCompras,
            new RegistrarCompraRequest(proveedor, [new ItemDeCompraRequest(funda, 5, 4_000m)], CuentaPagoId: banco)));

        // Gastos (uno anulado), retiro y transferencia.
        await CreadoAsync<EgresoManualDto>(admin.PostAsJsonAsync(
            $"{Ruta}/gastos", new RegistrarGastoRequest(null, banco, CategoriasDeGasto.Alquiler, 100_000m, "Alquiler; diciembre \"local\"")));
        await CreadoAsync<EgresoManualDto>(admin.PostAsJsonAsync(
            $"{Ruta}/gastos", new RegistrarGastoRequest(null, efectivo, CategoriasDeGasto.Servicios, 15_000m, "Luz")));
        var insumos = await CreadoAsync<EgresoManualDto>(admin.PostAsJsonAsync(
            $"{Ruta}/gastos", new RegistrarGastoRequest(null, efectivo, CategoriasDeGasto.Insumos, 3_000m, "Alcohol isopropílico")));
        await Ok(admin.PostAsJsonAsync($"{Ruta}/gastos/{insumos.Id}/anular", new AnularEgresoManualRequest("Cargado dos veces")));
        await CreadoAsync<EgresoManualDto>(admin.PostAsJsonAsync(
            $"{Ruta}/retiros", new RegistrarRetiroRequest(null, efectivo, 50_000m, "Retiro del dueño")));
        await Ok(admin.PostAsJsonAsync(
            $"{Ruta}/transferencias", new RegistrarTransferenciaRequest(efectivo, banco, 10_000m, "Depósito")));

        // Sobraron 700.
        await AyudasFinanzas.ContarAsync(admin, 90_700m, 90_000m, "Vuelto de más");
    }

    [Fact]
    public async Task El_resumen_da_las_cifras_exactas_sin_doble_conteo()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        await ArmarPeriodoAsync(api, admin);
        var (desde, hasta) = Rango();

        var respuesta = await admin.GetAsync($"{Ruta}/resumen?desde={Dia(desde)}&hasta={Dia(hasta)}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var texto = await respuesta.Content.ReadAsStringAsync();
        var resumen = JsonSerializer.Deserialize<ResumenFinancieroDto>(texto, JsonSerializerOptions.Web)!;

        Assert.Equal((desde, hasta), (resumen.Desde, resumen.Hasta));
        // La seña aplicada está dentro de los 900.000 del celular; la otra seña (50.000) no es venta.
        Assert.Equal(new MontosPorFuenteDto(65_000m, 900_000m, 20_000m, 48_500m, 1_033_500m), resumen.Ventas);
        Assert.Equal(new VentasAnuladasDto(1, 10_000m), resumen.VentasAnuladas);
        // Costo: el repuesto consumido, el celular y el costo copiado en las líneas de mostrador (2 × 4.000; la anulada no
        // cuenta) y del pedido web (2 × 9.000); la compra de 20.000 no entra.
        Assert.Equal(new MontosPorFuenteDto(15_000m, 620_000m, 8_000m, 18_000m, 661_000m), resumen.CostoDeLoVendido);
        Assert.Equal(372_500m, resumen.GananciaBruta);
        Assert.Equal(115_000m, resumen.GastosOperativos.Total);
        Assert.Equal(
            [new GastoPorCategoriaDto(CategoriasDeGasto.Alquiler, 100_000m), new GastoPorCategoriaDto(CategoriasDeGasto.Servicios, 15_000m)],
            resumen.GastosOperativos.PorCategoria);
        Assert.Equal(257_500m, resumen.GananciaNeta); // el retiro no resta
        Assert.Equal((50_000m, 700m), (resumen.Retiros, resumen.AjustesDeCaja));

        Assert.Equal(
            [
                ("efectivo", 178_700m, 88_000m, 90_700m),
                ("banco", 830_000m, 120_000m, 710_000m),
                ("mercado_pago", 98_500m, 0m, 98_500m),
            ],
            resumen.Cuentas.Select(c => (c.Codigo, c.Ingresos, c.Egresos, c.SaldoActual)).ToList());

        // Todas las líneas vendidas tienen costo: no hay advertencias.
        Assert.Empty(resumen.Advertencias);
        Assert.Equal((new SinCostoDto(0, 0m), new MontosPorFuenteDto(0m, 0m, 0m, 0m, 0m)), (resumen.SinCosto, resumen.SinCostoPorFuente));

        Assert.Equal([desde, desde.AddDays(1), hasta], resumen.SerieDiaria.Select(d => d.Fecha).ToList());
        Assert.Equal(
            (1_033_500m, 115_000m, 257_500m),
            (resumen.SerieDiaria.Sum(d => d.Ventas), resumen.SerieDiaria.Sum(d => d.Gastos), resumen.SerieDiaria.Sum(d => d.GananciaNeta)));

        // Nombres de los campos del contrato JSON.
        var json = JsonSerializer.Deserialize<JsonElement>(texto);
        Assert.Equal(
            ["desde", "hasta", "ventas", "ventasAnuladas", "costoDeLoVendido", "gananciaBruta", "gastosOperativos", "gananciaNeta",
             "retiros", "ajustesDeCaja", "cuentas", "serieDiaria", "advertencias", "sinCosto", "sinCostoPorFuente",
             "pusisteEnEquipos", "hayMovimientosOcultos"],
            json.EnumerateObject().Select(p => p.Name).ToList());
        Assert.Equal(Dia(desde), json.GetProperty("serieDiaria")[0].GetProperty("fecha").GetString());
        Assert.Equal(1_033_500m, json.GetProperty("ventas").GetProperty("total").GetDecimal());
        Assert.Equal(48_500m, json.GetProperty("ventas").GetProperty("pedidosWeb").GetDecimal());
        Assert.Equal(["cantidad", "monto"], json.GetProperty("sinCosto").EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            json.GetProperty("ventas").EnumerateObject().Select(p => p.Name),
            json.GetProperty("sinCostoPorFuente").EnumerateObject().Select(p => p.Name));

        // Un período sin operaciones: todo en cero, pero el saldo actual de las cuentas es el de hoy.
        var vacio = (await admin.GetFromJsonAsync<ResumenFinancieroDto>($"{Ruta}/resumen?desde={Dia(desde.AddDays(-30))}&hasta={Dia(desde.AddDays(-30))}"))!;
        Assert.Equal((0m, 0m, 0m, 0m), (vacio.Ventas.Total, vacio.GananciaBruta, vacio.GananciaNeta, vacio.Retiros));
        Assert.Empty(vacio.Advertencias);
        Assert.Equal([90_700m, 710_000m, 98_500m], vacio.Cuentas.Select(c => c.SaldoActual).ToList());
        Assert.All(vacio.Cuentas, c => Assert.Equal((0m, 0m), (c.Ingresos, c.Egresos)));
    }

    [Fact]
    public async Task Mostrador_y_pedido_web_copian_el_costo_al_vender_o_entregar_sin_exponerlo_y_solo_advierten_lo_sin_costo()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var proveedor = await AyudasCompras.ProveedorAsync(admin, "Distribuidora Rosario");
        var (desde, hasta) = Rango();

        // Mostrador: 3 unidades a costo 4.000; una compra cambia el promedio a (7 × 4.000 + 10 × 6.000) / 17 = 5.176,47 y
        // la línea ya vendida no cambia; la venta siguiente copia el nuevo promedio. Una variante sin costo queda en null.
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda transparente", stockInicial: 10, costo: 4_000m);
        var (_, sinCosto) = await AyudasCompras.ProductoConVarianteAsync(admin, "Templado sin costo", stockInicial: 5);
        var primera = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 3, "efectivo");
        Assert.Equal(HttpStatusCode.Created, (await AyudasCompras.ComprarAsync(admin, proveedor, (funda, 10, 6_000m))).StatusCode);
        var segunda = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 1, "efectivo");
        var tercera = await AyudasFinanzas.VentaMostradorAsync(admin, sinCosto, 2, "efectivo");
        var costos = await AyudasCompras.EnLaBaseAsync(api, db => db.VentasMostrador.AsNoTracking()
            .ToDictionaryAsync(v => v.Id, v => v.Items.Single().CostoUnitario));
        Assert.Equal(((decimal?)4_000m, (decimal?)5_176.47m, (decimal?)null), (costos[primera.Id], costos[segunda.Id], costos[tercera.Id]));

        // Pedido web: pendiente no tiene costo; el costo se copia al ENTREGAR (cuando se descuenta el stock), con el
        // promedio de ese momento: (5 × 9.000 + 5 × 11.000) / 10 = 10.000.
        var (pedidoId, varianteDelPedido) = await PedidoWebAsync(api, admin, "Funda de silicona MagSafe", 9_000m, cobrado: null);
        Task<IReadOnlyList<decimal?>> CostosDelPedidoAsync() => AyudasCompras.EnLaBaseAsync(api, async db =>
            (IReadOnlyList<decimal?>)(await db.PedidosTienda.AsNoTracking().SingleAsync(p => p.Id == pedidoId))
                .Items.Select(i => i.CostoUnitario).ToList());
        Assert.Equal(new decimal?[] { null }, await CostosDelPedidoAsync());
        Assert.Equal(
            HttpStatusCode.Created, (await AyudasCompras.ComprarAsync(admin, proveedor, (varianteDelPedido, 5, 11_000m))).StatusCode);
        await EntregarPedidoAsync(admin, pedidoId, 48_500m, "efectivo");
        Assert.Equal(new decimal?[] { 10_000m }, await CostosDelPedidoAsync());

        // El costo es interno: no viaja en la venta, en el pedido del panel ni en el del cliente.
        var cliente = api.Cliente(TestApi.CrearToken("uid-ana", "uid-ana@x.com"));
        foreach (var texto in new[]
                 {
                     await admin.GetStringAsync($"/api/v1/mostrador/ventas/{primera.Id}"),
                     await admin.GetStringAsync($"/api/v1/pedidos/{pedidoId}"),
                     await cliente.GetStringAsync($"{RutaCuenta}/pedidos/{pedidoId}"),
                 })
        {
            Assert.DoesNotContain("costo", texto, StringComparison.OrdinalIgnoreCase);
        }

        // Resumen: mostrador 3 + 1 + 2 unidades a 10.000; costo 3 × 4.000 + 5.176,47 (la línea sin costo va
        // aparte por sus 20.000 y se advierte); pedido web 48.500 con costo 2 × 10.000, sin advertencia.
        var resumen = (await admin.GetFromJsonAsync<ResumenFinancieroDto>($"{Ruta}/resumen?desde={Dia(desde)}&hasta={Dia(hasta)}"))!;
        Assert.Equal(new MontosPorFuenteDto(0m, 0m, 60_000m, 48_500m, 108_500m), resumen.Ventas);
        Assert.Equal(new MontosPorFuenteDto(0m, 0m, 17_176.47m, 20_000m, 37_176.47m), resumen.CostoDeLoVendido);
        Assert.Equal((51_323.53m, 51_323.53m), (resumen.GananciaBruta, resumen.GananciaNeta));
        Assert.Equal((new SinCostoDto(1, 20_000m), 20_000m), (resumen.SinCosto, resumen.SinCostoPorFuente.Mostrador));
        var advertencia = Assert.Single(resumen.Advertencias);
        Assert.Equal(("costo_faltante", OrigenesDeMovimientoDeDinero.Mostrador, 1), (advertencia.Codigo, advertencia.Fuente, advertencia.Cantidad));
    }

    [Fact]
    public async Task El_csv_del_libro_lleva_bom_separador_punto_y_coma_coma_decimal_y_escapa_los_textos()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        await ArmarPeriodoAsync(api, admin);
        var (desde, hasta) = Rango();
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");

        var respuesta = await admin.GetAsync($"{Ruta}/movimientos/exportar?desde={Dia(desde)}&hasta={Dia(hasta)}&cuentaId={banco}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("text/csv", respuesta.Content.Headers.ContentType!.MediaType);
        Assert.Equal("utf-8", respuesta.Content.Headers.ContentType.CharSet);
        var nombre = $"Punto iOS - plata del {desde:dd-MM-yyyy} al {hasta:dd-MM-yyyy}.csv";
        Assert.Equal(nombre, respuesta.Content.Headers.ContentDisposition!.FileName?.Trim('"'));
        Assert.Equal(nombre, respuesta.Content.Headers.ContentDisposition.FileNameStar);
        // El navegador solo deja leer ese nombre desde el panel (otro origen) si CORS expone el encabezado.
        var cors = api.Servicios.GetRequiredService<IOptions<CorsOptions>>().Value;
        Assert.Contains("Content-Disposition", cors.GetPolicy(cors.DefaultPolicyName)!.ExposedHeaders);
        var bytes = await respuesta.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var lineas = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n");
        Assert.Equal("Fecha;Cuenta;Tipo;Origen;Categoría;Descripción;Entró;Salió", lineas[0]);
        Assert.Equal("", lineas[^1]);
        var filas = lineas[1..^1];
        Assert.Equal(5, filas.Length); // reparación con débito, saldo del celular, compra, alquiler y transferencia
        Assert.All(filas, f => Assert.Matches(@"^\d{2}/\d{2}/\d{4} \d{2}:\d{2};Banco;", f));
        // Del más viejo al más nuevo; la descripción es la del libro (la del alquiler, con "; y comillas, va escapada).
        var libro = await AyudasCompras.EnLaBaseAsync(api, db => db.MovimientosDeDinero.AsNoTracking()
            .Where(m => m.CuentaId == banco).OrderBy(m => m.Fecha).ThenBy(m => m.Id).ToListAsync());
        Assert.Equal(
            [
                (OrigenesDeMovimientoDeDinero.Reparacion, TiposDeMovimientoDeDinero.Ingreso, 20_000m),
                (OrigenesDeMovimientoDeDinero.VentaCelular, TiposDeMovimientoDeDinero.Ingreso, 800_000m),
                (OrigenesDeMovimientoDeDinero.Compra, TiposDeMovimientoDeDinero.Egreso, 20_000m),
                (OrigenesDeMovimientoDeDinero.Gasto, TiposDeMovimientoDeDinero.Egreso, 100_000m),
                (OrigenesDeMovimientoDeDinero.Transferencia, TiposDeMovimientoDeDinero.Ingreso, 10_000m),
            ],
            libro.Select(m => (m.Origen, m.Tipo, m.Monto)).ToList());
        Assert.Equal(
            [
                $"Banco;Entró;Reparación;Reparación;{libro[0].Descripcion};20000,00;",
                $"Banco;Entró;Venta de celular;Venta celular;{libro[1].Descripcion};800000,00;",
                $"Banco;Salió;Compra;Mercadería;{libro[2].Descripcion};;20000,00",
                "Banco;Salió;Gasto;Alquiler;\"Alquiler; diciembre \"\"local\"\"\";;100000,00",
                "Banco;Entró;Transferencia;Transferencia;Depósito;10000,00;",
            ],
            filas.Select(f => f[17..]).ToList());
        Assert.All(libro.Take(3), m => Assert.DoesNotContain(';', m.Descripcion ?? string.Empty));

        // La fecha va en hora de Argentina: la del primer movimiento del libro, con el formato dd/MM/yyyy HH:mm.
        var primero = await AyudasCompras.EnLaBaseAsync(api, db => db.MovimientosDeDinero.AsNoTracking()
            .Where(m => m.CuentaId == banco).OrderBy(m => m.Fecha).ThenBy(m => m.Id).Select(m => m.Fecha).FirstAsync());
        Assert.Equal(
            primero.ToOffset(TimeSpan.FromHours(-3)).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
            filas[0][..16]);

        // Sin cuenta: todo el libro del período (una fila por movimiento).
        var todo = await admin.GetByteArrayAsync($"{Ruta}/movimientos/exportar?desde={Dia(desde)}&hasta={Dia(hasta)}");
        var total = await AyudasCompras.EnLaBaseAsync(api, db => db.MovimientosDeDinero.CountAsync());
        Assert.Equal(total + 2, Encoding.UTF8.GetString(todo, 3, todo.Length - 3).Split("\r\n").Length);
    }

    [Fact]
    public async Task Rango_obligatorio_ordenado_y_de_hasta_366_dias_y_exige_finanzas_ver()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        foreach (var ruta in new[] { $"{Ruta}/resumen", $"{Ruta}/movimientos/exportar" })
        {
            foreach (var (consulta, codigo) in new[]
                     {
                         ("", "rango_obligatorio"),
                         ("?desde=2026-12-01", "rango_obligatorio"),
                         ("?desde=2026-12-10&hasta=2026-12-09", "rango_invalido"),
                         ("?desde=2025-12-01&hasta=2026-12-02", "rango_demasiado_largo"),
                     })
            {
                var respuesta = await admin.GetAsync(ruta + consulta);
                Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
                Assert.Equal(codigo, await AyudasCompras.CodigoAsync(respuesta));
            }

            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{ruta}?desde=2025-12-02&hasta=2026-12-02")).StatusCode);

            var sinPermiso = await AyudasCompras.UsuarioConPermisosAsync(api, $"caja{ruta.Length}@x.com", Permisos.CajaOperar);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinPermiso.GetAsync($"{ruta}?desde=2026-12-01&hasta=2026-12-01")).StatusCode);
        }

        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        Assert.Equal(HttpStatusCode.OK, (await gestion.GetAsync($"{Ruta}/resumen?desde=2026-12-01&hasta=2026-12-01")).StatusCode);
    }
}
