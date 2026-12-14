using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Application.Features.Reparaciones.AjustesDelPresupuesto;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// S30a / S30a-bis: repuestos del stock en el presupuesto. Reserva al aprobar (aunque falte stock), consumo al terminar,
/// liberación al rechazar o cancelar, concurrencia sobre la misma variante y la regla de precio con y sin bloqueo.
/// </summary>
public class RepuestosDeReparacionEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasOrdenes.Ruta;

    private static ItemPresupuestoRequest DelStock(Guid varianteId, int cantidad = 1, decimal monto = 0m) =>
        new(null, "repuesto", monto, VarianteId: varianteId, Cantidad: cantidad);

    /// <summary>Orden nueva llevada a diagnóstico, con un presupuesto enviado con esos ítems.</summary>
    private static async Task<Guid> OrdenPresupuestadaAsync(HttpClient admin, params ItemPresupuestoRequest[] items)
    {
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "diagnosticando");
        var presupuestada = await admin.PostAsJsonAsync(
            $"{Ruta}/{orden.Id}/presupuestos", new CrearVersionPresupuestoRequest([.. items], true));
        Assert.Equal(HttpStatusCode.OK, presupuestada.StatusCode);
        return orden.Id;
    }

    private static async Task AprobarAsync(HttpClient admin, Guid ordenId) =>
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.ResponderAsync(admin, ordenId, true)).StatusCode);

    private static async Task<OrdenReparacionDto> OrdenAsync(HttpClient admin, Guid ordenId) =>
        (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{ordenId}"))!;

    private static Task<(int Stock, int Reservado)> StockYReservadoAsync(TestApi api, Guid varianteId) =>
        AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            var variante = await db.VariantesProducto.AsNoTracking().SingleAsync(v => v.Id == varianteId);
            return (variante.StockActual, variante.StockReservado);
        });

    [Fact]
    public async Task El_item_del_stock_toma_descripcion_costo_y_precio_sugerido_del_servidor()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 3, 15000m);

        var ordenId = await OrdenPresupuestadaAsync(admin, DelStock(pantalla, 2));

        var item = Assert.Single((await OrdenAsync(admin, ordenId)).PresupuestoVigente!.Items);
        Assert.Equal("Pantalla iPhone 13 Única", item.Descripcion);
        Assert.Equal(pantalla, item.VarianteId);
        Assert.Equal(2, item.Cantidad);
        Assert.Equal(15000m, item.CostoUnitario);
        Assert.Equal(60000m, item.Monto); // 15.000 × 2 unidades × 2 (multiplicador por defecto)
    }

    [Fact]
    public async Task Aprobar_reserva_el_stock_y_terminar_lo_consume()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 3, 15000m);
        var ordenId = await OrdenPresupuestadaAsync(admin, DelStock(pantalla, 2));

        Assert.Equal((3, 0), await StockYReservadoAsync(api, pantalla)); // enviar no reserva
        await AprobarAsync(admin, ordenId);

        Assert.Equal((3, 2), await StockYReservadoAsync(api, pantalla));
        var reserva = Assert.Single((await OrdenAsync(admin, ordenId)).RepuestosReservados);
        Assert.Equal((EstadosDeReservaDeRepuesto.Reservada, 2, 2, false),
            (reserva.Estado, reserva.Cantidad, reserva.CantidadReservada, reserva.Faltante));

        var terminada = await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.TerminarAsync(admin, ordenId));

        Assert.Equal("listo_para_retirar", terminada.Estado);
        Assert.Equal(EstadosDeReservaDeRepuesto.Consumida, Assert.Single(terminada.RepuestosReservados).Estado);
        Assert.Equal((1, 0), await StockYReservadoAsync(api, pantalla));
        var (stock, _, suma) = await AyudasCompras.StockAsync(api, pantalla);
        Assert.Equal(stock, suma);
        var consumo = await AyudasCompras.EnLaBaseAsync(api, db => db.MovimientosStock.AsNoTracking()
            .SingleAsync(m => m.VarianteId == pantalla && m.Tipo == "consumo_reparacion"));
        Assert.Equal(2, consumo.Cantidad);
        Assert.Equal($"Orden {terminada.Numero}", consumo.Motivo);
    }

    [Fact]
    public async Task Sin_stock_suficiente_la_aprobacion_igual_se_registra_y_avisa_el_faltante()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, bateria) = await AyudasCompras.ProductoConVarianteAsync(admin, "Batería iPhone 11", "repuesto", 1, 8000m);
        var ordenId = await OrdenPresupuestadaAsync(admin, DelStock(bateria, 3));

        await AprobarAsync(admin, ordenId);

        var orden = await OrdenAsync(admin, ordenId);
        Assert.Equal("aprobado", orden.Estado);
        var reserva = Assert.Single(orden.RepuestosReservados);
        Assert.Equal((3, 1, true), (reserva.Cantidad, reserva.CantidadReservada, reserva.Faltante));
        Assert.Equal((1, 1), await StockYReservadoAsync(api, bateria));
        Assert.True(await AyudasCompras.EnLaBaseAsync(api, db =>
            db.Notificaciones.AsNoTracking().AnyAsync(n => n.Tipo == TiposDeNotificacion.RepuestoFaltante)));

        // Terminar sin stock físico: 409 con la lista y la orden no se mueve.
        var terminar = await AyudasOrdenes.TerminarAsync(admin, ordenId);
        Assert.Equal(HttpStatusCode.Conflict, terminar.StatusCode);
        Assert.Equal("repuesto_sin_stock", await AyudasOrdenes.CodigoAsync(terminar));
        Assert.Equal("aprobado", (await OrdenAsync(admin, ordenId)).Estado);
        Assert.Equal((1, 1), await StockYReservadoAsync(api, bateria));

        // Con la compra cargada, ya se puede terminar.
        var proveedor = await AyudasCompras.ProveedorAsync(admin);
        Assert.Equal(HttpStatusCode.Created, (await AyudasCompras.ComprarAsync(admin, proveedor, (bateria, 2, 8000m))).StatusCode);
        Assert.Equal("listo_para_retirar", (await AyudasOrdenes.OrdenDeAsync(await AyudasOrdenes.TerminarAsync(admin, ordenId))).Estado);
        Assert.Equal((0, 0), await StockYReservadoAsync(api, bateria));
    }

    [Fact]
    public async Task Dos_items_del_mismo_repuesto_se_validan_juntos_al_terminar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, flex) = await AyudasCompras.ProductoConVarianteAsync(admin, "Flex de carga", "repuesto", 3, 5000m);
        var ordenId = await OrdenPresupuestadaAsync(admin, DelStock(flex, 2), DelStock(flex, 2));

        await AprobarAsync(admin, ordenId);

        Assert.Equal((3, 3), await StockYReservadoAsync(api, flex));
        var terminar = await AyudasOrdenes.TerminarAsync(admin, ordenId);
        Assert.Equal(HttpStatusCode.Conflict, terminar.StatusCode);
        Assert.Equal("repuesto_sin_stock", await AyudasOrdenes.CodigoAsync(terminar));
        Assert.Equal((3, 3), await StockYReservadoAsync(api, flex));
    }

    [Fact]
    public async Task Rechazar_el_presupuesto_no_reserva_y_una_aprobada_no_se_puede_cancelar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, camara) = await AyudasCompras.ProductoConVarianteAsync(admin, "Cámara trasera", "repuesto", 2, 20000m);

        var rechazada = await OrdenPresupuestadaAsync(admin, DelStock(camara));
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.ResponderAsync(admin, rechazada, false)).StatusCode);
        Assert.Empty((await OrdenAsync(admin, rechazada)).RepuestosReservados);
        Assert.Equal((2, 0), await StockYReservadoAsync(api, camara));

        // Cancelar solo vale antes del diagnóstico (SDD §6): una orden aprobada conserva sus reservas.
        var aprobada = await OrdenPresupuestadaAsync(admin, DelStock(camara, 2));
        await AprobarAsync(admin, aprobada);
        Assert.Equal(HttpStatusCode.Conflict, (await AyudasOrdenes.CancelarAsync(admin, aprobada)).StatusCode);
        Assert.Equal(EstadosDeReservaDeRepuesto.Reservada, Assert.Single((await OrdenAsync(admin, aprobada)).RepuestosReservados).Estado);
        Assert.Equal((2, 2), await StockYReservadoAsync(api, camara));
    }

    [Fact]
    public async Task Una_version_nueva_enviada_desde_aprobado_libera_las_reservas_anteriores()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 12", "repuesto", 5, 10000m);
        var ordenId = await OrdenPresupuestadaAsync(admin, DelStock(pantalla, 2));
        await AprobarAsync(admin, ordenId);
        Assert.Equal((5, 2), await StockYReservadoAsync(api, pantalla));

        var nueva = await admin.PostAsJsonAsync(
            $"{Ruta}/{ordenId}/presupuestos", new CrearVersionPresupuestoRequest([DelStock(pantalla, 1)], true));
        Assert.Equal(HttpStatusCode.OK, nueva.StatusCode);

        Assert.Equal((5, 0), await StockYReservadoAsync(api, pantalla));
        Assert.Equal(EstadosDeReservaDeRepuesto.Liberada, Assert.Single((await OrdenAsync(admin, ordenId)).RepuestosReservados).Estado);

        await AprobarAsync(admin, ordenId);
        Assert.Equal((5, 1), await StockYReservadoAsync(api, pantalla));
    }

    [Fact]
    public async Task Dos_aprobaciones_simultaneas_no_reservan_mas_de_lo_que_hay()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        for (var ronda = 0; ronda < 3; ronda++)
        {
            var (_, unica) = await AyudasCompras.ProductoConVarianteAsync(admin, $"Pantalla última {ronda}", "repuesto", 1, 9000m);
            var primera = await OrdenPresupuestadaAsync(admin, DelStock(unica));
            var segunda = await OrdenPresupuestadaAsync(admin, DelStock(unica));

            var respuestas = await Task.WhenAll(
                AyudasOrdenes.ResponderAsync(api.ClienteAdministrador(), primera, true),
                AyudasOrdenes.ResponderAsync(api.ClienteAdministrador(), segunda, true));

            Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            Assert.Equal((1, 1), await StockYReservadoAsync(api, unica));
            var reservas = (await OrdenAsync(admin, primera)).RepuestosReservados
                .Concat((await OrdenAsync(admin, segunda)).RepuestosReservados)
                .ToList();
            Assert.Equal(2, reservas.Count);
            Assert.Equal(1, reservas.Sum(r => r.CantidadReservada));
            Assert.Single(reservas, r => r.Faltante);
        }
    }

    [Fact]
    public async Task Con_los_montos_bloqueados_el_servidor_exige_el_precio_regulado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 14", "repuesto", 2, 30000m);
        var ajustes = await admin.PutAsJsonAsync(
            $"{Ruta}/presupuesto/ajustes", new AjustesDePresupuestoRequest(2.5m, 25000m, true));
        Assert.Equal(HttpStatusCode.OK, ajustes.StatusCode);
        Assert.True((await ajustes.Content.ReadFromJsonAsync<AjustesDePresupuestoDto>())!.Bloqueado);

        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "diagnosticando");

        // Otro monto para el repuesto del stock o para la mano de obra: 409.
        foreach (var items in new List<ItemPresupuestoRequest>[]
                 {
                     [DelStock(pantalla, monto: 50000m)],
                     [DelStock(pantalla), new("Cambio de pantalla", "mano_obra", 10000m)],
                 })
        {
            var respuesta = await admin.PostAsJsonAsync($"{Ruta}/{orden.Id}/presupuestos", new CrearVersionPresupuestoRequest(items, true));
            Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
            Assert.Equal("monto_regulado", await AyudasOrdenes.CodigoAsync(respuesta));
        }

        // Sin monto o con el regulado: se acepta.
        var aceptada = await admin.PostAsJsonAsync(
            $"{Ruta}/{orden.Id}/presupuestos",
            new CrearVersionPresupuestoRequest([DelStock(pantalla), new("Cambio de pantalla", "mano_obra", 25000m)], true));
        Assert.Equal(HttpStatusCode.OK, aceptada.StatusCode);
        var montos = (await OrdenAsync(admin, orden.Id)).PresupuestoVigente!.Items.Select(i => i.Monto).ToList();
        Assert.Equal([75000m, 25000m], montos); // 30.000 × 2,5 + mano de obra base
    }
}
