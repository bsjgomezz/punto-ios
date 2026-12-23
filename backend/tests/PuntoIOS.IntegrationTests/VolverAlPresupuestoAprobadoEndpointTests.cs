using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Repuestos del stock cuando se elimina una versión nueva del presupuesto y vuelve a valer la aprobada: se apartan otra
/// vez, y al terminar bajan del stock con su costo. También el aviso de stock bajo y el mensaje de faltante al terminar.
/// </summary>
public class VolverAlPresupuestoAprobadoEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasOrdenes.Ruta;

    private static ItemPresupuestoRequest DelStock(Guid varianteId, int cantidad = 1, decimal monto = 0m) =>
        new(null, "repuesto", monto, VarianteId: varianteId, Cantidad: cantidad);

    private static async Task PresupuestarAsync(HttpClient admin, Guid ordenId, params ItemPresupuestoRequest[] items)
    {
        var respuesta = await admin.PostAsJsonAsync($"{Ruta}/{ordenId}/presupuestos", new CrearVersionPresupuestoRequest([.. items], true));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    private static Task<HttpResponseMessage> EliminarAsync(HttpClient admin, Guid ordenId) =>
        admin.DeleteAsync($"{Ruta}/{ordenId}/presupuestos/vigente");

    /// <summary>Orden con ese presupuesto del stock ya aprobado.</summary>
    private static async Task<Guid> AprobadaAsync(HttpClient admin, params ItemPresupuestoRequest[] items)
    {
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, EstadosDeReparacion.Diagnosticando);
        await PresupuestarAsync(admin, orden.Id, items);
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.ResponderAsync(admin, orden.Id, true)).StatusCode);
        return orden.Id;
    }

    private static Task<(int Stock, int Reservado)> StockAsync(TestApi api, Guid varianteId) =>
        AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            var variante = await db.VariantesProducto.AsNoTracking().SingleAsync(v => v.Id == varianteId);
            return (variante.StockActual, variante.StockReservado);
        });

    private static Task<HttpResponseMessage> AjustarAsync(HttpClient admin, Guid productoId, Guid varianteId, int cantidad) =>
        admin.PostAsJsonAsync(
            $"{AyudasCompras.RutaAccesorios}/{productoId}/variantes/{varianteId}/movimientos",
            new RegistrarMovimientoRequest("ajuste_negativo", cantidad, "Rota"));

    [Fact]
    public async Task Eliminar_la_version_nueva_vuelve_a_apartar_el_repuesto_y_al_terminar_baja_con_su_costo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 1, 15000m);
        var ordenId = await AprobadaAsync(admin, DelStock(pantalla));
        await PresupuestarAsync(admin, ordenId, DelStock(pantalla, 1, 40000m));
        Assert.Equal((1, 0), await StockAsync(api, pantalla));

        var orden = await AyudasOrdenes.OrdenDeAsync(await EliminarAsync(admin, ordenId));

        Assert.Equal(EstadosDeReparacion.Aprobado, orden.Estado);
        Assert.Equal((1, 1), await StockAsync(api, pantalla));

        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.TerminarAsync(admin, ordenId)).StatusCode);
        Assert.Equal((0, 0), await StockAsync(api, pantalla));
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.EntregarAsync(admin, ordenId, "30_dias", 30000m)).StatusCode);
        var hoy = DateTime.UtcNow.AddHours(-3);
        var resumen = (await admin.GetFromJsonAsync<ResumenFinancieroDto>(
            $"/api/v1/finanzas/resumen?desde={hoy.AddDays(-1):yyyy-MM-dd}&hasta={hoy.AddDays(1):yyyy-MM-dd}"))!;
        Assert.Equal(15000m, resumen.CostoDeLoVendido.Reparaciones);
        Assert.Equal(15000m, resumen.GananciaBruta);
    }

    [Fact]
    public async Task Si_el_repuesto_ya_no_esta_responde_409_con_su_nombre_y_no_elimina_nada()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (producto, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 1, 15000m);
        var (_, bateria) = await AyudasCompras.ProductoConVarianteAsync(admin, "Batería iPhone 13", "repuesto", 3, 8000m);
        var ordenId = await AprobadaAsync(admin, DelStock(pantalla), DelStock(bateria));
        await PresupuestarAsync(admin, ordenId, DelStock(bateria));
        Assert.Equal(HttpStatusCode.Created, (await AjustarAsync(admin, producto, pantalla, 1)).StatusCode);

        var respuesta = await EliminarAsync(admin, ordenId);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("repuesto_sin_stock", problema.GetProperty("codigo").GetString());
        Assert.Contains("Pantalla iPhone 13", problema.ToString());
        Assert.DoesNotContain("Batería iPhone 13", problema.ToString());
        var orden = (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{ordenId}"))!;
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, orden.Estado);
        Assert.Equal((0, 0), await StockAsync(api, pantalla));
        Assert.Equal((3, 0), await StockAsync(api, bateria));
        Assert.Equal(0, await AyudasCompras.EnLaBaseAsync(api, db => db.VersionesPresupuesto.CountAsync(v => v.EliminadaEn != null)));
    }

    [Fact]
    public async Task Lo_que_ya_faltaba_al_aprobar_no_impide_volver_a_ese_presupuesto()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 1, 15000m);
        var ordenId = await AprobadaAsync(admin, DelStock(pantalla, 2));
        Assert.Equal((1, 1), await StockAsync(api, pantalla));
        await PresupuestarAsync(admin, ordenId, DelStock(pantalla));

        var orden = await AyudasOrdenes.OrdenDeAsync(await EliminarAsync(admin, ordenId));

        Assert.Equal(EstadosDeReparacion.Aprobado, orden.Estado);
        Assert.Equal((1, 1), await StockAsync(api, pantalla));
    }

    [Fact]
    public async Task Ir_y_volver_varias_veces_y_una_respuesta_tardia_no_duplican_lo_apartado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 5, 15000m);
        var ordenId = await AprobadaAsync(admin, DelStock(pantalla, 2));
        for (var vuelta = 0; vuelta < 2; vuelta++)
        {
            await PresupuestarAsync(admin, ordenId, DelStock(pantalla, 3));
            await PresupuestarAsync(admin, ordenId, DelStock(pantalla, 4));
            Assert.Equal((5, 0), await StockAsync(api, pantalla));
            Assert.Equal(
                EstadosDeReparacion.EsperandoAprobacion, (await AyudasOrdenes.OrdenDeAsync(await EliminarAsync(admin, ordenId))).Estado);
            Assert.Equal((5, 0), await StockAsync(api, pantalla));
            Assert.Equal(EstadosDeReparacion.Aprobado, (await AyudasOrdenes.OrdenDeAsync(await EliminarAsync(admin, ordenId))).Estado);
            Assert.Equal((5, 2), await StockAsync(api, pantalla));
        }

        // La respuesta que llega tarde (el presupuesto ya volvió a estar aprobado) no aparta de nuevo ni libera.
        Assert.Equal(HttpStatusCode.Conflict, (await AyudasOrdenes.ResponderAsync(admin, ordenId, true)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await AyudasOrdenes.ResponderAsync(admin, ordenId, false)).StatusCode);
        Assert.Equal((5, 2), await StockAsync(api, pantalla));

        // Eliminar un borrador con la orden aprobada tampoco toca lo apartado.
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{Ruta}/{ordenId}/presupuestos", new CrearVersionPresupuestoRequest([DelStock(pantalla)], false))).StatusCode);
        Assert.Equal(EstadosDeReparacion.Aprobado, (await AyudasOrdenes.OrdenDeAsync(await EliminarAsync(admin, ordenId))).Estado);
        Assert.Equal((5, 2), await StockAsync(api, pantalla));

        // Y rechazar una versión nueva deja todo libre.
        await PresupuestarAsync(admin, ordenId, DelStock(pantalla, 1));
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.ResponderAsync(admin, ordenId, false)).StatusCode);
        Assert.Equal((5, 0), await StockAsync(api, pantalla));
    }

    [Fact]
    public async Task Volver_al_aprobado_mientras_otra_orden_aprueba_el_ultimo_repuesto_nunca_lo_aparta_dos_veces()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 1, 15000m);
        var ordenId = await AprobadaAsync(admin, DelStock(pantalla));
        await PresupuestarAsync(admin, ordenId, DelStock(pantalla, 1, 40000m));
        var otra = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, otra.Id, EstadosDeReparacion.Diagnosticando);
        await PresupuestarAsync(admin, otra.Id, DelStock(pantalla));

        var respuestas = await Task.WhenAll(
            EliminarAsync(api.ClienteAdministrador(), ordenId), AyudasOrdenes.ResponderAsync(api.ClienteAdministrador(), otra.Id, true));

        Assert.True(respuestas[0].StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict, $"{respuestas[0].StatusCode}");
        Assert.Equal(HttpStatusCode.OK, respuestas[1].StatusCode);
        Assert.Equal((1, 1), await StockAsync(api, pantalla));
    }

    [Fact]
    public async Task Al_consumir_el_repuesto_y_cruzar_el_minimo_llega_el_aviso_de_stock_bajo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (producto, bateria) = await AyudasCompras.ProductoConVarianteAsync(admin, "Batería iPhone 11", "repuesto", 3, 8000m, 2);
        var ordenId = await AprobadaAsync(admin, DelStock(bateria));

        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.TerminarAsync(admin, ordenId)).StatusCode);

        var avisos = await AyudasCompras.EnLaBaseAsync(
            api, db => db.Notificaciones.AsNoTracking().Where(n => n.Tipo == TiposDeNotificacion.StockBajo).ToListAsync());
        var aviso = Assert.Single(avisos);
        Assert.Equal($"/repuestos/{producto}", aviso.Enlace);
    }

    [Fact]
    public async Task Al_no_alcanzar_el_mensaje_dice_lo_que_de_verdad_hay_disponible()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone X", "repuesto", 1, 8000m);
        await AprobadaAsync(admin, DelStock(pantalla));
        var segunda = await AprobadaAsync(admin, DelStock(pantalla));

        var respuesta = await AyudasOrdenes.TerminarAsync(admin, segunda);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.Contains("hay 0 de 1", cuerpo);
    }
}
