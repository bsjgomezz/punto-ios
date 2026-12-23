using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Finanzas.Ventas;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Cargar el costo de un celular ya vendido y recalcular su ganancia, contra PostgreSQL real: Ventas y el resumen cambian
/// igual en el día de la venta, el libro y la caja no se mueven, y dos personas a la vez nunca dejan una cifra que nadie vio.
/// </summary>
public class RecalcularGananciaEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Celulares = AyudasFinanzas.RutaCelulares;
    private const string Finanzas = AyudasFinanzas.Ruta;
    private const string Nombre = "iPhone 13 128 GB Azul";

    private static readonly string[] Imeis = ["355260181590838", "350166131860913", "353909960308240"];
    private static readonly DateOnly Dia = new(2026, 12, 10);

    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["CatalogoPublico:FotosPorMinutoPorIp"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
        ["Pedidos:PedidosPorMinutoPorIp"] = "10000",
    };

    private static async Task<HttpResponseMessage> OkAsync(Task<HttpResponseMessage> solicitud)
    {
        var respuesta = await solicitud;
        Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return respuesta;
    }

    private static Task<HttpResponseMessage> CostoAsync(HttpClient http, Guid id, decimal? costo) =>
        http.PutAsJsonAsync($"{Celulares}/{id}/costo", new CambiarCostoCompraRequest(costo));

    private static Task<HttpResponseMessage> GastoAsync(HttpClient http, Guid id, decimal monto) =>
        http.PostAsJsonAsync($"{Celulares}/{id}/gastos", new AgregarGastoRequest("Batería", monto));

    private static Task<HttpResponseMessage> RecalcularAsync(HttpClient http, Guid id, decimal? visto) =>
        http.PostAsJsonAsync($"{Celulares}/{id}/venta/recalcular-ganancia", new RecalcularGananciaRequest(visto));

    private static async Task AssertConflictoAsync(string codigo, HttpResponseMessage respuesta) =>
        Assert.Equal((HttpStatusCode.Conflict, codigo), (respuesta.StatusCode, await AyudasCompras.CodigoAsync(respuesta)));

    private static Task<VentaDeCelular> VentaAsync(TestApi api, Guid celularId) =>
        AyudasCompras.EnLaBaseAsync(api, db => db.VentasCelular.AsNoTracking().SingleAsync(v => v.CelularId == celularId));

    /// <summary>Celular vendido a mano a $ 880.000 (la lista decía 900.000), sin costo cargado.</summary>
    private static async Task<Guid> VendidoAManoAsync(TestApi api, HttpClient admin, string imei)
    {
        var id = (await AyudasFinanzas.CelularDisponibleAsync(admin, imei)).Id;
        await AyudasFinanzas.VenderCelularAsync(api, admin, id, 880_000m, "efectivo");
        return id;
    }

    /// <summary>Pedido web de dos iPhones de $ 900.000 sin costo cargado, entregado cobrando 1.800.000.</summary>
    private static async Task<(Guid PedidoId, Guid[] Iphones)> PedidoDeDosAsync(TestApi api, HttpClient admin)
    {
        Guid[] iphones =
        [
            (await AyudasFinanzas.CelularDisponibleAsync(admin, Imeis[1])).Id,
            (await AyudasFinanzas.CelularDisponibleAsync(admin, Imeis[2])).Id,
        ];
        var ana = api.Cliente(TestApi.CrearToken("uid-ana", "uid-ana@x.com"));
        await OkAsync(ana.GetAsync("/api/v1/sesion"));
        await OkAsync(ana.PutAsJsonAsync(
            "/api/v1/mi-cuenta/perfil", new PerfilRequest("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe")));
        await OkAsync(ana.PutAsJsonAsync("/api/v1/mi-cuenta/carrito", new CarritoRequest([], [.. iphones])));
        var pedido = (await (await OkAsync(ana.PostAsJsonAsync(
            "/api/v1/mi-cuenta/pedidos",
            new CrearPedidoRequest("retiro", null, null, 1_800_000m, "whatsapp", [.. iphones])))).Content.ReadFromJsonAsync<PedidoDto>())!;
        await OkAsync(admin.PostAsJsonAsync(
            $"/api/v1/pedidos/{pedido.Id}/estado",
            new CambiarEstadoPedidoRequest(
                "entregado", null, 1_800_000m, "mercado_pago", iphones.Select(i => new GarantiaDeCelularRequest(i, "30_dias")).ToList())));
        return (pedido.Id, iphones);
    }

    /// <summary>Lleva las ventas de celulares y las entregas al 10 de diciembre: la prueba no depende del día en que corre.</summary>
    private static Task MoverAlDiaAsync(TestApi api) => AyudasCompras.EnLaBaseAsync(api, async db =>
    {
        var fecha = new DateTimeOffset(Dia.ToDateTime(new TimeOnly(18, 5)), TimeSpan.FromHours(-3)).ToUniversalTime();
        await db.VentasCelular.ExecuteUpdateAsync(s => s.SetProperty(v => v.VendidaEn, fecha));
        return await db.PedidosTienda.ExecuteUpdateAsync(s => s.SetProperty(p => p.EntregadoEn, fecha));
    });

    private static string Texto(DateOnly dia) => dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static async Task<VentaDelDiaDto> EnVentasAsync(HttpClient http, Guid id) =>
        Assert.Single((await http.GetFromJsonAsync<VentasDelDiaDto>($"{Finanzas}/ventas/dia?fecha={Texto(Dia)}"))!.Ventas, v => v.Id == id);

    /// <summary>Costo, ganancia y lo que queda sin costo en el día: Ventas y el resumen tienen que decir siempre lo mismo.</summary>
    private static async Task<(decimal Costo, decimal Ganancia, int VentasSinCosto, decimal MontoSinCosto)> DelDiaAsync(HttpClient http)
    {
        var rango = $"desde={Texto(Dia)}&hasta={Texto(Dia)}";
        var ventas = (await http.GetFromJsonAsync<VentasDelPeriodoDto>($"{Finanzas}/ventas?{rango}"))!;
        var resumen = (await http.GetFromJsonAsync<ResumenFinancieroDto>($"{Finanzas}/resumen?{rango}"))!;
        Assert.Equal(
            (ventas.Vendido, ventas.Costo, ventas.Ganancia, ventas.SinCosto.Monto),
            (resumen.Ventas.Total, resumen.CostoDeLoVendido.Total, resumen.GananciaBruta, resumen.SinCosto.Monto));
        return (ventas.Costo, ventas.Ganancia, ventas.SinCosto.Cantidad, ventas.SinCosto.Monto);
    }

    /// <summary>El libro, los saldos y la caja, tal como los ve quien abre Finanzas.</summary>
    private static async Task<string> PlataAsync(HttpClient http) => string.Join(
        '\n',
        await http.GetStringAsync($"{Finanzas}/movimientos?pageSize=100"),
        await http.GetStringAsync($"{Finanzas}/cuentas"),
        await http.GetStringAsync($"{Finanzas}/caja"));

    [Fact]
    public async Task A_mano_y_por_pedido_cambian_Ventas_y_el_resumen_en_su_dia_sin_tocar_la_plata()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        await OkAsync(admin.PostAsJsonAsync($"{Finanzas}/caja/abrir", new AbrirCajaRequest(10_000m)));
        var aMano = await VendidoAManoAsync(api, admin, Imeis[0]);
        var (pedido, iphones) = await PedidoDeDosAsync(api, admin);
        await MoverAlDiaAsync(api);
        var ventaAMano = (await VentaAsync(api, aMano)).Id;
        var plata = await PlataAsync(admin);

        Assert.Equal((0m, 0m, 2, 2_680_000m), await DelDiaAsync(admin));
        Assert.Equal([new CelularSinCosto(aMano, Nombre)], (await EnVentasAsync(admin, ventaAMano)).CelularesSinCosto);
        Assert.Equal(
            iphones.Order(), (await EnVentasAsync(admin, pedido)).CelularesSinCosto.Select(c => c.Id).Order());

        // Cargar el costo todavía no cambia la venta.
        await OkAsync(CostoAsync(admin, aMano, 600_000m));
        var costos = (await (await OkAsync(GastoAsync(admin, aMano, 20_000.50m))).Content.ReadFromJsonAsync<CostosCelularDto>())!;
        Assert.Equal((620_000.50m, 259_999.50m, true), (costos.CostoTotal, costos.GananciaEstimada, costos.Editables));
        Assert.Equal((0m, 0m, 2, 2_680_000m), await DelDiaAsync(admin));
        await AssertConflictoAsync("costo_cambio", await RecalcularAsync(admin, aMano, 600_000m));

        var respuesta = await RecalcularAsync(admin, aMano, 620_000.50m);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var ficha = (await respuesta.Content.ReadFromJsonAsync<CelularDto>())!;
        Assert.Equal((620_000.50m, 259_999.50m, false), (ficha.Venta!.CostoTotal, ficha.Venta.Ganancia, ficha.Costos!.Editables));
        var enVentas = await EnVentasAsync(admin, ventaAMano);
        Assert.Equal((620_000.50m, 259_999.50m, false), (enVentas.Costo, enVentas.Ganancia, enVentas.CostoFaltante));
        Assert.Empty(enVentas.CelularesSinCosto);
        Assert.Equal((620_000.50m, 259_999.50m, 1, 1_800_000m), await DelDiaAsync(admin)); // sus 880.000 pasaron a la cuenta

        // El pedido suma a la ganancia el iPhone que ya tiene costo; el que falta queda aparte y sigue nombrado.
        await OkAsync(CostoAsync(admin, iphones[0], 700_000m));
        await OkAsync(RecalcularAsync(admin, iphones[0], 700_000m));
        var aMedias = await EnVentasAsync(admin, pedido);
        Assert.Equal((700_000m, 200_000m, true, 900_000m), (aMedias.Costo, aMedias.Ganancia, aMedias.CostoFaltante, aMedias.MontoSinCosto));
        Assert.Equal((1_320_000.50m, 459_999.50m, 1, 900_000m), await DelDiaAsync(admin));
        Assert.Equal([new CelularSinCosto(iphones[1], Nombre)], aMedias.CelularesSinCosto);
        await OkAsync(CostoAsync(admin, iphones[1], 950_000m)); // se vendió perdiendo
        await OkAsync(RecalcularAsync(admin, iphones[1], 950_000m));
        Assert.Equal(-50_000m, (await VentaAsync(api, iphones[1])).GananciaSnapshot);
        var completo = await EnVentasAsync(admin, pedido);
        Assert.Equal((1_650_000m, 150_000m, false), (completo.Costo, completo.Ganancia, completo.CostoFaltante));
        Assert.Empty(completo.CelularesSinCosto);

        Assert.Equal((2_270_000.50m, 409_999.50m, 0, 0m), await DelDiaAsync(admin));
        var lista = (await admin.GetFromJsonAsync<PagedResult<VentaResumenDto>>($"{Celulares}/ventas"))!;
        Assert.Equal(259_999.50m, lista.Items.Single(v => v.CelularId == aMano).Ganancia);
        Assert.Equal(plata, await PlataAsync(admin));
    }

    [Fact]
    public async Task Una_venta_con_costo_no_cambia_y_los_montos_son_solo_para_quien_ve_costos()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var celular = await VendidoAManoAsync(api, admin, Imeis[0]);
        await MoverAlDiaAsync(api);
        var gestionaSinVer = await AyudasCompras.UsuarioConPermisosAsync(api, "a@x.com", Permisos.CelularesVer, Permisos.CelularesGestionar);
        var veSinGestionar = await AyudasCompras.UsuarioConPermisosAsync(api, "b@x.com", Permisos.CelularesVer, Permisos.CelularesVerCostos);
        var finanzas = await AyudasCompras.UsuarioConPermisosAsync(api, "c@x.com", Permisos.FinanzasVer);

        var dia = await finanzas.GetStringAsync($"{Finanzas}/ventas/dia?fecha={Texto(Dia)}");
        var sinCosto = JsonDocument.Parse(dia).RootElement.GetProperty("ventas")[0].GetProperty("celularesSinCosto")[0];
        Assert.Equal(["id", "nombre"], sinCosto.EnumerateObject().Select(p => p.Name));
        Assert.DoesNotContain(Imeis[0], dia);

        await OkAsync(CostoAsync(admin, celular, 612_345m));
        foreach (var sinPermiso in new[] { gestionaSinVer, veSinGestionar, finanzas })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await RecalcularAsync(sinPermiso, celular, 612_345m)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await RecalcularAsync(api.Cliente(), celular, 612_345m)).StatusCode);
        // El costo cargado y sin recalcular tampoco se filtra por Ventas.
        Assert.DoesNotContain("612345", await finanzas.GetStringAsync($"{Finanzas}/ventas/dia?fecha={Texto(Dia)}"));
        await OkAsync(RecalcularAsync(admin, celular, 612_345m));

        await AssertConflictoAsync("ganancia_ya_calculada", await RecalcularAsync(admin, celular, 612_345m));
        await AssertConflictoAsync("costos_no_editables", await CostoAsync(admin, celular, 1m));
        await AssertConflictoAsync("costos_no_editables", await CostoAsync(admin, celular, null));
        await AssertConflictoAsync("costos_no_editables", await GastoAsync(admin, celular, 1m));
        Assert.Equal((612_345m, 267_655m), ((await VentaAsync(api, celular)).CostoTotalSnapshot, (await VentaAsync(api, celular)).GananciaSnapshot));

        var disponible = (await AyudasFinanzas.CelularDisponibleAsync(admin, Imeis[1])).Id;
        await AssertConflictoAsync("sin_venta", await RecalcularAsync(admin, disponible, 0m));
        await AyudasFinanzas.VenderCelularAsync(api, admin, disponible, 880_000m, "efectivo");
        await OkAsync(GastoAsync(admin, disponible, 5_000m));
        await AssertConflictoAsync("costo_sin_cargar", await RecalcularAsync(admin, disponible, 5_000m));
        Assert.Equal(HttpStatusCode.NotFound, (await RecalcularAsync(admin, Guid.NewGuid(), 0m)).StatusCode);

        var historial = (await veSinGestionar.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>($"{Celulares}/{celular}/historial"))!;
        Assert.Equal(
            [("costo_total", "612345.00"), ("ganancia", "267655.00")],
            historial.Items.Single(r => r.Accion == "ganancia_recalculada").Cambios.Select(c => (c.Campo, c.Nuevo!)));
        foreach (var ruta in new[] { $"{Celulares}/{celular}/historial", $"{Celulares}/{celular}", $"{Celulares}/ventas" })
        {
            var texto = await gestionaSinVer.GetStringAsync(ruta);
            Assert.DoesNotContain("612345", texto);
            Assert.DoesNotContain("267655", texto);
        }

        Assert.Contains("ganancia_recalculada", await gestionaSinVer.GetStringAsync($"{Celulares}/{celular}/historial"));
    }

    /// <summary>
    /// Bloquea la fila del celular, larga las solicitudes en orden esperando que cada una quede frenada por ese bloqueo y
    /// recién ahí lo suelta: así compiten de verdad, sin depender de la suerte.
    /// </summary>
    private static async Task<HttpResponseMessage[]> CompitiendoAsync(
        TestApi api, Guid celularId, params Func<Task<HttpResponseMessage>>[] solicitudes)
    {
        var cadena = await AyudasCompras.EnLaBaseAsync(api, db => Task.FromResult(db.Database.GetConnectionString()!));
        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();
        await using (var bloquear = new NpgsqlCommand("SELECT id FROM celulares_en_venta WHERE id = $1 FOR UPDATE", conexion, transaccion))
        {
            bloquear.Parameters.AddWithValue(celularId);
            await bloquear.ExecuteScalarAsync();
        }

        var enCurso = new List<Task<HttpResponseMessage>>();
        foreach (var solicitud in solicitudes)
        {
            enCurso.Add(solicitud());
            var limite = DateTimeOffset.UtcNow.AddSeconds(20);
            while (await FrenadasAsync(conexion, transaccion) < enCurso.Count)
            {
                Assert.True(DateTimeOffset.UtcNow < limite, "La solicitud no esperó el bloqueo del celular.");
                await Task.Delay(25);
            }
        }

        await transaccion.CommitAsync();
        return await Task.WhenAll(enCurso);
    }

    private static async Task<long> FrenadasAsync(NpgsqlConnection conexion, NpgsqlTransaction transaccion)
    {
        // pg_stat_activity queda fija durante la transacción: hay que descartar la foto para volver a mirar.
        await using var comando = new NpgsqlCommand(
            """
            SELECT pg_stat_clear_snapshot();
            SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock';
            """,
            conexion,
            transaccion);
        await using var lector = await comando.ExecuteReaderAsync();
        await lector.NextResultAsync();
        await lector.ReadAsync();
        return lector.GetInt64(0);
    }

    [Fact]
    public async Task Dos_recalculos_a_la_vez_uno_gana_y_el_otro_recibe_ganancia_ya_calculada()
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var celular = await VendidoAManoAsync(api, admin, Imeis[0]);
        await OkAsync(CostoAsync(admin, celular, 600_000m));

        var respuestas = await CompitiendoAsync(
            api, celular, () => RecalcularAsync(admin, celular, 600_000m), () => RecalcularAsync(admin, celular, 600_000m));

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
        await AssertConflictoAsync("ganancia_ya_calculada", Assert.Single(respuestas, r => r.StatusCode != HttpStatusCode.OK));
        Assert.Equal((600_000m, 280_000m), ((await VentaAsync(api, celular)).CostoTotalSnapshot, (await VentaAsync(api, celular)).GananciaSnapshot));
        Assert.Equal(1, await AyudasCompras.EnLaBaseAsync(
            api, db => db.Auditoria.CountAsync(r => r.EntidadId == celular && r.Accion == "ganancia_recalculada")));
    }

    [Theory]
    [InlineData("costo", true)]
    [InlineData("costo", false)]
    [InlineData("gasto", true)]
    [InlineData("gasto", false)]
    [InlineData("quitar", true)]
    [InlineData("quitar", false)]
    public async Task Cambiar_el_costo_mientras_alguien_confirma_nunca_deja_una_cifra_que_no_vio(string cambio, bool cambioPrimero)
    {
        using var api = await TestApi.CrearAsync(postgres, LimitesAltos);
        var admin = api.ClienteAdministrador();
        var celular = await VendidoAManoAsync(api, admin, Imeis[0]);
        await OkAsync(CostoAsync(admin, celular, 600_000m));
        var gasto = (await (await OkAsync(GastoAsync(admin, celular, 20_000m))).Content.ReadFromJsonAsync<CostosCelularDto>())!.Gastos.Single().Id;
        Func<Task<HttpResponseMessage>> cambiar = cambio switch
        {
            "costo" => () => CostoAsync(admin, celular, 700_000m),
            "gasto" => () => GastoAsync(admin, celular, 1_000m),
            _ => () => admin.DeleteAsync($"{Celulares}/{celular}/gastos/{gasto}"),
        };
        Func<Task<HttpResponseMessage>> recalcular = () => RecalcularAsync(admin, celular, 620_000m);

        var respuestas = await CompitiendoAsync(
            api, celular, cambioPrimero ? [cambiar, recalcular] : [recalcular, cambiar]);
        var (delCambio, delRecalculo) = cambioPrimero ? (respuestas[0], respuestas[1]) : (respuestas[1], respuestas[0]);

        var venta = await VentaAsync(api, celular);
        var total = (await admin.GetFromJsonAsync<CelularDto>($"{Celulares}/{celular}"))!.Costos!.CostoTotal;
        if (cambioPrimero)
        {
            Assert.True(delCambio.IsSuccessStatusCode);
            await AssertConflictoAsync("costo_cambio", delRecalculo);
            Assert.Null(venta.CostoTotalSnapshot);
            Assert.NotEqual(620_000m, total);
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, delRecalculo.StatusCode);
            await AssertConflictoAsync("costos_no_editables", delCambio);
            Assert.Equal((620_000m, 260_000m), (venta.CostoTotalSnapshot, venta.GananciaSnapshot));
            Assert.Equal(620_000m, total);
        }
    }
}
