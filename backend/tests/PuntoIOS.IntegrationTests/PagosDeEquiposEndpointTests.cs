using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Domain.Identidad;
using static PuntoIOS.IntegrationTests.AyudasFinanzas;
using static PuntoIOS.IntegrationTests.CompraDeIphonesEndpointTests;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Lo que se paga por un usado, un canje o un arreglo sale solo de la cuenta y nunca cuenta dos veces: no es un gasto, porque la
/// ganancia ya lo descuenta al vender. Nada del libro se edita ni se borra.
/// </summary>
public class PagosDeEquiposEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly string Hoy = RangoDelReporte.DiaDe(DateTimeOffset.UtcNow).ToString("yyyy-MM-dd");

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    private static Task<Guid> IphoneAsync(HttpClient admin) => PublicarIphoneAsync(admin, costoDeCompra: null, gastoDeArreglo: null);

    private static Task<HttpResponseMessage> CostoAsync(
        HttpClient http, Guid id, decimal? costo, string? forma, decimal? puesto = null, Guid? operacion = null) =>
        http.PutAsJsonAsync($"{RutaCelulares}/{id}/costo", new CambiarCostoCompraRequest(costo, forma, puesto, operacion));

    private static Task<HttpResponseMessage> ArregloAsync(
        HttpClient http, Guid id, decimal monto, string? forma, decimal? puesto = null, Guid? operacion = null) =>
        http.PostAsJsonAsync($"{RutaCelulares}/{id}/gastos", new AgregarGastoRequest("Batería", monto, forma, puesto, operacion));

    private static async Task<CostosCelularDto> CostosAsync(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<CostosCelularDto>())!;
    }

    /// <summary>El libro: origen, tipo, cuenta y monto, en el orden en que se registró.</summary>
    private static async Task<List<(string Origen, string Tipo, string Cuenta, decimal Monto)>> LibroDeEquiposAsync(TestApi api) =>
        (await MovimientosAsync(api)).OrderBy(m => m.Movimiento.Orden)
            .Select(m => (m.Movimiento.Origen, m.Movimiento.Tipo, m.Cuenta, m.Movimiento.Monto)).ToList();

    private static async Task<ResumenFinancieroDto> ResumenDeHoyAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<ResumenFinancieroDto>($"{Ruta}/resumen?desde={Hoy}&hasta={Hoy}"))!;

    [Fact]
    public async Task Comprar_y_arreglar_baja_la_cuenta_y_no_es_un_gasto_ni_al_vender()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var id = await IphoneAsync(admin);
        await ContarAsync(admin, 1_000_000m, 0m);

        var costos = await CostosAsync(await CostoAsync(admin, id, 300_000m, "efectivo"));
        Assert.Equal(("efectivo", 300_000m), (costos.PagoCompra!.FormaDePago, costos.PagoCompra.MontoPagado));
        Assert.NotNull(costos.PagoCompra.PagadoEn);
        costos = await CostosAsync(await ArregloAsync(admin, id, 20_000m, "transferencia"));
        Assert.Equal(("transferencia", 20_000m), (costos.Gastos.Single().Pago!.FormaDePago, costos.Gastos.Single().Pago!.MontoPagado));

        Assert.Equal(700_000m, (await EfectivoAsync(admin)).TieneQueHaber);
        var antes = await ResumenDeHoyAsync(admin);
        Assert.Equal((320_000m, 0m, 0m), (antes.PusisteEnEquipos, antes.GastosOperativos.Total, antes.GananciaNeta));
        Assert.Equal((-20_000m, 0m), (antes.Cuentas.Single(c => c.Codigo == "banco").SaldoActual, antes.AjustesDeCaja));

        // Al vender, el costo se descuenta de la ganancia una sola vez.
        await VenderCelularAsync(api, admin, id, 850_000m, "efectivo");
        var despues = await ResumenDeHoyAsync(admin);
        Assert.Equal(
            (850_000m, 320_000m, 530_000m, 530_000m, 320_000m),
            (despues.Ventas.Total, despues.CostoDeLoVendido.Total, despues.GananciaBruta, despues.GananciaNeta, despues.PusisteEnEquipos));
        Assert.Equal(530_000m, despues.SerieDiaria.Single().GananciaNeta);
        Assert.Equal(1_550_000m, (await EfectivoAsync(admin)).TieneQueHaber);

        var planilla = await admin.GetStringAsync($"{Ruta}/movimientos/exportar?desde={Hoy}&hasta={Hoy}");
        Assert.Contains(";Salió;Compra de celular;Compra de celular;Compra iPhone 13 128 GB Azul;;300000,00", planilla, StringComparison.Ordinal);
        Assert.Contains(";Salió;Arreglo de celular;Arreglo de celular;Arreglo iPhone 13 128 GB Azul: Batería;;20000,00", planilla, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cambiar_el_monto_o_el_medio_da_vuelta_lo_anterior_y_repetir_no_registra_nada()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var id = await IphoneAsync(admin);

        await CostosAsync(await CostoAsync(admin, id, 300_000m, "efectivo"));
        await CostosAsync(await CostoAsync(admin, id, 300_000m, "efectivo"));
        await CostosAsync(await CostoAsync(admin, id, 300_000m, null)); // la pantalla de antes, sin tocar el costo
        await CostosAsync(await CostoAsync(admin, id, 280_000m, "transferencia", 100_000m)); // canje con diferencia
        await ProblemaAsync(await CostoAsync(admin, id, 290_000m, null), HttpStatusCode.BadRequest, "forma_de_pago_requerida");
        await CostosAsync(await CostoAsync(admin, id, 290_000m, "transferencia", 100_000m)); // cambia el costo, no la plata
        await CostosAsync(await CostoAsync(admin, id, 290_000m, "sin_plata"));

        List<(string, string, string, decimal)> esperado =
        [
            ("compra_celular", "egreso", "efectivo", 300_000m),
            ("compra_celular", "ingreso", "efectivo", 300_000m),
            ("compra_celular", "egreso", "banco", 100_000m),
            ("compra_celular", "ingreso", "banco", 100_000m),
        ];
        Assert.Equal(esperado, await LibroDeEquiposAsync(api));
        Assert.Equal((0m, 0m), ((await EfectivoAsync(admin)).TieneQueHaber, (await ResumenDeHoyAsync(admin)).PusisteEnEquipos));

        // Un arreglo quitado, y un costo borrado, devuelven su plata.
        await CostosAsync(await CostoAsync(admin, id, 290_000m, "efectivo"));
        var gastoId = (await CostosAsync(await ArregloAsync(admin, id, 9_000m, "efectivo", 5_000m))).Gastos.Single().Id;
        Assert.Equal(-295_000m, (await EfectivoAsync(admin)).TieneQueHaber);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{RutaCelulares}/{id}/gastos/{gastoId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"{RutaCelulares}/{id}/gastos/{gastoId}")).StatusCode);
        Assert.Null((await CostosAsync(await CostoAsync(admin, id, null, null))).PagoCompra);
        Assert.Equal((0m, 8), ((await EfectivoAsync(admin)).TieneQueHaber, (await LibroDeEquiposAsync(api)).Count));
    }

    [Fact]
    public async Task Lo_que_se_debia_se_marca_pagado_despues_aunque_el_equipo_ya_se_haya_vendido()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var id = await IphoneAsync(admin);
        var gastoId = (await CostosAsync(await ArregloAsync(admin, id, 20_000m, "pendiente"))).Gastos.Single().Id;
        var debe = (await CostosAsync(await CostoAsync(admin, id, 300_000m, "pendiente", 250_000m))).PagoCompra!;
        Assert.Equal(("pendiente", 250_000m, (DateTimeOffset?)null), (debe.FormaDePago, debe.MontoPagado, debe.PagadoEn));
        Assert.Empty(await LibroDeEquiposAsync(api));
        await VenderCelularAsync(api, admin, id, 850_000m, "tarjeta_debito");

        // El costo ya no se toca; cómo se pagó, sí.
        await ProblemaAsync(await CostoAsync(admin, id, 1m, "efectivo"), HttpStatusCode.Conflict, "costos_no_editables");
        var pagado = await CostosAsync(await admin.PutAsJsonAsync(
            $"{RutaCelulares}/{id}/costo/pago", new CambiarPagoDeCostoRequest("efectivo", 250_000m)));
        Assert.Equal((300_000m, "efectivo", 250_000m), (pagado.CostoCompra, pagado.PagoCompra!.FormaDePago, pagado.PagoCompra.MontoPagado));
        Assert.True(pagado.PagoCompra.PagadoEn > DateTimeOffset.UtcNow.AddMinutes(-5));
        await CostosAsync(await admin.PutAsJsonAsync(
            $"{RutaCelulares}/{id}/gastos/{gastoId}/pago", new CambiarPagoDeCostoRequest("transferencia")));

        Assert.Equal(-250_000m, (await EfectivoAsync(admin)).TieneQueHaber);
        var resumen = await ResumenDeHoyAsync(admin);
        Assert.Equal((270_000m, 530_000m), (resumen.PusisteEnEquipos, resumen.GananciaNeta));

        await ProblemaAsync(
            await admin.PutAsJsonAsync($"{RutaCelulares}/{id}/gastos/{Guid.NewGuid()}/pago", new CambiarPagoDeCostoRequest("efectivo")),
            HttpStatusCode.NotFound, "gasto_inexistente");
        await ProblemaAsync(
            await admin.PutAsJsonAsync($"{RutaCelulares}/{id}/costo/pago", new CambiarPagoDeCostoRequest(null)),
            HttpStatusCode.BadRequest, "forma_de_pago_requerida");
    }

    [Fact]
    public async Task El_mismo_envio_dos_veces_paga_una_sola_vez()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var id = await IphoneAsync(admin);
        var operacion = Guid.NewGuid();

        // A la vez y después: un solo arreglo y un solo movimiento.
        var respuestas = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => ArregloAsync(admin, id, 20_000m, "efectivo", operacion: operacion)));
        foreach (var respuesta in respuestas.Append(await ArregloAsync(admin, id, 20_000m, "efectivo", operacion: operacion)))
        {
            Assert.Single((await CostosAsync(respuesta)).Gastos);
        }

        await ProblemaAsync(
            await ArregloAsync(admin, id, 21_000m, "efectivo", operacion: operacion), HttpStatusCode.Conflict, "operacion_repetida");
        await ProblemaAsync(
            await CostoAsync(admin, id, 20_000m, "efectivo", operacion: operacion), HttpStatusCode.Conflict, "operacion_repetida");
        Assert.Equal([("arreglo_celular", "egreso", "efectivo", 20_000m)], await LibroDeEquiposAsync(api));
        Assert.Equal(0, await TrabasCruzadasAsync(api));

        // Un envío rechazado no gasta el id.
        var otra = Guid.NewGuid();
        await ProblemaAsync(
            await CostoAsync(admin, id, 100m, "efectivo", 101m, otra), HttpStatusCode.BadRequest, "monto_pagado_invalido");
        await CostosAsync(await CostoAsync(admin, id, 100m, "efectivo", 99m, otra));
    }

    [Theory]
    [InlineData(100, "tarjeta", null, "forma_de_pago_invalida")]
    [InlineData(null, "efectivo", null, "forma_de_pago_invalida")]
    [InlineData(100, null, 50.0, "forma_de_pago_requerida")]
    [InlineData(100, "efectivo", 101.0, "monto_pagado_invalido")]
    [InlineData(100, "efectivo", 0.0, "monto_pagado_invalido")]
    [InlineData(100, "transferencia", -1.0, "monto_pagado_invalido")]
    [InlineData(100, "efectivo", 0.001, "monto_pagado_invalido")]
    [InlineData(100, "pendiente", 0.0, "monto_pagado_invalido")]
    [InlineData(100, "sin_plata", 1.0, "monto_pagado_invalido")]
    [InlineData(0, "efectivo", null, "monto_pagado_invalido")]
    public async Task Un_pago_que_no_cierra_se_rechaza_sin_cambiar_nada(int? costo, string? forma, double? puesto, string codigo)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var id = await IphoneAsync(admin);
        var antes = await FotoDeLaBaseAsync(api);

        await ProblemaAsync(await CostoAsync(admin, id, costo, forma, (decimal?)puesto), HttpStatusCode.BadRequest, codigo);

        Assert.Equal(antes, await FotoDeLaBaseAsync(api));
    }

    /// <summary>El costo de un equipo no se filtra por la caja ni por el historial.</summary>
    [Fact]
    public async Task Quien_no_ve_costos_no_los_ve_por_la_caja_ni_por_el_historial_y_el_cajon_cierra()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var id = await IphoneAsync(admin);
        await CostosAsync(await CostoAsync(admin, id, 313_131m, "efectivo"));
        await CostosAsync(await admin.PutAsJsonAsync($"{RutaCelulares}/{id}/costo/pago", new CambiarPagoDeCostoRequest("efectivo", 252_525m)));

        var texto = await recepcion.GetStringAsync($"{Ruta}/efectivo");
        Assert.DoesNotContain("313131", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("compra_celular", texto, StringComparison.Ordinal);
        var cajon = (await recepcion.GetFromJsonAsync<Application.Features.Finanzas.Efectivo.EfectivoDto>($"{Ruta}/efectivo"))!;
        Assert.Equal((-252_525m, 0, true), (cajon.TieneQueHaber, cajon.CantidadDeMovimientos, cajon.HayMovimientosOcultos));

        var ruta = $"{RutaCelulares}/{id}/historial";
        Assert.All(
            (await recepcion.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>(ruta))!.Items
                .Where(r => r.Accion is "costo_compra_cambiado" or "pago_de_costo_cambiado"),
            r => Assert.Empty(r.Cambios));
        var cambio = (await admin.GetFromJsonAsync<PagedResult<RegistroHistorialDto>>(ruta))!.Items.Single(r => r.Accion == "pago_de_costo_cambiado");
        Assert.Equal(("monto_pagado", "313131.00", "252525.00"), cambio.Cambios.Select(c => (c.Campo, c.Anterior, c.Nuevo)).Single());

        foreach (var respuesta in new[]
        {
            await recepcion.PutAsJsonAsync($"{RutaCelulares}/{id}/costo/pago", new CambiarPagoDeCostoRequest("efectivo")),
            await recepcion.PutAsJsonAsync($"{RutaCelulares}/{id}/gastos/{Guid.NewGuid()}/pago", new CambiarPagoDeCostoRequest("efectivo")),
        })
        {
            Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        }
    }
}
