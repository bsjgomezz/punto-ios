using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Compras;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Gastos;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// S32: gastos, retiros, anulaciones, transferencias y listados; y quién puede cargarlos o contar la plata.
/// </summary>
public class GastosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasFinanzas.Ruta;
    private const string RutaEfectivo = $"{AyudasFinanzas.Ruta}/efectivo";

    private static async Task<EgresoManualDto> GastoAsync(HttpClient cliente, Guid cuentaId, decimal monto, string categoria = CategoriasDeGasto.Insumos)
    {
        var respuesta = await cliente.PostAsJsonAsync(
            $"{Ruta}/gastos", new RegistrarGastoRequest(null, cuentaId, categoria, monto, "Gasto de prueba"));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<EgresoManualDto>())!;
    }

    [Fact]
    public async Task Gastos_retiros_anulaciones_y_transferencias_quedan_en_el_libro_y_se_listan()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");
        var hoy = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime);

        var alquiler = await admin.PostAsJsonAsync(
            $"{Ruta}/gastos", new RegistrarGastoRequest(hoy.AddDays(-3), banco, CategoriasDeGasto.Alquiler, 250_000m, "Diciembre"));
        Assert.Equal(HttpStatusCode.Created, alquiler.StatusCode);
        var gastoAlquiler = (await alquiler.Content.ReadFromJsonAsync<EgresoManualDto>())!;
        Assert.Equal(("Banco", CategoriasDeGasto.Alquiler, 250_000m, "Diciembre", false), (gastoAlquiler.CuentaNombre, gastoAlquiler.Categoria, gastoAlquiler.Monto, gastoAlquiler.Nota, gastoAlquiler.Anulado));
        var insumos = await GastoAsync(admin, efectivo, 4_500.50m);

        var retiro = await admin.PostAsJsonAsync($"{Ruta}/retiros", new RegistrarRetiroRequest(null, efectivo, 30_000m, null));
        Assert.Equal(HttpStatusCode.Created, retiro.StatusCode);
        var retiroDto = (await retiro.Content.ReadFromJsonAsync<EgresoManualDto>())!;
        Assert.Equal(CategoriasDeMovimientoDeDinero.RetiroPersonal, retiroDto.Categoria);

        // Validaciones.
        foreach (var (request, codigo) in new[]
        {
            (new RegistrarGastoRequest(null, banco, "Retiro por gasto personal", 10m, null), "categoria_invalida"),
            (new RegistrarGastoRequest(hoy.AddDays(1), banco, CategoriasDeGasto.Otros, 10m, null), "fecha_invalida"),
            (new RegistrarGastoRequest(null, banco, CategoriasDeGasto.Otros, 0m, null), "monto_invalido"),
            (new RegistrarGastoRequest(null, banco, CategoriasDeGasto.Otros, 100_000_000m, null), "monto_invalido"),
            (new RegistrarGastoRequest(null, null, CategoriasDeGasto.Otros, 10m, null), "cuenta_obligatoria"),
            (new RegistrarGastoRequest(null, Guid.NewGuid(), CategoriasDeGasto.Otros, 10m, null), "cuenta_inexistente"),
        })
        {
            var respuesta = await admin.PostAsJsonAsync($"{Ruta}/gastos", request);
            Assert.Equal((HttpStatusCode.BadRequest, codigo), (respuesta.StatusCode, await AyudasCompras.CodigoAsync(respuesta)));
        }

        // Anular: el movimiento contrario; dos anulaciones simultáneas → una gana, la otra 409.
        var anulaciones = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            admin.PostAsJsonAsync($"{Ruta}/gastos/{insumos.Id}/anular", new AnularEgresoManualRequest("Cargado dos veces"))));
        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            anulaciones.Select(r => r.StatusCode).Order().ToList());
        Assert.Equal("gasto_ya_anulado", await AyudasCompras.CodigoAsync(anulaciones.Single(r => r.StatusCode == HttpStatusCode.Conflict)));
        var deInsumos = await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Gasto, insumos.Id);
        Assert.Equal(
            [(TiposDeMovimientoDeDinero.Egreso, "efectivo", 4_500.50m), (TiposDeMovimientoDeDinero.Ingreso, "efectivo", 4_500.50m)],
            deInsumos.Select(x => (x.Movimiento.Tipo, x.Cuenta, x.Movimiento.Monto)).ToList());
        Assert.Equal("Cargado dos veces", deInsumos[1].Movimiento.Descripcion);

        var sinMotivo = await admin.PostAsJsonAsync($"{Ruta}/retiros/{retiroDto.Id}/anular", new AnularEgresoManualRequest("x"));
        Assert.Equal("motivo_invalido", await AyudasCompras.CodigoAsync(sinMotivo));
        var retiroComoGasto = await admin.PostAsJsonAsync($"{Ruta}/gastos/{retiroDto.Id}/anular", new AnularEgresoManualRequest("Error"));
        Assert.Equal((HttpStatusCode.NotFound, "gasto_inexistente"), (retiroComoGasto.StatusCode, await AyudasCompras.CodigoAsync(retiroComoGasto)));
        var retiroAnulado = await admin.PostAsJsonAsync($"{Ruta}/retiros/{retiroDto.Id}/anular", new AnularEgresoManualRequest("Lo devolví"));
        Assert.Equal(HttpStatusCode.OK, retiroAnulado.StatusCode);
        Assert.True((await retiroAnulado.Content.ReadFromJsonAsync<EgresoManualDto>())!.Anulado);

        // Transferencia: par egreso/ingreso con el mismo id.
        var deposito = await admin.PostAsJsonAsync(
            $"{Ruta}/transferencias", new RegistrarTransferenciaRequest(efectivo, banco, 100_000m, "Depósito"));
        Assert.Equal(HttpStatusCode.Created, deposito.StatusCode);
        var transferencia = (await deposito.Content.ReadFromJsonAsync<TransferenciaDto>())!;
        Assert.Equal(
            [(TiposDeMovimientoDeDinero.Egreso, "efectivo"), (TiposDeMovimientoDeDinero.Ingreso, "banco")],
            (await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Transferencia, transferencia.Id))
            .Select(x => (x.Movimiento.Tipo, x.Cuenta)).Order().ToList());
        var iguales = await admin.PostAsJsonAsync($"{Ruta}/transferencias", new RegistrarTransferenciaRequest(banco, banco, 1m, null));
        Assert.Equal((HttpStatusCode.BadRequest, "cuentas_iguales"), (iguales.StatusCode, await AyudasCompras.CodigoAsync(iguales)));

        // Saldos (no se valida que no queden negativos): efectivo −100.000, banco −250.000 + 100.000.
        var cuentas = (await admin.GetFromJsonAsync<List<CuentaDeDineroDto>>($"{Ruta}/cuentas"))!;
        Assert.Equal((-100_000m, -150_000m), (cuentas.Single(c => c.Codigo == "efectivo").Saldo, cuentas.Single(c => c.Codigo == "banco").Saldo));

        // Listados: gastos y retiros separados, con anulación y filtros.
        var gastos = (await admin.GetFromJsonAsync<PagedResult<EgresoManualDto>>($"{Ruta}/gastos"))!;
        Assert.Equal([insumos.Id, gastoAlquiler.Id], gastos.Items.Select(g => g.Id).ToList());
        Assert.Equal((true, "Cargado dos veces"), (gastos.Items[0].Anulado, gastos.Items[0].MotivoAnulacion));
        Assert.Equal(1, (await admin.GetFromJsonAsync<PagedResult<EgresoManualDto>>($"{Ruta}/gastos?categoria=Alquiler"))!.TotalCount);
        Assert.Equal(1, (await admin.GetFromJsonAsync<PagedResult<EgresoManualDto>>($"{Ruta}/gastos?cuentaId={efectivo}"))!.TotalCount);
        Assert.Equal(
            [gastoAlquiler.Id],
            (await admin.GetFromJsonAsync<PagedResult<EgresoManualDto>>($"{Ruta}/gastos?desde={hoy.AddDays(-3):yyyy-MM-dd}&hasta={hoy.AddDays(-1):yyyy-MM-dd}"))!
            .Items.Select(g => g.Id).ToList());
        var retiros = (await admin.GetFromJsonAsync<PagedResult<EgresoManualDto>>($"{Ruta}/retiros"))!;
        Assert.Equal(retiroDto.Id, Assert.Single(retiros.Items).Id);
        var categoriaMala = await admin.GetAsync($"{Ruta}/gastos?categoria=Viajes");
        Assert.Equal("categoria_invalida", await AyudasCompras.CodigoAsync(categoriaMala));
        Assert.Equal(CategoriasDeGasto.Todas, (await admin.GetFromJsonAsync<List<string>>($"{Ruta}/gastos/categorias"))!);
    }

    [Fact]
    public async Task La_ficha_de_compra_trae_el_nombre_de_la_cuenta_pagada_con()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var proveedor = await AyudasCompras.ProveedorAsync(admin, "Distribuidora Santa Fe");
        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Batería iPhone 11", "repuesto");
        var mercadoPago = await AyudasFinanzas.CuentaIdAsync(api, "mercado_pago");

        var pagada = await admin.PostAsJsonAsync(
            AyudasCompras.RutaCompras, new RegistrarCompraRequest(proveedor, [new ItemDeCompraRequest(variante, 1, 9_000m)], CuentaPagoId: mercadoPago));
        var compra = (await pagada.Content.ReadFromJsonAsync<CompraDto>())!;
        Assert.Equal("Mercado Pago", compra.CuentaPagoNombre);
        Assert.Equal("Mercado Pago", (await admin.GetFromJsonAsync<CompraDto>($"{AyudasCompras.RutaCompras}/{compra.Id}"))!.CuentaPagoNombre);

        var sinPago = (await (await AyudasCompras.ComprarAsync(admin, proveedor, (variante, 1, 1_000m))).Content.ReadFromJsonAsync<CompraDto>())!;
        Assert.Null(sinPago.CuentaPagoNombre);
    }

    [Fact]
    public async Task Recepcion_cuenta_la_plata_pero_no_carga_gastos_y_gestion_carga_gastos_pero_no_retiros()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@puntoios.test", RolesDeSistema.RecepcionVentasId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@puntoios.test", RolesDeSistema.GestionId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@puntoios.test", RolesDeSistema.TecnicoId));
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");

        // Recepción: ver el efectivo y contar la plata sí.
        Assert.Equal(HttpStatusCode.OK, (await recepcion.GetAsync(RutaEfectivo)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Created,
            (await recepcion.PostAsJsonAsync($"{RutaEfectivo}/conteos", new ContarEfectivoRequest(5_000m, 0m))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await recepcion.GetAsync($"{RutaEfectivo}/conteos")).StatusCode);
        // Recepción: gastos, retiros, transferencias y listados no.
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await recepcion.PostAsJsonAsync($"{Ruta}/gastos", new RegistrarGastoRequest(null, efectivo, CategoriasDeGasto.Otros, 10m, null))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await recepcion.PostAsJsonAsync($"{Ruta}/retiros", new RegistrarRetiroRequest(null, efectivo, 10m, null))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await recepcion.PostAsJsonAsync($"{Ruta}/transferencias", new RegistrarTransferenciaRequest(efectivo, banco, 10m, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await recepcion.GetAsync($"{Ruta}/gastos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await recepcion.GetAsync($"{Ruta}/retiros")).StatusCode);

        // Gestión: gastos, transferencias, listados y efectivo sí; retiros no.
        var gasto = await GastoAsync(gestion, banco, 1_000m, CategoriasDeGasto.Servicios);
        Assert.Equal(
            HttpStatusCode.OK,
            (await gestion.PostAsJsonAsync($"{Ruta}/gastos/{gasto.Id}/anular", new AnularEgresoManualRequest("Mal cargado"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Created,
            (await gestion.PostAsJsonAsync($"{Ruta}/transferencias", new RegistrarTransferenciaRequest(efectivo, banco, 10m, null))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestion.GetAsync($"{Ruta}/gastos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.GetAsync($"{Ruta}/retiros")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestion.GetAsync(RutaEfectivo)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await gestion.PostAsJsonAsync($"{Ruta}/retiros", new RegistrarRetiroRequest(null, efectivo, 10m, null))).StatusCode);

        // El retiro del administrador no lo anula Gestión.
        var retiro = await api.ClienteAdministrador().PostAsJsonAsync($"{Ruta}/retiros", new RegistrarRetiroRequest(null, efectivo, 10m, null));
        var retiroId = (await retiro.Content.ReadFromJsonAsync<EgresoManualDto>())!.Id;
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await gestion.PostAsJsonAsync($"{Ruta}/retiros/{retiroId}/anular", new AnularEgresoManualRequest("No corresponde"))).StatusCode);

        // Técnico: nada; sin sesión: 401.
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync(RutaEfectivo)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync($"{RutaEfectivo}/conteos")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await tecnico.PostAsJsonAsync($"{RutaEfectivo}/conteos", new ContarEfectivoRequest(0m, 5_000m))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(RutaEfectivo)).StatusCode);
    }
}
