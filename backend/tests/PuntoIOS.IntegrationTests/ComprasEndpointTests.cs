using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Compras;
using PuntoIOS.Application.Features.Proveedores;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>Ayudas de S29b: productos con variante, roles a medida y consultas directas a la base.</summary>
internal static class AyudasCompras
{
    public const string RutaAccesorios = "/api/v1/accesorios";
    public const string RutaRepuestos = "/api/v1/repuestos";
    public const string RutaCompras = "/api/v1/compras";
    public const string RutaProveedores = "/api/v1/proveedores";

    /// <summary>Crea un producto con una variante y devuelve los ids.</summary>
    public static async Task<(Guid ProductoId, Guid VarianteId)> ProductoConVarianteAsync(
        HttpClient http, string nombre, string tipo = "funda", int stockInicial = 0, decimal? costo = null, int stockMinimo = 0)
    {
        var creado = await http.PostAsJsonAsync(RutaAccesorios, new ProductoRequest(tipo, nombre, null, null, []));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var producto = (await creado.Content.ReadFromJsonAsync<ProductoDto>())!;
        var conVariante = await http.PostAsJsonAsync(
            $"{RutaAccesorios}/{producto.Id}/variantes",
            new AgregarVarianteRequest("Única", null, 10_000m, costo, stockMinimo, stockInicial));
        Assert.Equal(HttpStatusCode.OK, conVariante.StatusCode);
        var ficha = (await conVariante.Content.ReadFromJsonAsync<ProductoDto>())!;
        return (producto.Id, ficha.Variantes.Single().Id);
    }

    public static async Task<Guid> ProveedorAsync(HttpClient http, string nombre = "Repuestos del Litoral")
    {
        var respuesta = await http.PostAsJsonAsync(RutaProveedores, new CrearProveedorRequest(nombre));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<ProveedorDto>())!.Id;
    }

    public static Task<HttpResponseMessage> ComprarAsync(
        HttpClient http, Guid proveedorId, params (Guid VarianteId, int Cantidad, decimal Costo)[] items) =>
        http.PostAsJsonAsync(
            RutaCompras,
            new RegistrarCompraRequest(
                proveedorId, items.Select(i => new ItemDeCompraRequest(i.VarianteId, i.Cantidad, i.Costo)).ToList()));

    /// <summary>Rol a medida (no de sistema) con esos permisos y un usuario con ese rol; devuelve su cliente.</summary>
    public static async Task<HttpClient> UsuarioConPermisosAsync(TestApi api, string email, params string[] permisos)
    {
        var rolId = Guid.NewGuid();
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var rol = new Rol(rolId, "Rol " + email, "Rol de prueba", false);
            rol.ReemplazarPermisos(permisos);
            db.Roles.Add(rol);
            await db.SaveChangesAsync();
        }

        return api.Cliente(await api.RegistrarUsuarioAsync(email, rolId));
    }

    public static async Task<T> EnLaBaseAsync<T>(TestApi api, Func<PuntoIosDbContext, Task<T>> consulta)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>());
    }

    /// <summary>Stock y costo de la variante, y la suma (con signo) de sus movimientos.</summary>
    public static Task<(int Stock, decimal? Costo, int SumaMovimientos)> StockAsync(TestApi api, Guid varianteId) =>
        EnLaBaseAsync(api, async db =>
        {
            var variante = await db.VariantesProducto.AsNoTracking().SingleAsync(v => v.Id == varianteId);
            var movimientos = await db.MovimientosStock.AsNoTracking().Where(m => m.VarianteId == varianteId).ToListAsync();
            var suma = movimientos.Sum(m => TiposDeMovimientoDeStock.Resta(m.Tipo) ? -m.Cantidad : m.Cantidad);
            return (variante.StockActual, variante.Costo, suma);
        });

    public static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();
}

/// <summary>S29b: compras a proveedores (stock, costo promedio, movimientos, anulación, concurrencia y permisos).</summary>
public class ComprasEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasCompras.RutaCompras;

    [Fact]
    public async Task Una_compra_suma_stock_promedia_el_costo_y_deja_los_movimientos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var proveedorId = await AyudasCompras.ProveedorAsync(admin);
        var (fundaId, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda MagSafe", stockInicial: 10, costo: 100m);
        var (repuestoId, pantalla) = await AyudasCompras.ProductoConVarianteAsync(admin, "Pantalla iPhone 13", "repuesto");

        var respuesta = await admin.PostAsJsonAsync(
            Ruta,
            new RegistrarCompraRequest(
                proveedorId,
                [new ItemDeCompraRequest(funda, 10, 200m), new ItemDeCompraRequest(pantalla, 3, 45_000.50m)],
                new DateOnly(2026, 12, 1),
                "  FC A 0001-00000042 ",
                "Llegó todo bien"));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var compra = (await respuesta.Content.ReadFromJsonAsync<CompraDto>())!;
        Assert.Matches("^C-\\d{6}$", compra.Numero);
        Assert.Equal(("registrada", "Repuestos del Litoral", new DateOnly(2026, 12, 1), "FC A 0001-00000042"),
            (compra.Estado, compra.ProveedorNombre, compra.Fecha, compra.Comprobante));
        Assert.Equal(2_000m + 135_001.50m, compra.Total);
        Assert.Equal(13, compra.Unidades);
        Assert.Equal(["Funda MagSafe", "Pantalla iPhone 13"], compra.Items.Select(i => i.ProductoNombre));
        Assert.NotNull(compra.Usuario);

        // Funda: (10 × 100 + 10 × 200) / 20 = 150. Pantalla: sin costo anterior, el de la compra.
        Assert.Equal((20, (decimal?)150m, 20), await AyudasCompras.StockAsync(api, funda));
        Assert.Equal((3, (decimal?)45_000.50m, 3), await AyudasCompras.StockAsync(api, pantalla));

        var movimientos = await admin.GetFromJsonAsync<PagedResult<MovimientoDto>>(
            $"{AyudasCompras.RutaAccesorios}/{fundaId}/variantes/{funda}/movimientos");
        var ultimo = movimientos!.Items[0];
        Assert.Equal(("compra", 10, 20, $"Compra {compra.Numero}", (decimal?)200m),
            (ultimo.Tipo, ultimo.Cantidad, ultimo.StockResultante, ultimo.Motivo, ultimo.CostoUnitario));
        var deRepuesto = await admin.GetFromJsonAsync<PagedResult<MovimientoDto>>(
            $"{AyudasCompras.RutaRepuestos}/{repuestoId}/variantes/{pantalla}/movimientos");
        Assert.Equal("compra", Assert.Single(deRepuesto!.Items).Tipo);

        // Ficha y listado.
        var ficha = await admin.GetFromJsonAsync<CompraDto>($"{Ruta}/{compra.Id}");
        Assert.Equal(compra.Numero, ficha!.Numero);
        Assert.Equal(2, ficha.Items.Count);
        var listado = await admin.GetFromJsonAsync<PagedResult<CompraResumenDto>>(Ruta);
        var fila = Assert.Single(listado!.Items);
        Assert.Equal((compra.Id, 2, 13, compra.Total), (fila.Id, fila.CantidadItems, fila.Unidades, fila.Total));

        // Auditoría: la compra y el movimiento de cada producto.
        var auditoria = await AyudasCompras.EnLaBaseAsync(api, db => db.Auditoria.AsNoTracking()
            .Where(r => r.EntidadId == compra.Id || r.EntidadId == fundaId).ToListAsync());
        Assert.Contains(auditoria, r => r.Entidad == EntidadesAuditadas.Compra && r.Accion == AccionesAuditadas.Creado);
        var movido = Assert.Single(auditoria, r => r.Entidad == EntidadesAuditadas.Producto && r.Accion == AccionesAuditadas.StockMovido
            && r.Cambios.Any(c => c.Campo == "compra"));
        Assert.Contains(new CambioDeCampo("costo", "100.00", "150.00"), movido.Cambios);
    }

    [Fact]
    public async Task Los_filtros_del_listado_y_las_validaciones()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var litoral = await AyudasCompras.ProveedorAsync(admin, "Litoral");
        var norte = await AyudasCompras.ProveedorAsync(admin, "Norte");
        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Cable USB-C");

        async Task<CompraDto> Comprar(Guid proveedor, DateOnly fecha)
        {
            var r = await admin.PostAsJsonAsync(
                Ruta, new RegistrarCompraRequest(proveedor, [new ItemDeCompraRequest(variante, 1, 10m)], fecha));
            Assert.Equal(HttpStatusCode.Created, r.StatusCode);
            return (await r.Content.ReadFromJsonAsync<CompraDto>())!;
        }

        var vieja = await Comprar(litoral, new DateOnly(2026, 11, 1));
        var media = await Comprar(norte, new DateOnly(2026, 11, 15));
        var nueva = await Comprar(litoral, new DateOnly(2026, 12, 1));
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{Ruta}/{media.Id}/anular", new AnularCompraRequest("Cargada dos veces"))).StatusCode);

        async Task<List<Guid>> Ids(string consulta) =>
            (await admin.GetFromJsonAsync<PagedResult<CompraResumenDto>>($"{Ruta}?{consulta}"))!.Items.Select(c => c.Id).ToList();

        Assert.Equal([nueva.Id, media.Id, vieja.Id], await Ids(""));
        Assert.Equal([nueva.Id, vieja.Id], await Ids($"proveedorId={litoral}"));
        Assert.Equal([media.Id], await Ids("estado=anulada"));
        Assert.Equal([nueva.Id, vieja.Id], await Ids("estado=registrada"));
        Assert.Equal([media.Id, vieja.Id], await Ids("hasta=2026-11-15"));
        Assert.Equal([nueva.Id, media.Id], await Ids("desde=2026-11-15&hasta=2026-12-01"));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"{Ruta}?desde=2026-12-02&hasta=2026-12-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"{Ruta}?estado=pagada")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Ruta}/{Guid.NewGuid()}")).StatusCode);

        async Task<string?> Falla(RegistrarCompraRequest pedido, HttpStatusCode esperado)
        {
            var r = await admin.PostAsJsonAsync(Ruta, pedido);
            Assert.Equal(esperado, r.StatusCode);
            return await AyudasCompras.CodigoAsync(r);
        }

        ItemDeCompraRequest Item(int cantidad = 1, decimal costo = 10m, Guid? id = null) => new(id ?? variante, cantidad, costo);
        Assert.Equal("proveedor_obligatorio", await Falla(new(null, [Item()]), HttpStatusCode.BadRequest));
        Assert.Equal("proveedor_inexistente", await Falla(new(Guid.NewGuid(), [Item()]), HttpStatusCode.BadRequest));
        Assert.Equal("items_invalidos", await Falla(new(litoral, []), HttpStatusCode.BadRequest));
        Assert.Equal("items_invalidos", await Falla(
            new(litoral, Enumerable.Range(0, 101).Select(_ => Item(id: Guid.NewGuid())).ToList()), HttpStatusCode.BadRequest));
        Assert.Equal("variantes_repetidas", await Falla(new(litoral, [Item(), Item()]), HttpStatusCode.BadRequest));
        Assert.Equal("cantidad_invalida", await Falla(new(litoral, [Item(cantidad: 0)]), HttpStatusCode.BadRequest));
        Assert.Equal("cantidad_invalida", await Falla(new(litoral, [Item(cantidad: 10_000)]), HttpStatusCode.BadRequest));
        Assert.Equal("costo_unitario_invalido", await Falla(new(litoral, [Item(costo: -1m)]), HttpStatusCode.BadRequest));
        Assert.Equal("costo_unitario_invalido", await Falla(new(litoral, [Item(costo: 1.001m)]), HttpStatusCode.BadRequest));
        Assert.Equal("costo_unitario_invalido", await Falla(
            new(litoral, [new ItemDeCompraRequest(variante, 1, null)]), HttpStatusCode.BadRequest));
        Assert.Equal("variante_inexistente", await Falla(new(litoral, [Item(id: Guid.NewGuid())]), HttpStatusCode.BadRequest));
        Assert.Equal("fecha_invalida", await Falla(
            new(litoral, [Item()], DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2)), HttpStatusCode.BadRequest));
        Assert.Equal("comprobante_invalido", await Falla(
            new(litoral, [Item()], Comprobante: new string('x', 61)), HttpStatusCode.BadRequest));
        Assert.Equal("nota_invalida", await Falla(new(litoral, [Item()], Nota: new string('x', 501)), HttpStatusCode.BadRequest));

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{AyudasCompras.RutaProveedores}/{norte}/baja", null)).StatusCode);
        Assert.Equal("proveedor_inactivo", await Falla(new(norte, [Item()]), HttpStatusCode.Conflict));

        // Nada de lo rechazado movió el stock: 3 compras de 1 y una anulada.
        Assert.Equal((2, (decimal?)10m, 2), await AyudasCompras.StockAsync(api, variante));
    }

    [Fact]
    public async Task Anular_revierte_el_stock_sin_tocar_el_costo_y_falla_si_lo_comprado_esta_reservado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var proveedorId = await AyudasCompras.ProveedorAsync(admin);
        var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, "Batería iPhone 12", "repuesto", stockInicial: 2, costo: 100m);
        var (_, otra) = await AyudasCompras.ProductoConVarianteAsync(admin, "Conector de carga", "repuesto");

        var compra = (await (await AyudasCompras.ComprarAsync(admin, proveedorId, (variante, 2, 200m), (otra, 4, 30m)))
            .Content.ReadFromJsonAsync<CompraDto>())!;
        Assert.Equal((4, (decimal?)150m, 4), await AyudasCompras.StockAsync(api, variante));

        // 3 de las 4 unidades reservadas (p. ej. por un pedido): quedan 1 sin reservar, la compra sumó 2.
        await AyudasCompras.EnLaBaseAsync(api, db =>
            db.Database.ExecuteSqlAsync($"UPDATE variantes_producto SET stock_reservado = 3 WHERE id = {variante}"));

        var sinMotivo = await admin.PostAsJsonAsync($"{Ruta}/{compra.Id}/anular", new AnularCompraRequest(" "));
        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        Assert.Equal("motivo_obligatorio", await AyudasCompras.CodigoAsync(sinMotivo));
        Assert.Equal("motivo_invalido", await AyudasCompras.CodigoAsync(
            await admin.PostAsJsonAsync($"{Ruta}/{compra.Id}/anular", new AnularCompraRequest(new string('m', 301)))));

        var reservado = await admin.PostAsJsonAsync($"{Ruta}/{compra.Id}/anular", new AnularCompraRequest("Mercadería equivocada"));
        Assert.Equal(HttpStatusCode.Conflict, reservado.StatusCode);
        var problema = await reservado.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("stock_insuficiente", problema.GetProperty("codigo").GetString());
        var faltante = Assert.Single(problema.GetProperty("items").EnumerateArray());
        Assert.Equal((variante, 2, 1), (faltante.GetProperty("varianteId").GetGuid(), faltante.GetProperty("cantidad").GetInt32(),
            faltante.GetProperty("disponible").GetInt32()));

        // No anuló nada: ni la otra variante (que sí alcanzaba) ni la compra.
        Assert.Equal((4, (decimal?)150m, 4), await AyudasCompras.StockAsync(api, variante));
        Assert.Equal((4, (decimal?)30m, 4), await AyudasCompras.StockAsync(api, otra));
        Assert.Equal("registrada", (await admin.GetFromJsonAsync<CompraDto>($"{Ruta}/{compra.Id}"))!.Estado);

        await AyudasCompras.EnLaBaseAsync(api, db =>
            db.Database.ExecuteSqlAsync($"UPDATE variantes_producto SET stock_reservado = 2 WHERE id = {variante}"));
        var anulada = await admin.PostAsJsonAsync($"{Ruta}/{compra.Id}/anular", new AnularCompraRequest("  Mercadería   equivocada "));
        Assert.Equal(HttpStatusCode.OK, anulada.StatusCode);
        var ficha = (await anulada.Content.ReadFromJsonAsync<CompraDto>())!;
        Assert.Equal(("anulada", "Mercadería equivocada"), (ficha.Estado, ficha.MotivoAnulacion));
        Assert.NotNull(ficha.AnuladaEn);

        // El stock vuelve y el costo NO se des-promedia.
        Assert.Equal((2, (decimal?)150m, 2), await AyudasCompras.StockAsync(api, variante));
        Assert.Equal((0, (decimal?)30m, 0), await AyudasCompras.StockAsync(api, otra));
        var tipos = await AyudasCompras.EnLaBaseAsync(api, db => db.MovimientosStock.AsNoTracking()
            .Where(m => m.VarianteId == otra).OrderBy(m => m.Fecha).Select(m => new { m.Tipo, m.Motivo }).ToListAsync());
        Assert.Equal(["compra", "anulacion_compra"], tipos.Select(t => t.Tipo));
        Assert.Equal($"Anulación de compra {compra.Numero}", tipos[1].Motivo);

        var otraVez = await admin.PostAsJsonAsync($"{Ruta}/{compra.Id}/anular", new AnularCompraRequest("Otra vez"));
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
        Assert.Equal("compra_ya_anulada", await AyudasCompras.CodigoAsync(otraVez));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync(
            $"{Ruta}/{Guid.NewGuid()}/anular", new AnularCompraRequest("No existe"))).StatusCode);
        Assert.Contains(
            await AyudasCompras.EnLaBaseAsync(api, db => db.Auditoria.AsNoTracking().Where(r => r.EntidadId == compra.Id).ToListAsync()),
            r => r.Entidad == EntidadesAuditadas.Compra && r.Accion == AccionesAuditadas.Anulada);
    }

    [Fact]
    public async Task Compras_simultaneas_sobre_la_misma_variante_dejan_stock_y_costo_correctos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var proveedorId = await AyudasCompras.ProveedorAsync(admin);

        for (var ronda = 0; ronda < 3; ronda++)
        {
            var (_, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, $"Pantalla {ronda}", "repuesto", 10, 50m);
            var (_, otra) = await AyudasCompras.ProductoConVarianteAsync(admin, $"Batería {ronda}", "repuesto");
            (int Cantidad, decimal Costo)[] compras = [(10, 100m), (30, 200m), (7, 33.33m), (1, 0m)];

            // Cada compra lleva también la otra variante (en distinto orden): el bloqueo ordenado por id evita deadlocks.
            var respuestas = await Task.WhenAll(compras.Select((c, i) => i % 2 == 0
                ? AyudasCompras.ComprarAsync(admin, proveedorId, (variante, c.Cantidad, c.Costo), (otra, 1, 10m))
                : AyudasCompras.ComprarAsync(admin, proveedorId, (otra, 1, 10m), (variante, c.Cantidad, c.Costo))));

            Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
            var numeros = new List<string>();
            foreach (var r in respuestas)
            {
                numeros.Add((await r.Content.ReadFromJsonAsync<CompraDto>())!.Numero);
            }

            Assert.Equal(compras.Length, numeros.Distinct().Count());

            // Se aplicaron de a una: cada movimiento parte del stock que dejó el anterior. Repitiendo el promedio en ese
            // orden se llega exactamente al costo guardado.
            var movimientos = await AyudasCompras.EnLaBaseAsync(api, db => db.MovimientosStock.AsNoTracking()
                .Where(m => m.VarianteId == variante && m.Tipo == "compra").OrderBy(m => m.StockResultante).ToListAsync());
            Assert.Equal(compras.Length, movimientos.Count);
            int stock = 10;
            decimal? costo = 50m;
            foreach (var m in movimientos)
            {
                Assert.Equal(stock + m.Cantidad, m.StockResultante);
                costo = VarianteDeProducto.CostoPromedio(stock, costo, m.Cantidad, m.CostoUnitario!.Value);
                stock = m.StockResultante;
            }

            var (stockFinal, costoFinal, suma) = await AyudasCompras.StockAsync(api, variante);
            Assert.Equal(10 + compras.Sum(c => c.Cantidad), stockFinal);
            Assert.Equal(stockFinal, suma);
            Assert.Equal(costo, costoFinal);
            // Sin redondeos intermedios sería valor total / unidades = 7.733,31 / 58 = 133,33…; el orden solo mueve centavos.
            Assert.InRange(costoFinal!.Value, 133.30m, 133.37m);
            Assert.Equal((compras.Length, (decimal?)10m, compras.Length), await AyudasCompras.StockAsync(api, otra));
        }
    }

    [Fact]
    public async Task Ver_pide_compras_ver_y_registrar_o_anular_compras_gestionar_sin_importar_el_tipo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var proveedorId = await AyudasCompras.ProveedorAsync(admin);
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda");
        var (_, repuesto) = await AyudasCompras.ProductoConVarianteAsync(admin, "Flex de carga", "repuesto");
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var soloVer = await AyudasCompras.UsuarioConPermisosAsync(api, "ver@x.com", Permisos.ComprasVer);
        var comprador = await AyudasCompras.UsuarioConPermisosAsync(api, "compras@x.com", Permisos.ComprasGestionar);

        // compras.gestionar alcanza para comprar accesorios y repuestos (sin repuestos.* ni accesorios.*).
        var compra = await AyudasCompras.ComprarAsync(comprador, proveedorId, (funda, 2, 10m), (repuesto, 1, 99m));
        Assert.Equal(HttpStatusCode.Created, compra.StatusCode);
        var id = (await compra.Content.ReadFromJsonAsync<CompraDto>())!.Id;

        foreach (var sinPermiso in new[] { recepcion, tecnico, soloVer })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await AyudasCompras.ComprarAsync(sinPermiso, proveedorId, (funda, 1, 1m))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await sinPermiso.PostAsJsonAsync($"{Ruta}/{id}/anular", new AnularCompraRequest("Sin permiso"))).StatusCode);
        }

        foreach (var sinVer in new[] { recepcion, tecnico, comprador })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await sinVer.GetAsync(Ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinVer.GetAsync($"{Ruta}/{id}")).StatusCode);
        }

        // compras.ver ve los costos de la compra.
        var ficha = await soloVer.GetFromJsonAsync<CompraDto>($"{Ruta}/{id}");
        Assert.Equal([10m, 99m], ficha!.Items.Select(i => i.CostoUnitario));
        Assert.Equal(HttpStatusCode.OK, (await soloVer.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(Ruta)).StatusCode);
    }
}
