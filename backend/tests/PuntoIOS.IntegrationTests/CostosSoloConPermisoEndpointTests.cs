using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Control;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Application.Features.Reparaciones.AjustesDelPresupuesto;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Lo que le cuestan los repuestos al local solo lo ve quien tiene el permiso de costos. Los demás igual arman y editan
/// presupuestos, y lo que no ven no se pierde.
/// </summary>
public class CostosSoloConPermisoEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasOrdenes.Ruta;
    private const string Ajustes = $"{Ruta}/presupuesto/ajustes";

    [Theory]
    [InlineData("tecnico")]
    [InlineData("recepcion")]
    public async Task Quien_no_ve_costos_edita_el_presupuesto_sin_verlos_ni_perderlos(string rol)
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var otro = api.Cliente(await api.RegistrarUsuarioAsync(
            "otro@x.com", rol == "tecnico" ? RolesDeSistema.TecnicoId : RolesDeSistema.RecepcionVentasId));
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 3, 15000m);
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "diagnosticando");
        var conector = (await AyudasProveedores.RepuestoAsync(admin, "Conector de carga", 9000m)) with { CostoUnitario = 4000m };
        await GuardarAsync(admin, orden.Id, conector, DelStock(pantalla));

        // No los ve en la orden ni en las versiones; sabe que están cargados.
        var vigente = (await otro.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{orden.Id}"))!.PresupuestoVigente!;
        var versiones = (await otro.GetFromJsonAsync<List<VersionDePresupuestoDto>>($"{Ruta}/{orden.Id}/presupuestos"))!;
        Assert.All(vigente.Items.Concat(versiones[0].Items), i => Assert.Null(i.CostoUnitario));
        Assert.All(vigente.Items, i => Assert.True(i.TieneCosto));

        // Lo reenvía tal como lo recibió, con otro precio y un trabajo más.
        var items = vigente.Items
            .Select(i => new ItemPresupuestoRequest(
                i.VarianteId is null ? i.Descripcion : null, i.Tipo, i.Monto + 500m, i.VarianteId is null ? i.Marca : null, i.Calidad,
                i.ProveedorId, i.VarianteId, i.Cantidad, i.CostoUnitario))
            .Append(new ItemPresupuestoRequest(null, "mano_obra", 20000m))
            .ToArray();
        var nueva = await GuardarAsync(otro, orden.Id, items);
        Assert.All(nueva.Items, i => Assert.Null(i.CostoUnitario));
        Assert.Equal([9500m, 30500m, 20000m], nueva.Items.Select(i => i.Monto));

        // El costo sigue guardado para quien lo puede ver.
        var paraElAdmin = (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{orden.Id}"))!.PresupuestoVigente!;
        Assert.Equal([4000m, 15000m, null], paraElAdmin.Items.Select(i => i.CostoUnitario));
        Assert.Equal([true, true, false], paraElAdmin.Items.Select(i => i.TieneCosto));
    }

    [Fact]
    public async Task Cada_repuesto_a_comprar_conserva_su_costo_y_uno_nuevo_no_hereda_el_de_otro()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId));
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "diagnosticando");
        var pantalla = await AyudasProveedores.RepuestoAsync(admin, "Pantalla", 100m);
        var flex = pantalla with { Descripcion = "Flex", Monto = 300m };
        var tapa = pantalla with { Descripcion = "Tapa", Monto = 400m };
        await GuardarAsync(
            admin, orden.Id,
            pantalla with { CostoUnitario = 10m }, pantalla with { CostoUnitario = 20m },
            flex with { CostoUnitario = 30m }, tapa with { CostoUnitario = 40m });

        // Otro orden, una descripción corregida, un precio cambiado, un repuesto nuevo y uno con el costo que el técnico sí sabe.
        await GuardarAsync(
            tecnico, orden.Id,
            tapa with { Descripcion = "Tapa trasera" }, pantalla, pantalla,
            pantalla with { Descripcion = "Cámara", Monto = 999m }, flex with { Monto = 350m },
            pantalla with { Descripcion = "Parlante", Monto = 500m, CostoUnitario = 77m });

        async Task<decimal?[]> CostosAsync() =>
            [.. (await admin.GetFromJsonAsync<OrdenReparacionDto>($"{Ruta}/{orden.Id}"))!.PresupuestoVigente!.Items.Select(i => i.CostoUnitario)];
        Assert.Equal([40m, 10m, 20m, null, 30m, 77m], await CostosAsync());

        // Eliminar la versión y armarla de nuevo tampoco pierde el costo de lo que es igual.
        Assert.Equal(HttpStatusCode.OK, (await tecnico.DeleteAsync($"{Ruta}/{orden.Id}/presupuestos/vigente")).StatusCode);
        await GuardarAsync(tecnico, orden.Id, pantalla with { Descripcion = "Parlante", Monto = 600m });
        Assert.Equal([77m], await CostosAsync());

        // Quien ve los costos y lo deja vacío, lo borra.
        await GuardarAsync(admin, orden.Id, pantalla with { Descripcion = "Parlante", Monto = 600m });
        Assert.Equal([null], await CostosAsync());
    }

    [Fact]
    public async Task Con_los_montos_regulados_el_tecnico_reenvia_sin_monto_y_el_servidor_pone_el_precio()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId));
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "diagnosticando");
        var conector = (await AyudasProveedores.RepuestoAsync(admin, "Conector de carga", 9000m)) with { CostoUnitario = 4000m };
        await GuardarAsync(admin, orden.Id, conector);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(3m, 25000m, true))).StatusCode);

        var version = await GuardarAsync(tecnico, orden.Id, conector with { Monto = 0m, CostoUnitario = null });

        Assert.Equal(12000m, Assert.Single(version.Items).Monto); // 4.000 × 3, con el costo que ya estaba guardado
    }

    [Fact]
    public async Task El_multiplicador_solo_lo_ve_y_lo_cambia_quien_ve_costos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId));
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(2.5m, 25000m))).StatusCode);

        var visto = (await tecnico.GetFromJsonAsync<AjustesDePresupuestoDto>(Ajustes))!;
        Assert.Null(visto.MultiplicadorRepuesto);
        Assert.Equal(25000m, visto.ManoDeObraBase);
        Assert.True(visto.PuedeCambiar);

        // Cambia la mano de obra sin tocar lo que no ve.
        var cambio = await tecnico.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(null, 26000m));
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);
        Assert.Null((await cambio.Content.ReadFromJsonAsync<AjustesDePresupuestoDto>())!.MultiplicadorRepuesto);

        // Mandar uno responde siempre lo mismo, también si acierta el que está guardado.
        foreach (var multiplicador in new[] { 1m, 2.5m })
        {
            var intento = await tecnico.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(multiplicador, 26000m));
            Assert.Equal(HttpStatusCode.Forbidden, intento.StatusCode);
            Assert.Equal("sin_permiso_costos", await AyudasOrdenes.CodigoAsync(intento));
        }

        var guardado = (await admin.GetFromJsonAsync<AjustesDePresupuestoDto>(Ajustes))!;
        Assert.Equal((2.5m, 26000m), (guardado.MultiplicadorRepuesto, guardado.ManoDeObraBase));
    }

    [Fact]
    public async Task Control_muestra_cada_costo_solo_con_el_permiso_de_su_tipo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", 0, 15000m);
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", "funda", 0, 2000m);
        var proveedor = await AyudasCompras.ProveedorAsync(admin);
        Assert.Equal(HttpStatusCode.Created, (await AyudasCompras.ComprarAsync(admin, proveedor, (pantalla, 2, 15000m), (funda, 2, 2000m))).StatusCode);
        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "diagnosticando");
        await GuardarAsync(admin, orden.Id, enviar: true, DelStock(pantalla));
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.ResponderAsync(admin, orden.Id, true)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AyudasOrdenes.TerminarAsync(admin, orden.Id)).StatusCode);

        async Task<HttpClient> ConAsync(params string[] permisos)
        {
            var alta = await admin.PostAsJsonAsync("/api/v1/roles", new CrearRolRequest($"Rol {permisos.Length}", "", permisos));
            var rol = (await alta.Content.ReadFromJsonAsync<RolDto>())!;
            return api.Cliente(await api.RegistrarUsuarioAsync($"rol{permisos.Length}@x.com", rol.Id));
        }

        var sinCostos = await ConAsync(Permisos.ControlVer, Permisos.AccesoriosVer);
        var soloRepuestos = await ConAsync(Permisos.ControlVer, Permisos.AccesoriosVer, Permisos.RepuestosVerCostos);

        foreach (var (quien, veRepuestos, veAccesorios) in new[] { (admin, true, true), (sinCostos, false, false), (soloRepuestos, true, false) })
        {
            var consumo = Assert.Single((await quien.GetFromJsonAsync<PagedResult<ConsumoRepuestoDto>>("/api/v1/control/consumos"))!.Items);
            Assert.Equal(veRepuestos ? 15000m : null, consumo.CostoUnitario);
            Assert.Equal(veRepuestos ? 15000m : null, consumo.CostoTotal);

            var movimientos = (await quien.GetFromJsonAsync<PagedResult<MovimientoStockControlDto>>("/api/v1/control/movimientos?tipo=compra"))!.Items;
            Assert.Equal(veRepuestos ? 15000m : null, movimientos.Single(m => m.VarianteId == pantalla).CostoUnitario);
            Assert.Equal(veAccesorios ? 2000m : null, movimientos.Single(m => m.VarianteId == funda).CostoUnitario);
        }
    }

    [Fact]
    public async Task El_aviso_de_stock_bajo_dice_el_minimo_solo_a_quien_lo_configura()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId);
        var (productoId, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", "funda", 9, 2000m);
        await AyudasCompras.EnLaBaseAsync(api, db => db.VariantesProducto
            .Where(v => v.Id == funda).ExecuteUpdateAsync(s => s.SetProperty(v => v.StockMinimo, 7)));

        var ajuste = await admin.PostAsJsonAsync(
            $"/api/v1/accesorios/{productoId}/variantes/{funda}/movimientos",
            new { tipo = "ajuste_negativo", cantidad = 4, motivo = "Se rompieron" });
        Assert.Equal(HttpStatusCode.Created, ajuste.StatusCode);

        var avisos = await AyudasCompras.EnLaBaseAsync(api, async db => await (
            from n in db.Notificaciones.AsNoTracking()
            join u in db.Usuarios on n.UsuarioId equals u.Id
            where n.Tipo == TiposDeNotificacion.StockBajo
            select new { u.Email, n.Texto }).ToDictionaryAsync(x => x.Email, x => x.Texto));
        Assert.Contains("el mínimo es 7", avisos[TestApi.EmailAdministrador]);
        Assert.Contains("Quedan 5", avisos["recepcion@x.com"]);
        Assert.DoesNotContain("mínimo", avisos["recepcion@x.com"]);
    }

    private static ItemPresupuestoRequest DelStock(Guid varianteId) => new(null, "repuesto", 0m, VarianteId: varianteId);

    private static Task<VersionDePresupuestoDto> GuardarAsync(HttpClient quien, Guid ordenId, params ItemPresupuestoRequest[] items) =>
        GuardarAsync(quien, ordenId, enviar: false, items);

    private static async Task<VersionDePresupuestoDto> GuardarAsync(
        HttpClient quien, Guid ordenId, bool enviar, params ItemPresupuestoRequest[] items)
    {
        var respuesta = await quien.PostAsJsonAsync($"{Ruta}/{ordenId}/presupuestos", new CrearVersionPresupuestoRequest([.. items], enviar));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<OrdenReparacionDto>())!.PresupuestoVigente!;
    }
}
