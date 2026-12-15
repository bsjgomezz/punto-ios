using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>S30b: venta de mostrador (stock disponible, precios, anulación, resumen, concurrencia y permisos).</summary>
public class MostradorEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/mostrador";

    private static Task<HttpResponseMessage> VenderAsync(
        HttpClient http, string metodo, params (Guid VarianteId, int Cantidad, decimal? Precio)[] items) =>
        http.PostAsJsonAsync(
            $"{Ruta}/ventas",
            new RegistrarVentaRequest(items.Select(i => new ItemDeVentaRequest(i.VarianteId, i.Cantidad, i.Precio)).ToList(), metodo));

    private static Task ReservarAsync(TestApi api, Guid varianteId, int cantidad) =>
        AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            var variante = await db.VariantesProducto.SingleAsync(v => v.Id == varianteId);
            variante.Reservar(cantidad);
            return await db.SaveChangesAsync();
        });

    [Fact]
    public async Task Una_venta_resta_stock_deja_movimientos_auditoria_y_aparece_en_el_resumen_del_dia()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (fundaId, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda MagSafe", stockInicial: 10, costo: 100m);
        var (_, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto", stockInicial: 2);

        var respuesta = await VenderAsync(admin, "efectivo", (funda, 3, null), (pantalla, 1, 8_000m));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var venta = (await respuesta.Content.ReadFromJsonAsync<VentaDeMostradorDto>())!;
        Assert.Matches("^V-\\d{6}$", venta.Numero);
        Assert.Equal(("registrada", "efectivo", 4, 38_000m, true), (venta.Estado, venta.MetodoPago, venta.Unidades, venta.Total, venta.TieneDescuento));
        Assert.Equal([10_000m, 8_000m], venta.Items.Select(i => i.PrecioUnitario));
        Assert.Equal(["funda", "repuesto"], venta.Items.Select(i => i.TipoProducto));
        Assert.NotNull(venta.Usuario);

        Assert.Equal((7, (decimal?)100m, 7), await AyudasCompras.StockAsync(api, funda));
        Assert.Equal((1, (decimal?)null, 1), await AyudasCompras.StockAsync(api, pantalla));
        var movimientos = await admin.GetFromJsonAsync<PagedResult<MovimientoDto>>(
            $"{AyudasCompras.RutaAccesorios}/{fundaId}/variantes/{funda}/movimientos");
        Assert.Equal(("venta", 3, 7, $"Venta {venta.Numero}"),
            (movimientos!.Items[0].Tipo, movimientos.Items[0].Cantidad, movimientos.Items[0].StockResultante, movimientos.Items[0].Motivo));

        var auditada = await AyudasCompras.EnLaBaseAsync(api, db => db.Auditoria.AsNoTracking()
            .CountAsync(a => a.Entidad == EntidadesAuditadas.VentaMostrador && a.EntidadId == venta.Id));
        Assert.Equal(1, auditada);

        await VenderAsync(admin, "tarjeta_debito", (funda, 1, null));
        var listado = await admin.GetFromJsonAsync<ListadoDeVentasDto>($"{Ruta}/ventas");
        Assert.Equal(2, listado!.Ventas.TotalCount);
        Assert.Equal((2, 48_000m, 0), (listado.Resumen.Ventas, listado.Resumen.Total, listado.Resumen.Anuladas));
        Assert.Equal([("efectivo", 38_000m), ("tarjeta_debito", 10_000m)],
            listado.Resumen.PorMetodo.Select(m => (m.Metodo, m.Total)));

        var ficha = await admin.GetFromJsonAsync<VentaDeMostradorDto>($"{Ruta}/ventas/{venta.Id}");
        Assert.Equal(venta.Numero, ficha!.Numero);
    }

    [Fact]
    public async Task No_vende_lo_reservado_ni_mas_de_lo_disponible()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", stockInicial: 5);
        await ReservarAsync(api, funda, 3);

        var respuesta = await VenderAsync(admin, "efectivo", (funda, 3, null));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("sin_stock_suficiente", cuerpo.GetProperty("codigo").GetString());
        Assert.Equal(2, cuerpo.GetProperty("items")[0].GetProperty("disponible").GetInt32());
        Assert.Equal((5, (decimal?)null, 5), await AyudasCompras.StockAsync(api, funda));

        Assert.Equal(HttpStatusCode.Created, (await VenderAsync(admin, "efectivo", (funda, 2, null))).StatusCode);
    }

    [Fact]
    public async Task Valida_precio_metodo_cliente_y_productos_archivados()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (fundaId, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", stockInicial: 5);
        var (vidrioId, vidrio) = await AyudasCompras.ProductoConVarianteAsync(admin, "Vidrio", "vidrio", stockInicial: 5);

        Assert.Equal("precio_invalido", await AyudasCompras.CodigoAsync(await VenderAsync(admin, "efectivo", (funda, 1, 10_000.01m))));
        Assert.Equal("precio_invalido", await AyudasCompras.CodigoAsync(await VenderAsync(admin, "efectivo", (funda, 1, 0m))));
        Assert.Equal("metodo_pago_invalido", await AyudasCompras.CodigoAsync(await VenderAsync(admin, "cheque", (funda, 1, null))));
        Assert.Equal("cantidad_invalida", await AyudasCompras.CodigoAsync(await VenderAsync(admin, "efectivo", (funda, 0, null))));
        Assert.Equal("variantes_repetidas",
            await AyudasCompras.CodigoAsync(await VenderAsync(admin, "efectivo", (funda, 1, null), (funda, 1, null))));
        Assert.Equal("variante_inexistente",
            await AyudasCompras.CodigoAsync(await VenderAsync(admin, "efectivo", (Guid.NewGuid(), 1, null))));

        var conClienteFalso = await admin.PostAsJsonAsync(
            $"{Ruta}/ventas", new RegistrarVentaRequest([new ItemDeVentaRequest(funda, 1)], "efectivo", Guid.NewGuid()));
        Assert.Equal("cliente_inexistente", await AyudasCompras.CodigoAsync(conClienteFalso));

        var cliente = (await (await admin.PostAsJsonAsync("/api/v1/clientes",
                new CrearClienteRequest("Ana", "Pérez", "3498 111111", null, null, null)))
            .Content.ReadFromJsonAsync<ClienteDto>())!;
        var conCliente = await admin.PostAsJsonAsync(
            $"{Ruta}/ventas", new RegistrarVentaRequest([new ItemDeVentaRequest(funda, 1)], "transferencia_bancaria", cliente.Id, "Pagó justo"));
        Assert.Equal(HttpStatusCode.Created, conCliente.StatusCode);
        Assert.Equal("Ana Pérez", (await conCliente.Content.ReadFromJsonAsync<VentaDeMostradorDto>())!.Cliente);

        Assert.Equal(HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{AyudasCompras.RutaAccesorios}/{vidrioId}/estado", new CambiarEstadoProductoRequest("archivado"))).StatusCode);
        var archivado = await VenderAsync(admin, "efectivo", (vidrio, 1, null));
        Assert.Equal(HttpStatusCode.Conflict, archivado.StatusCode);
        Assert.Equal("variante_no_disponible", await AyudasCompras.CodigoAsync(archivado));
        Assert.Equal((5, (decimal?)null, 5), await AyudasCompras.StockAsync(api, vidrio));
        _ = fundaId;
    }

    [Fact]
    public async Task Anular_devuelve_el_stock_una_sola_vez_y_resta_del_resumen()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", stockInicial: 5);
        var venta = (await (await VenderAsync(admin, "efectivo", (funda, 2, null))).Content.ReadFromJsonAsync<VentaDeMostradorDto>())!;

        Assert.Equal("motivo_obligatorio",
            await AyudasCompras.CodigoAsync(await admin.PostAsJsonAsync($"{Ruta}/ventas/{venta.Id}/anular", new AnularVentaRequest(" "))));

        var anulada = await admin.PostAsJsonAsync($"{Ruta}/ventas/{venta.Id}/anular", new AnularVentaRequest("Se arrepintió"));
        Assert.Equal(HttpStatusCode.OK, anulada.StatusCode);
        var dto = (await anulada.Content.ReadFromJsonAsync<VentaDeMostradorDto>())!;
        Assert.Equal(("anulada", "Se arrepintió"), (dto.Estado, dto.MotivoAnulacion));
        Assert.NotNull(dto.AnuladaPor);
        Assert.Equal((5, (decimal?)null, 5), await AyudasCompras.StockAsync(api, funda));

        var otraVez = await admin.PostAsJsonAsync($"{Ruta}/ventas/{venta.Id}/anular", new AnularVentaRequest("Otra vez"));
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
        Assert.Equal("venta_ya_anulada", await AyudasCompras.CodigoAsync(otraVez));
        Assert.Equal((5, (decimal?)null, 5), await AyudasCompras.StockAsync(api, funda));

        var listado = await admin.GetFromJsonAsync<ListadoDeVentasDto>($"{Ruta}/ventas");
        Assert.Equal((0, 0m, 1), (listado!.Resumen.Ventas, listado.Resumen.Total, listado.Resumen.Anuladas));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync($"{Ruta}/ventas/{Guid.NewGuid()}/anular", new AnularVentaRequest("Nada"))).StatusCode);
    }

    [Fact]
    public async Task El_buscador_encuentra_por_nombre_y_sku_exacto_sin_costos_ni_archivados()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda Silicona Azul", stockInicial: 4, costo: 50m);
        await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 12", "repuesto", stockInicial: 1);
        var (archivadoId, _) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda vieja", stockInicial: 1);
        await admin.PostAsJsonAsync($"{AyudasCompras.RutaAccesorios}/{archivadoId}/estado", new CambiarEstadoProductoRequest("archivado"));
        await ReservarAsync(api, funda, 1);

        var porNombre = await admin.GetFromJsonAsync<List<VarianteParaVenderDto>>($"{Ruta}/productos?q=funda");
        var encontrada = Assert.Single(porNombre!);
        Assert.Equal((funda, 3, 10_000m), (encontrada.VarianteId, encontrada.Disponible, encontrada.Precio));

        var crudo = await admin.GetStringAsync($"{Ruta}/productos?q=funda");
        Assert.DoesNotContain("costo", crudo, StringComparison.OrdinalIgnoreCase);

        var porSku = await admin.GetFromJsonAsync<List<VarianteParaVenderDto>>($"{Ruta}/productos?q={encontrada.Sku.ToLowerInvariant()}");
        Assert.Equal(funda, porSku![0].VarianteId);

        var repuesto = await admin.GetFromJsonAsync<List<VarianteParaVenderDto>>($"{Ruta}/productos?q=pantalla 12");
        Assert.Equal("repuesto", Assert.Single(repuesto!).TipoProducto);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"{Ruta}/productos?q=")).StatusCode);
    }

    [Fact]
    public async Task Ventas_simultaneas_nunca_venden_de_mas()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", stockInicial: 5);
        var (_, cable) = await AyudasCompras.ProductoConVarianteAsync(admin, "Cable", "cable", stockInicial: 50);

        // Ocho ventas de 1 sobre 5 unidades, cada una con el cable en distinto orden: el bloqueo ordenado evita deadlocks.
        var respuestas = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => i % 2 == 0
            ? VenderAsync(admin, "efectivo", (funda, 1, null), (cable, 1, null))
            : VenderAsync(admin, "efectivo", (cable, 1, null), (funda, 1, null))));

        Assert.Equal(5, respuestas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(3, respuestas.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal((0, (decimal?)null, 0), await AyudasCompras.StockAsync(api, funda));
        Assert.Equal((45, (decimal?)null, 45), await AyudasCompras.StockAsync(api, cable));
    }

    [Fact]
    public async Task Permisos_recepcion_vende_sin_descuento_ni_anular_y_el_tecnico_no_entra()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", stockInicial: 5);
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));

        var venta = await VenderAsync(recepcion, "efectivo", (funda, 1, null));
        Assert.Equal(HttpStatusCode.Created, venta.StatusCode);
        var id = (await venta.Content.ReadFromJsonAsync<VentaDeMostradorDto>())!.Id;

        var conDescuento = await VenderAsync(recepcion, "efectivo", (funda, 1, 9_000m));
        Assert.Equal(HttpStatusCode.Forbidden, conDescuento.StatusCode);
        Assert.Equal("sin_permiso_descuento", await AyudasCompras.CodigoAsync(conDescuento));
        Assert.Equal(HttpStatusCode.Forbidden,
            (await recepcion.PostAsJsonAsync($"{Ruta}/ventas/{id}/anular", new AnularVentaRequest("No puedo"))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await VenderAsync(tecnico, "efectivo", (funda, 1, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync($"{Ruta}/ventas")).StatusCode);

        var conDescuentoYAnular = await AyudasCompras.UsuarioConPermisosAsync(
            api, "caja@x.com", Permisos.VentasMostradorRegistrar, Permisos.VentasMostradorDescuento, Permisos.VentasMostradorAnular);
        Assert.Equal(HttpStatusCode.Created, (await VenderAsync(conDescuentoYAnular, "efectivo", (funda, 1, 9_000m))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await conDescuentoYAnular.PostAsJsonAsync($"{Ruta}/ventas/{id}/anular", new AnularVentaRequest("Error de carga"))).StatusCode);
        Assert.Equal((4, (decimal?)null, 4), await AyudasCompras.StockAsync(api, funda));
    }
}
