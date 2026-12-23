using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Compras;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Efectivo;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>Ayudas de F11 (finanzas): el libro de movimientos tal como quedó en la base y los recorridos que cobran.</summary>
internal static class AyudasFinanzas
{
    public const string Ruta = "/api/v1/finanzas";
    public const string RutaCelulares = "/api/v1/celulares";

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    private static int _telefonos;

    /// <summary>Movimientos del local con el código de su cuenta.</summary>
    public static Task<List<(MovimientoDeDinero Movimiento, string Cuenta)>> MovimientosAsync(TestApi api) =>
        AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            var cuentas = await db.CuentasDeDinero.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Codigo);
            var movimientos = await db.MovimientosDeDinero.AsNoTracking().OrderBy(m => m.CreadoEn).ThenBy(m => m.Id).ToListAsync();
            return movimientos.Select(m => (m, cuentas[m.CuentaId])).ToList();
        });

    public static async Task<List<(MovimientoDeDinero Movimiento, string Cuenta)>> DeAsync(TestApi api, string origen, Guid origenId) =>
        (await MovimientosAsync(api)).Where(x => x.Movimiento.Origen == origen && x.Movimiento.OrigenId == origenId).ToList();

    public static Task<Guid> CuentaIdAsync(TestApi api, string codigo) =>
        AyudasCompras.EnLaBaseAsync(api, db => db.CuentasDeDinero.Where(c => c.Codigo == codigo).Select(c => c.Id).SingleAsync());

    /// <summary>Orden nueva llevada hasta "listo_para_retirar" y entregada con ese cobro; devuelve la orden.</summary>
    public static async Task<Guid> ReparacionEntregadaAsync(HttpClient admin, decimal monto, string metodo)
    {
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "listo_para_retirar");
        var entrega = await AyudasOrdenes.EntregarAsync(admin, orden.Id, "30_dias", monto, metodo);
        Assert.Equal(HttpStatusCode.OK, entrega.StatusCode);
        return orden.Id;
    }

    /// <summary>Celular con una foto, publicado (disponible) a $ 900.000.</summary>
    public static async Task<CelularDto> CelularDisponibleAsync(HttpClient admin, string imei)
    {
        var alta = await admin.PostAsJsonAsync(
            RutaCelulares,
            new CrearCelularRequest("Apple", "iPhone 13", "128 GB", "Azul", "muy_bueno", 90, imei, null, ["caja"], null, 900_000m));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var celular = (await alta.Content.ReadFromJsonAsync<CelularDto>())!;

        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "celular.jpg");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{RutaCelulares}/{celular.Id}/fotos", contenido)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{RutaCelulares}/{celular.Id}/estado", new CambiarEstadoCelularRequest("disponible"))).StatusCode);
        return celular;
    }

    public static async Task<Guid> ClienteAsync(HttpClient admin)
    {
        var telefono = $"3498 55{Interlocked.Increment(ref _telefonos):D4}";
        var respuesta = await admin.PostAsJsonAsync(
            "/api/v1/clientes", new CrearClienteRequest("Ana", "Pérez", telefono, null, null, null, PermitirDuplicado: true));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ClienteDto>())!.Id;
    }

    /// <summary>Reserva el celular con esa seña; devuelve el id de la reserva.</summary>
    public static async Task<Guid> ReservarAsync(HttpClient admin, Guid celularId, decimal sena, string metodo)
    {
        var respuesta = await admin.PostAsJsonAsync(
            $"{RutaCelulares}/{celularId}/reserva",
            new ReservarCelularRequest(await ClienteAsync(admin), sena, metodo, null, null));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CelularDto>())!.ReservaActiva!.Id;
    }

    /// <summary>Vende el celular (con la reserva activa, si tiene); devuelve el id de la venta.</summary>
    public static async Task<Guid> VenderCelularAsync(TestApi api, HttpClient admin, Guid celularId, decimal precio, string metodo)
    {
        var respuesta = await admin.PostAsJsonAsync(
            $"{RutaCelulares}/{celularId}/venta", new VenderCelularRequest(null, precio, metodo, "30_dias"));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return await AyudasCompras.EnLaBaseAsync(
            api, db => db.VentasCelular.Where(v => v.CelularId == celularId).Select(v => v.Id).SingleAsync());
    }

    public static async Task<VentaDeMostradorDto> VentaMostradorAsync(HttpClient admin, Guid varianteId, int cantidad, string metodo)
    {
        var respuesta = await admin.PostAsJsonAsync(
            "/api/v1/mostrador/ventas",
            new RegistrarVentaRequest([new ItemDeVentaRequest(varianteId, cantidad, null)], metodo));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<VentaDeMostradorDto>())!;
    }

    /// <summary>Lo que tiene que haber en el cajón, comprobando que cierre con el último conteo y con lo que entró y salió.</summary>
    public static async Task<EfectivoDto> EfectivoAsync(HttpClient http)
    {
        var efectivo = (await http.GetFromJsonAsync<EfectivoDto>($"{Ruta}/efectivo"))!;
        Assert.Equal(efectivo.TieneQueHaber, (efectivo.UltimoConteo?.Contado ?? 0m) + efectivo.Entro - efectivo.Salio);
        Assert.Equal(Math.Min(efectivo.CantidadDeMovimientos, 200), efectivo.Movimientos.Count);
        if (efectivo.CantidadDeMovimientos <= 200)
        {
            Assert.Equal(efectivo.Entro - efectivo.Salio, efectivo.Movimientos.Sum(m => m.EfectoSobreSaldo));
        }

        return efectivo;
    }

    public static Task<HttpResponseMessage> EnviarConteoAsync(HttpClient http, decimal? contado, decimal? esperado, string? nota = null) =>
        http.PostAsJsonAsync($"{Ruta}/efectivo/conteos", new ContarEfectivoRequest(contado, esperado, nota));

    public static async Task<ConteoDto> ContarAsync(HttpClient http, decimal contado, decimal esperado, string? nota = null)
    {
        var respuesta = await EnviarConteoAsync(http, contado, esperado, nota);
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<ConteoDto>())!;
    }

    public static Task<HttpResponseMessage> AnularMostradorAsync(HttpClient admin, Guid ventaId) =>
        admin.PostAsJsonAsync($"/api/v1/mostrador/ventas/{ventaId}/anular", new AnularVentaRequest("El cliente se arrepintió"));
}

/// <summary>
/// S31: cada cobro y devolución existente escribe exactamente un movimiento en la cuenta que le corresponde, en la misma
/// transacción; los reintentos no duplican; el libro es único en la base; lectura de cuentas y movimientos con finanzas.ver.
/// </summary>
public class FinanzasEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasFinanzas.Ruta;

    [Fact]
    public async Task Las_cuentas_y_el_mapa_metodo_cuenta_vienen_sembrados_como_el_dominio()
    {
        using var api = await TestApi.CrearAsync(postgres);

        var cuentas = await api.ClienteAdministrador().GetFromJsonAsync<List<CuentaDeDineroDto>>($"{Ruta}/cuentas");

        Assert.Equal(
            [("efectivo", "Efectivo", true), ("banco", "Banco", false), ("mercado_pago", "Mercado Pago", false)],
            cuentas!.Select(c => (c.Codigo, c.Nombre, c.EsEfectivo)).ToList());
        Assert.All(cuentas, c => Assert.True(c.Activa));
        Assert.All(cuentas, c => Assert.Equal(0m, c.Saldo));
        var mapa = await AyudasCompras.EnLaBaseAsync(api, db =>
            (from m in db.CuentasMetodosDePago
             join c in db.CuentasDeDinero on m.CuentaId equals c.Id
             select new { m.MetodoPago, c.Codigo }).ToDictionaryAsync(x => x.MetodoPago, x => x.Codigo));
        Assert.Equal(
            CuentasDeDineroPorDefecto.CuentaPorMetodo.OrderBy(x => x.Key, StringComparer.Ordinal),
            mapa.OrderBy(x => x.Key, StringComparer.Ordinal));
    }

    [Fact]
    public async Task La_entrega_de_una_reparacion_escribe_un_ingreso_y_el_reintento_no_duplica()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "listo_para_retirar");

        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.EntregarAsync(admin, orden.Id, "30_dias", 45_000m, "tarjeta_debito")).StatusCode);
        // Doble envío del mismo cobro: la orden ya está entregada (409) y el libro sigue con un solo movimiento.
        var reintento = await AyudasOrdenes.EntregarAsync(admin, orden.Id, "30_dias", 45_000m, "tarjeta_debito");
        Assert.Equal(HttpStatusCode.Conflict, reintento.StatusCode);

        var (cobro, cuenta) = Assert.Single(await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Reparacion, orden.Id));
        Assert.Equal("banco", cuenta);
        Assert.Equal(
            (TiposDeMovimientoDeDinero.Ingreso, 45_000m, CategoriasDeMovimientoDeDinero.Reparacion, $"Reparación {orden.Numero}"),
            (cobro.Tipo, cobro.Monto, cobro.Categoria, cobro.Descripcion));
        Assert.NotNull(cobro.UsuarioId);

        // Devolución sin reparar sin cobro: no hay plata, no hay movimiento.
        var sinReparar = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, sinReparar.Id, "devolucion_sin_reparar");
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.EntregarAsync(admin, sinReparar.Id, null, null, null)).StatusCode);
        Assert.Empty(await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Reparacion, sinReparar.Id));
    }

    [Fact]
    public async Task Registrar_otra_vez_el_mismo_cobro_no_duplica_y_la_base_rechaza_un_duplicado_directo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var ordenId = await AyudasFinanzas.ReparacionEntregadaAsync(admin, 8_000m, "efectivo");

        // El registrador con el mismo cobro (origen, id, tipo), en otra unidad de trabajo: no falla y no escribe nada.
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var registrador = scope.ServiceProvider.GetRequiredService<RegistradorDeMovimientosDeDinero>();
            var error = await registrador.RegistrarIngresoPorMetodoPagoAsync(
                "mercado_pago", 8_000m, CategoriasDeMovimientoDeDinero.Reparacion, OrigenesDeMovimientoDeDinero.Reparacion, ordenId,
                "Reintento", null, DateTimeOffset.UtcNow, default);
            Assert.Null(error);
            await scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>().SaveChangesAsync();
        }

        Assert.Single(await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Reparacion, ordenId));

        // Saltando la aplicación, el índice único de la base no deja escribir el mismo cobro dos veces.
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        var duplicado = await Assert.ThrowsAsync<DbUpdateException>(() => AyudasCompras.EnLaBaseAsync(api, db =>
        {
            db.MovimientosDeDinero.Add(MovimientoDeDinero.Crear(
                Domain.Locales.LocalesDeSistema.PrincipalId, efectivo, DateTimeOffset.UtcNow, TiposDeMovimientoDeDinero.Ingreso,
                CategoriasDeMovimientoDeDinero.Reparacion, 1m, OrigenesDeMovimientoDeDinero.Reparacion, ordenId, null, null,
                DateTimeOffset.UtcNow));
            return db.SaveChangesAsync();
        }));
        Assert.Contains("IX_movimientos_dinero_origen_unico", duplicado.InnerException!.Message);
    }

    [Fact]
    public async Task Sena_venta_con_saldo_y_devolucion_de_sena_van_a_sus_cuentas()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        // Reserva con seña por Mercado Pago y venta con saldo por transferencia: seña + saldo = precio, sin doble conteo.
        var vendido = await AyudasFinanzas.CelularDisponibleAsync(admin, "355260181590838");
        var reservaVendida = await AyudasFinanzas.ReservarAsync(admin, vendido.Id, 180_000m, "mercado_pago");
        var ventaId = await AyudasFinanzas.VenderCelularAsync(api, admin, vendido.Id, 900_000m, "transferencia_bancaria");

        var (sena, cuentaSena) = Assert.Single(await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Sena, reservaVendida));
        Assert.Equal(("mercado_pago", TiposDeMovimientoDeDinero.Ingreso, 180_000m), (cuentaSena, sena.Tipo, sena.Monto));
        Assert.Equal(CategoriasDeMovimientoDeDinero.SenaReserva, sena.Categoria);
        var (saldo, cuentaSaldo) = Assert.Single(await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.VentaCelular, ventaId));
        Assert.Equal(("banco", TiposDeMovimientoDeDinero.Ingreso, 720_000m), (cuentaSaldo, saldo.Tipo, saldo.Monto));
        Assert.Equal(CategoriasDeMovimientoDeDinero.VentaCelular, saldo.Categoria);

        // Reserva cancelada y seña devuelta: egreso en la misma cuenta (efectivo); retenida no mueve plata.
        var devuelto = await AyudasFinanzas.CelularDisponibleAsync(admin, "350166131860913");
        var reservaDevuelta = await AyudasFinanzas.ReservarAsync(admin, devuelto.Id, 50_000m, "efectivo");
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/{devuelto.Id}/reserva/cancelar", new CancelarReservaRequest("No vino")))
                .StatusCode);
        var decidir = $"{AyudasFinanzas.RutaCelulares}/reservas/{reservaDevuelta}/sena";
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync(decidir, new DecidirSenaRequest("devuelta"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(decidir, new DecidirSenaRequest("devuelta"))).StatusCode);

        var movimientos = await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Sena, reservaDevuelta);
        Assert.Equal(
            [
                ("efectivo", TiposDeMovimientoDeDinero.Ingreso, 50_000m, CategoriasDeMovimientoDeDinero.SenaReserva),
                ("efectivo", TiposDeMovimientoDeDinero.Egreso, 50_000m, CategoriasDeMovimientoDeDinero.SenaReserva),
            ],
            movimientos.Select(x => (x.Cuenta, x.Movimiento.Tipo, x.Movimiento.Monto, x.Movimiento.Categoria)).ToList());

        var retenido = await AyudasFinanzas.CelularDisponibleAsync(admin, "353909960308240");
        var reservaRetenida = await AyudasFinanzas.ReservarAsync(admin, retenido.Id, 30_000m, "efectivo");
        await admin.PostAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/{retenido.Id}/reserva/cancelar", new CancelarReservaRequest("No vino"));
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{AyudasFinanzas.RutaCelulares}/reservas/{reservaRetenida}/sena", new DecidirSenaRequest("retenida")))
                .StatusCode);
        Assert.Single(await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Sena, reservaRetenida));
    }

    [Fact]
    public async Task Mostrador_cobra_en_la_cuenta_del_metodo_y_la_anulacion_genera_el_egreso()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda MagSafe", stockInicial: 10, costo: 100m);

        var venta = await AyudasFinanzas.VentaMostradorAsync(admin, variante, 2, "tarjeta_credito");
        var (ingreso, cuenta) = Assert.Single(await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Mostrador, venta.Id));
        Assert.Equal(("banco", TiposDeMovimientoDeDinero.Ingreso, 20_000m), (cuenta, ingreso.Tipo, ingreso.Monto));
        Assert.Equal($"Venta mostrador {venta.Numero}", ingreso.Descripcion);

        Assert.Equal(HttpStatusCode.OK, (await AyudasFinanzas.AnularMostradorAsync(admin, venta.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await AyudasFinanzas.AnularMostradorAsync(admin, venta.Id)).StatusCode);

        var movimientos = await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Mostrador, venta.Id);
        Assert.Equal(2, movimientos.Count);
        var (egreso, cuentaEgreso) = movimientos.Single(x => x.Movimiento.Tipo == TiposDeMovimientoDeDinero.Egreso);
        Assert.Equal(("banco", 20_000m, CategoriasDeMovimientoDeDinero.VentaMostrador), (cuentaEgreso, egreso.Monto, egreso.Categoria));
        Assert.Equal($"Anulación venta mostrador {venta.Numero}", egreso.Descripcion);

        // Saldo del banco: entró y salió lo mismo.
        var cuentas = await admin.GetFromJsonAsync<List<CuentaDeDineroDto>>($"{Ruta}/cuentas");
        Assert.Equal(0m, cuentas!.Single(c => c.Codigo == "banco").Saldo);
    }

    [Fact]
    public async Task Compra_pagada_genera_egreso_mercaderia_y_su_anulacion_el_reverso()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var proveedor = await AyudasCompras.ProveedorAsync(admin, "Distribuidora Rosario");
        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto");
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");

        var pagada = await admin.PostAsJsonAsync(
            AyudasCompras.RutaCompras,
            new RegistrarCompraRequest(proveedor, [new ItemDeCompraRequest(variante, 3, 25_000.50m)], CuentaPagoId: banco));
        Assert.Equal(HttpStatusCode.Created, pagada.StatusCode);
        var compra = (await pagada.Content.ReadFromJsonAsync<CompraDto>())!;

        var (egreso, cuenta) = Assert.Single(await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Compra, compra.Id));
        Assert.Equal(
            ("banco", TiposDeMovimientoDeDinero.Egreso, 75_001.50m, CategoriasDeMovimientoDeDinero.Mercaderia, $"Compra {compra.Numero}"),
            (cuenta, egreso.Tipo, egreso.Monto, egreso.Categoria, egreso.Descripcion));

        var anulada = await admin.PostAsJsonAsync($"{AyudasCompras.RutaCompras}/{compra.Id}/anular", new AnularCompraRequest("Vino fallada"));
        Assert.Equal(HttpStatusCode.OK, anulada.StatusCode);
        var reverso = (await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Compra, compra.Id))
            .Single(x => x.Movimiento.Tipo == TiposDeMovimientoDeDinero.Ingreso);
        Assert.Equal(("banco", 75_001.50m, CategoriasDeMovimientoDeDinero.Mercaderia), (reverso.Cuenta, reverso.Movimiento.Monto, reverso.Movimiento.Categoria));

        // Sin "Pagada con": no mueve plata, ni al registrar ni al anular.
        var sinPago = await AyudasCompras.ComprarAsync(admin, proveedor, (variante, 1, 1_000m));
        var compraSinPago = (await sinPago.Content.ReadFromJsonAsync<CompraDto>())!;
        await admin.PostAsJsonAsync($"{AyudasCompras.RutaCompras}/{compraSinPago.Id}/anular", new AnularCompraRequest("Error de carga"));
        Assert.Empty(await AyudasFinanzas.DeAsync(api, OrigenesDeMovimientoDeDinero.Compra, compraSinPago.Id));

        // Cuenta que no existe: 400 y la compra no se registra.
        var comprasAntes = await AyudasCompras.EnLaBaseAsync(api, db => db.Compras.CountAsync());
        var cuentaMala = await admin.PostAsJsonAsync(
            AyudasCompras.RutaCompras,
            new RegistrarCompraRequest(proveedor, [new ItemDeCompraRequest(variante, 1, 1_000m)], CuentaPagoId: Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.BadRequest, cuentaMala.StatusCode);
        Assert.Equal("cuenta_inexistente", await AyudasCompras.CodigoAsync(cuentaMala));
        Assert.Equal(comprasAntes, await AyudasCompras.EnLaBaseAsync(api, db => db.Compras.CountAsync()));
    }

    [Fact]
    public async Task Si_el_movimiento_falla_el_cobro_no_queda_registrado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Cargador 20W", stockInicial: 5);
        // Sin cuenta para tarjeta de crédito (el dueño la borró del mapa): la venta no se puede cobrar.
        await AyudasCompras.EnLaBaseAsync(api, db =>
            db.CuentasMetodosDePago.Where(m => m.MetodoPago == "tarjeta_credito").ExecuteDeleteAsync());

        var respuesta = await admin.PostAsJsonAsync(
            "/api/v1/mostrador/ventas", new RegistrarVentaRequest([new ItemDeVentaRequest(variante, 1, null)], "tarjeta_credito"));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("cuenta_no_configurada", await AyudasCompras.CodigoAsync(respuesta));
        Assert.Equal(0, await AyudasCompras.EnLaBaseAsync(api, db => db.VentasMostrador.CountAsync()));
        Assert.Equal(5, (await AyudasCompras.StockAsync(api, variante)).Stock);
        Assert.Empty(await AyudasFinanzas.MovimientosAsync(api));
    }

    [Fact]
    public async Task Cuentas_con_saldo_y_movimientos_paginados_con_filtros()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var orden1 = await AyudasFinanzas.ReparacionEntregadaAsync(admin, 10_000m, "efectivo");
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 20_000m, "efectivo");
        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Templado", stockInicial: 10);
        var venta = await AyudasFinanzas.VentaMostradorAsync(admin, variante, 1, "mercado_pago");
        await AyudasFinanzas.AnularMostradorAsync(admin, venta.Id);

        var cuentas = (await admin.GetFromJsonAsync<List<CuentaDeDineroDto>>($"{Ruta}/cuentas"))!;
        Assert.Equal(
            [("efectivo", 30_000m), ("banco", 0m), ("mercado_pago", 0m)],
            cuentas.Select(c => (c.Codigo, c.Saldo)).ToList());

        var todos = (await admin.GetFromJsonAsync<PagedResult<MovimientoDeDineroDto>>($"{Ruta}/movimientos"))!;
        Assert.Equal(4, todos.TotalCount);
        Assert.True(todos.Items.Zip(todos.Items.Skip(1)).All(p => p.First.Fecha >= p.Second.Fecha));
        var egreso = todos.Items.Single(m => m.Tipo == TiposDeMovimientoDeDinero.Egreso);
        Assert.Equal((-10_000m, "Mercado Pago"), (egreso.EfectoSobreSaldo, egreso.CuentaNombre));

        var efectivo = cuentas.Single(c => c.Codigo == "efectivo").Id;
        var deEfectivo = (await admin.GetFromJsonAsync<PagedResult<MovimientoDeDineroDto>>(
            $"{Ruta}/movimientos?cuentaId={efectivo}&sortBy=monto&sortDirection=asc&page=1&pageSize=1"))!;
        Assert.Equal((2, 2, 1), (deEfectivo.TotalCount, deEfectivo.TotalPages, deEfectivo.Items.Count));
        Assert.Equal(orden1, deEfectivo.Items.Single().OrigenId);

        var deMostrador = (await admin.GetFromJsonAsync<PagedResult<MovimientoDeDineroDto>>($"{Ruta}/movimientos?origen=mostrador"))!;
        Assert.Equal(2, deMostrador.TotalCount);
        Assert.All(deMostrador.Items, m => Assert.Equal(venta.Id, m.OrigenId));

        var hoy = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime);
        Assert.Equal(4, (await admin.GetFromJsonAsync<PagedResult<MovimientoDeDineroDto>>(
            $"{Ruta}/movimientos?desde={hoy:yyyy-MM-dd}&hasta={hoy:yyyy-MM-dd}"))!.TotalCount);
        Assert.Equal(0, (await admin.GetFromJsonAsync<PagedResult<MovimientoDeDineroDto>>(
            $"{Ruta}/movimientos?desde={hoy.AddDays(1):yyyy-MM-dd}"))!.TotalCount);

        foreach (var (consulta, codigo) in new[]
        {
            ("origen=venta", "origen_invalido"),
            ($"desde={hoy:yyyy-MM-dd}&hasta={hoy.AddDays(-1):yyyy-MM-dd}", "rango_invalido"),
            ("sortBy=cuenta", "orden_invalido"),
            ("sortDirection=arriba", "orden_invalido"),
        })
        {
            var respuesta = await admin.GetAsync($"{Ruta}/movimientos?{consulta}");
            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            Assert.Equal(codigo, await AyudasCompras.CodigoAsync(respuesta));
        }
    }

    [Fact]
    public async Task Solo_quien_tiene_finanzas_ver_lee_las_cuentas_y_los_movimientos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@puntoios.test", RolesDeSistema.GestionId));
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@puntoios.test", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@puntoios.test", RolesDeSistema.TecnicoId));
        var soloCaja = await AyudasCompras.UsuarioConPermisosAsync(api, "caja@puntoios.test", Permisos.CajaOperar);
        var conVer = await AyudasCompras.UsuarioConPermisosAsync(api, "ver@puntoios.test", Permisos.FinanzasVer);

        foreach (var ruta in new[] { $"{Ruta}/cuentas", $"{Ruta}/movimientos" })
        {
            Assert.Equal(HttpStatusCode.OK, (await api.ClienteAdministrador().GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await gestion.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await conVer.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await recepcion.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await soloCaja.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(ruta)).StatusCode);
        }
    }
}
