using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Application.Features.TiendaPublica;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// S23.10: carrito y pedidos de la tienda contra PostgreSQL real (requiere la migración <c>CarritoYPedidos</c>): carrito
/// del navegador y de la cuenta, crear el pedido (reserva el stock), "Mis compras", el panel con sus permisos, entregar
/// (ventas), cancelar y vencer (liberan la reserva), y la tienda pública que ya no cuenta lo reservado.
/// </summary>
public class PedidosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string RutaAccesorios = "/api/v1/accesorios";
    private const string RutaPublica = "/api/v1/publico/accesorios";
    private const string RutaCuenta = "/api/v1/mi-cuenta";
    private const string RutaPanel = "/api/v1/pedidos";
    private const string UidCliente = "uid-ana";

    private static readonly byte[] Jpeg =
        [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];

    /// <summary>Límites altos: todas las solicitudes de la prueba salen de la misma "IP".</summary>
    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["CatalogoPublico:FotosPorMinutoPorIp"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
        ["Pedidos:PedidosPorMinutoPorIp"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    /// <summary>Accesorio publicado con una variante "Negro" al precio y con el stock indicados. Devuelve el producto y la variante.</summary>
    private static async Task<(Guid ProductoId, Guid VarianteId)> PublicarAsync(
        HttpClient admin, string nombre = "Funda de silicona MagSafe", decimal precio = 25_000m, int stock = 5)
    {
        var creado = await admin.PostAsJsonAsync(RutaAccesorios, new ProductoRequest("funda", nombre, "Apple", null, []));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var producto = (await creado.Content.ReadFromJsonAsync<ProductoDto>())!;
        var conVariante = await admin.PostAsJsonAsync(
            $"{RutaAccesorios}/{producto.Id}/variantes", new AgregarVarianteRequest("Negro", null, precio, null, 0, stock));
        Assert.Equal(HttpStatusCode.OK, conVariante.StatusCode);
        var varianteId = (await conVariante.Content.ReadFromJsonAsync<ProductoDto>())!.Variantes.Single().Id;

        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, "foto", "funda.jpg");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{RutaAccesorios}/{producto.Id}/fotos", contenido)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{RutaAccesorios}/{producto.Id}/estado", new CambiarEstadoProductoRequest("publicado"))).StatusCode);
        return (producto.Id, varianteId);
    }

    /// <summary>Cuenta de cliente (como al ingresar: GET /sesion) con el perfil completo salvo que se pida sin teléfono.</summary>
    private static async Task<HttpClient> ClienteAsync(TestApi api, string uid = UidCliente, bool conTelefono = true)
    {
        var http = api.Cliente(TestApi.CrearToken(uid, $"{uid}@x.com"));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);
        var perfil = await http.PutAsJsonAsync(
            $"{RutaCuenta}/perfil", new PerfilRequest("Ana", "Pérez", conTelefono ? "3498 12-3456" : null, "San Justo", "santa_fe"));
        Assert.Equal(HttpStatusCode.OK, perfil.StatusCode);
        return http;
    }

    private static async Task<CarritoDto> PonerEnElCarritoAsync(HttpClient http, Guid varianteId, int cantidad)
    {
        var respuesta = await http.PutAsJsonAsync(
            $"{RutaCuenta}/carrito", new CarritoRequest([new ItemDeCarritoRequest(varianteId, cantidad)]));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CarritoDto>())!;
    }

    private static Task<HttpResponseMessage> PedirAsync(HttpClient http, decimal totalVisto, string entrega = "retiro", string? direccion = null) =>
        http.PostAsJsonAsync($"{RutaCuenta}/pedidos", new CrearPedidoRequest(entrega, direccion, "Paso el lunes", totalVisto));

    private static async Task<PedidoDto> PedidoAsync(HttpClient http, Guid varianteId, int cantidad, decimal precio = 25_000m)
    {
        await PonerEnElCarritoAsync(http, varianteId, cantidad);
        var respuesta = await PedirAsync(http, precio * cantidad);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<PedidoDto>())!;
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    private static async Task<VarianteDto> VarianteEnElPanelAsync(HttpClient admin, Guid productoId) =>
        (await admin.GetFromJsonAsync<ProductoDto>($"{RutaAccesorios}/{productoId}"))!.Variantes.Single();

    private static async Task<T> EnLaBaseAsync<T>(TestApi api, Func<PuntoIosDbContext, Task<T>> consulta)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>());
    }

    /// <summary>Entregar exige el cobro (S31): si no se indica, se manda $1 en efectivo.</summary>
    private static Task<HttpResponseMessage> CambiarEstadoAsync(
        HttpClient http, Guid pedidoId, string estado, string? motivo = null, decimal? montoCobrado = null, string? metodoPago = null) =>
        http.PostAsJsonAsync(
            $"{RutaPanel}/{pedidoId}/estado",
            estado == "entregado"
                ? new CambiarEstadoPedidoRequest(estado, motivo, montoCobrado ?? 1m, metodoPago ?? "efectivo")
                : new CambiarEstadoPedidoRequest(estado, motivo, montoCobrado, metodoPago));

    [Fact]
    public async Task Flujo_completo_carrito_pedido_mis_compras_panel_y_entrega()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (productoId, varianteId) = await PublicarAsync(admin, stock: 5);
        var cliente = await ClienteAsync(api);

        var carrito = await PonerEnElCarritoAsync(cliente, varianteId, 2);
        Assert.Equal((50_000m, false), (carrito.Total, carrito.HayProblemas));
        var leido = (await cliente.GetFromJsonAsync<CarritoDto>($"{RutaCuenta}/carrito"))!;
        Assert.Equal(2, Assert.Single(leido.Items).Cantidad);

        var creado = await PedirAsync(cliente, 50_000m, "envio", "San Martín 1234");
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var pedido = (await creado.Content.ReadFromJsonAsync<PedidoDto>())!;
        Assert.Matches("^PED-\\d{6}$", pedido.Numero);
        Assert.Equal(("pendiente", "envio", "San Martín 1234", 2), (pedido.Estado, pedido.Entrega, pedido.Direccion, pedido.CantidadDeUnidades));
        Assert.Empty((await cliente.GetFromJsonAsync<CarritoDto>($"{RutaCuenta}/carrito"))!.Items);

        var variante = await VarianteEnElPanelAsync(admin, productoId);
        Assert.Equal((5, 2, 3), (variante.StockActual, variante.StockReservado, variante.Disponible));

        var compras = (await cliente.GetFromJsonAsync<PagedResult<PedidoResumenDto>>($"{RutaCuenta}/pedidos?page=1"))!;
        Assert.Equal(pedido.Id, Assert.Single(compras.Items).Id);
        Assert.Equal(pedido.Numero, (await cliente.GetFromJsonAsync<PedidoDto>($"{RutaCuenta}/pedidos/{pedido.Id}"))!.Numero);

        var activos = (await admin.GetFromJsonAsync<PagedResult<PedidoPanelResumenDto>>($"{RutaPanel}?estado=activos&page=1"))!;
        var fila = Assert.Single(activos.Items);
        Assert.Equal(("Ana Pérez", "3498 12-3456"), (fila.Cliente.Nombre, fila.Cliente.Telefono));
        var buscado = (await admin.GetFromJsonAsync<PagedResult<PedidoPanelResumenDto>>($"{RutaPanel}?q=perez"))!;
        Assert.Single(buscado.Items);
        var ficha = (await admin.GetFromJsonAsync<PedidoPanelDto>($"{RutaPanel}/{pedido.Id}"))!;
        Assert.Equal(($"{UidCliente}@x.com", "San Justo"), (ficha.Cliente.Email, ficha.Cliente.Localidad));

        var aviso = await EnLaBaseAsync(api, db => db.Notificaciones.FirstAsync(n => n.Tipo == TiposDeNotificacion.PedidoTienda));
        Assert.Equal($"/pedidos/{pedido.Id}", aviso.Enlace);

        var entregado = await CambiarEstadoAsync(admin, pedido.Id, "entregado");
        Assert.Equal(HttpStatusCode.OK, entregado.StatusCode);
        Assert.Equal("entregado", (await entregado.Content.ReadFromJsonAsync<PedidoPanelDto>())!.Estado);
        variante = await VarianteEnElPanelAsync(admin, productoId);
        Assert.Equal((3, 0, 3), (variante.StockActual, variante.StockReservado, variante.Disponible));
        var movimientos = (await admin.GetFromJsonAsync<PagedResult<MovimientoDto>>(
            $"{RutaAccesorios}/{productoId}/variantes/{varianteId}/movimientos"))!;
        var venta = movimientos.Items[0];
        Assert.Equal(("venta", 2, $"Pedido {pedido.Numero}"), (venta.Tipo, venta.Cantidad, venta.Motivo));

        var acciones = await EnLaBaseAsync(api, db => db.Auditoria
            .Where(r => r.Entidad == EntidadesAuditadas.Pedido && r.EntidadId == pedido.Id)
            .OrderBy(r => r.Fecha)
            .Select(r => r.Accion)
            .ToListAsync());
        Assert.Equal([AccionesAuditadas.Creado, AccionesAuditadas.Entregado], acciones);
        Assert.Equal(HttpStatusCode.Conflict, (await CambiarEstadoAsync(admin, pedido.Id, "cancelado", "Ya no lo quiere")).StatusCode);
    }

    [Fact]
    public async Task Entregar_sin_cobro_responde_409_y_con_cobro_lo_anota_en_la_cuenta_del_metodo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (productoId, varianteId) = await PublicarAsync(admin, stock: 5);
        var pedido = await PedidoAsync(await ClienteAsync(api), varianteId, 2);

        foreach (var request in new[]
        {
            new CambiarEstadoPedidoRequest("entregado"),
            new CambiarEstadoPedidoRequest("entregado", null, 50_000m),
            new CambiarEstadoPedidoRequest("entregado", null, null, "efectivo"),
        })
        {
            var sinCobro = await admin.PostAsJsonAsync($"{RutaPanel}/{pedido.Id}/estado", request);
            Assert.Equal(HttpStatusCode.Conflict, sinCobro.StatusCode);
            Assert.Equal(PedidosErrores.CobroRequerido, await CodigoAsync(sinCobro));
        }

        var montoMalo = await CambiarEstadoAsync(admin, pedido.Id, "entregado", null, -1m, "efectivo");
        Assert.Equal(HttpStatusCode.BadRequest, montoMalo.StatusCode);
        Assert.Equal("monto_invalido", await CodigoAsync(montoMalo));
        var metodoMalo = await CambiarEstadoAsync(admin, pedido.Id, "entregado", null, 50_000m, "cheque");
        Assert.Equal("metodo_pago_invalido", await CodigoAsync(metodoMalo));

        // Nada cambió: sigue pendiente, con la reserva y sin plata en el libro.
        Assert.Equal("pendiente", (await admin.GetFromJsonAsync<PedidoPanelDto>($"{RutaPanel}/{pedido.Id}"))!.Estado);
        Assert.Equal(2, (await VarianteEnElPanelAsync(admin, productoId)).StockReservado);
        Assert.Empty(await AyudasFinanzas.MovimientosAsync(api));

        var entregado = await CambiarEstadoAsync(admin, pedido.Id, "entregado", null, 48_500m, "mercado_pago");
        Assert.Equal(HttpStatusCode.OK, entregado.StatusCode);
        var (cobro, cuenta) = Assert.Single(await AyudasFinanzas.MovimientosAsync(api));
        Assert.Equal(
            ("mercado_pago", "ingreso", 48_500m, "pedido_web", pedido.Id, "Pedido web", $"Pedido web {pedido.Numero}"),
            (cuenta, cobro.Tipo, cobro.Monto, cobro.Origen, cobro.OrigenId, cobro.Categoria, cobro.Descripcion));

        // Reintento: el pedido ya está entregado (409) y el cobro no se duplica.
        Assert.Equal(
            HttpStatusCode.Conflict, (await CambiarEstadoAsync(admin, pedido.Id, "entregado", null, 48_500m, "mercado_pago")).StatusCode);
        Assert.Single(await AyudasFinanzas.MovimientosAsync(api));
    }

    [Fact]
    public async Task La_tienda_publica_y_el_carrito_del_navegador_no_cuentan_lo_reservado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (productoId, varianteId) = await PublicarAsync(admin, stock: 3);
        var anonimo = api.Cliente();

        var antes = (await anonimo.GetFromJsonAsync<ProductoPublicoDto>($"{RutaPublica}/{productoId}"))!;
        Assert.Equal(("ultimas_unidades", 3), (antes.Variantes[0].Disponibilidad, antes.Variantes[0].CantidadMaxima));

        await PedidoAsync(await ClienteAsync(api), varianteId, 2);

        var despues = (await anonimo.GetFromJsonAsync<ProductoPublicoDto>($"{RutaPublica}/{productoId}"))!;
        Assert.Equal(("ultimas_unidades", 1), (despues.Variantes[0].Disponibilidad, despues.Variantes[0].CantidadMaxima));

        var respuesta = await anonimo.PostAsJsonAsync(
            $"{RutaPublica}/carrito",
            new CarritoRequest([new ItemDeCarritoRequest(varianteId, 5), new ItemDeCarritoRequest(Guid.NewGuid(), 1)]));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var carrito = (await respuesta.Content.ReadFromJsonAsync<CarritoDto>())!;
        Assert.Equal(
            [(1, 1, "cantidad_reducida"), (1, 0, "no_disponible")],
            carrito.Items.Select(i => (i.Cantidad, i.CantidadMaxima, i.Problema)));
        Assert.Equal(25_000m, carrito.Total);
        Assert.True(carrito.HayProblemas);

        // Con todo reservado figura sin stock.
        await PedidoAsync(await ClienteAsync(api, "uid-beto"), varianteId, 1);
        var agotado = (await anonimo.GetFromJsonAsync<List<ProductoPublicoResumenDto>>(RutaPublica))!;
        Assert.Equal("sin_stock", Assert.Single(agotado).Disponibilidad);

        // Un ajuste negativo no puede pisar lo reservado.
        var ajuste = await admin.PostAsJsonAsync(
            $"{RutaAccesorios}/{productoId}/variantes/{varianteId}/movimientos",
            new RegistrarMovimientoRequest("ajuste_negativo", 1, "Rotura en vidriera"));
        Assert.Equal(HttpStatusCode.Conflict, ajuste.StatusCode);
        Assert.Equal("stock_reservado", await CodigoAsync(ajuste));
    }

    [Fact]
    public async Task Crear_responde_cada_409_y_el_personal_no_tiene_carrito()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (_, varianteId) = await PublicarAsync(admin, stock: 2);

        var personal = await admin.GetAsync($"{RutaCuenta}/carrito");
        Assert.Equal(HttpStatusCode.NotFound, personal.StatusCode);
        Assert.Equal("cuenta_inexistente", await CodigoAsync(personal));
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync($"{RutaCuenta}/carrito")).StatusCode);

        var sinTelefono = await ClienteAsync(api, "uid-sin-telefono", conTelefono: false);
        await PonerEnElCarritoAsync(sinTelefono, varianteId, 1);
        var perfil = await PedirAsync(sinTelefono, 25_000m);
        Assert.Equal(HttpStatusCode.Conflict, perfil.StatusCode);
        var cuerpo = await perfil.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("perfil_incompleto", cuerpo.GetProperty("codigo").GetString());
        Assert.Equal("telefono", cuerpo.GetProperty("campos")[0].GetString());

        var cliente = await ClienteAsync(api);
        var vacio = await PedirAsync(cliente, 0m);
        Assert.Equal("carrito_vacio", await CodigoAsync(vacio));

        await PonerEnElCarritoAsync(cliente, varianteId, 1);
        var precios = await PedirAsync(cliente, 20_000m);
        Assert.Equal(HttpStatusCode.Conflict, precios.StatusCode);
        Assert.Equal("precios_cambiaron", await CodigoAsync(precios));

        await PonerEnElCarritoAsync(cliente, varianteId, 3);
        var sinStock = await PedirAsync(cliente, 75_000m);
        Assert.Equal(HttpStatusCode.Conflict, sinStock.StatusCode);
        var items = (await sinStock.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items");
        Assert.Equal(varianteId, items[0].GetProperty("varianteId").GetGuid());
        Assert.Equal(2, items[0].GetProperty("disponible").GetInt32());

        var invalido = await PedirAsync(cliente, 25_000m, "envio");
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        Assert.Equal("direccion_invalida", await CodigoAsync(invalido));

        Assert.Empty(await EnLaBaseAsync(api, db => db.PedidosTienda.ToListAsync()));
    }

    [Fact]
    public async Task Un_repuesto_no_entra_al_carrito_ni_se_puede_pedir()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        // S29a: un repuesto publicado (sin foto) con stock.
        var creado = await admin.PostAsJsonAsync(
            RutaAccesorios, new ProductoRequest("repuesto", "Módulo de pantalla iPhone 13", null, null, ["iPhone 13"]));
        var repuesto = (await creado.Content.ReadFromJsonAsync<ProductoDto>())!;
        var conVariante = await admin.PostAsJsonAsync(
            $"{RutaAccesorios}/{repuesto.Id}/variantes", new AgregarVarianteRequest("OLED", null, 90_000m, null, 0, 5));
        var repuestoVarianteId = (await conVariante.Content.ReadFromJsonAsync<ProductoDto>())!.Variantes.Single().Id;
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{RutaAccesorios}/{repuesto.Id}/estado", new CambiarEstadoProductoRequest("publicado"))).StatusCode);

        // Carrito del navegador: no_disponible, sin datos del producto.
        var anonimo = api.Cliente();
        var publico = await anonimo.PostAsJsonAsync(
            $"{RutaPublica}/carrito", new CarritoRequest([new ItemDeCarritoRequest(repuestoVarianteId, 1)]));
        Assert.Equal(HttpStatusCode.OK, publico.StatusCode);
        var item = Assert.Single((await publico.Content.ReadFromJsonAsync<CarritoDto>())!.Items);
        Assert.Equal(("no_disponible", 0, 0m, string.Empty), (item.Problema, item.CantidadMaxima, item.Subtotal, item.ProductoNombre));

        // Carrito de la cuenta: no se guarda (ni al reemplazar ni al fusionar); el pedido queda vacío.
        var cliente = await ClienteAsync(api);
        Assert.Empty((await PonerEnElCarritoAsync(cliente, repuestoVarianteId, 1)).Items);
        var fusion = await cliente.PostAsJsonAsync(
            $"{RutaCuenta}/carrito/fusionar", new CarritoRequest([new ItemDeCarritoRequest(repuestoVarianteId, 1)]));
        Assert.Equal(HttpStatusCode.OK, fusion.StatusCode);
        Assert.Empty((await fusion.Content.ReadFromJsonAsync<CarritoDto>())!.Items);
        Assert.Empty((await cliente.GetFromJsonAsync<CarritoDto>($"{RutaCuenta}/carrito"))!.Items);
        Assert.Equal("carrito_vacio", await CodigoAsync(await PedirAsync(cliente, 90_000m)));

        // Un accesorio que estaba en el carrito y pasa a ser repuesto: el pedido lo rechaza como a una variante que ya no
        // se vende (409 sin stock con disponible 0) y el carrito lo muestra no_disponible. Desde S29b la API no deja
        // cambiar un producto entre accesorio y repuesto (409 cambio_de_tipo_no_permitido), así que el cambio se hace en
        // la base (como un dato anterior a esa regla) para seguir cubriendo la defensa del carrito y del pedido.
        var (productoId, varianteId) = await PublicarAsync(admin, "Batería iPhone 12", 30_000m, 5);
        await PonerEnElCarritoAsync(cliente, varianteId, 1);
        var cambio = await admin.PutAsJsonAsync(
            $"{RutaAccesorios}/{productoId}", new ProductoRequest("repuesto", "Batería iPhone 12", null, null, []));
        Assert.Equal(HttpStatusCode.Conflict, cambio.StatusCode);
        Assert.Equal("cambio_de_tipo_no_permitido", await CodigoAsync(cambio));
        await EnLaBaseAsync(api, db => db.Database.ExecuteSqlAsync($"UPDATE productos SET tipo = 'repuesto' WHERE id = {productoId}"));
        var leido = (await cliente.GetFromJsonAsync<CarritoDto>($"{RutaCuenta}/carrito"))!;
        Assert.Equal("no_disponible", Assert.Single(leido.Items).Problema);
        var pedido = await PedirAsync(cliente, 30_000m);
        Assert.Equal(HttpStatusCode.Conflict, pedido.StatusCode);
        var sinStock = (await pedido.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items");
        Assert.Equal(varianteId, sinStock[0].GetProperty("varianteId").GetGuid());
        Assert.Equal(0, sinStock[0].GetProperty("disponible").GetInt32());
        Assert.Empty(await EnLaBaseAsync(api, db => db.PedidosTienda.ToListAsync()));
    }

    [Fact]
    public async Task El_cliente_cancela_su_pedido_pendiente_y_libera_la_reserva()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (productoId, varianteId) = await PublicarAsync(admin, stock: 5);
        var cliente = await ClienteAsync(api);
        var pedido = await PedidoAsync(cliente, varianteId, 2);
        var otro = await ClienteAsync(api, "uid-beto");

        var ajeno = await otro.PostAsJsonAsync($"{RutaCuenta}/pedidos/{pedido.Id}/cancelar", new CancelarPedidoRequest());
        Assert.Equal(HttpStatusCode.NotFound, ajeno.StatusCode);
        Assert.Equal("pedido_inexistente", await CodigoAsync(ajeno));

        var cancelado = await cliente.PostAsJsonAsync($"{RutaCuenta}/pedidos/{pedido.Id}/cancelar", new CancelarPedidoRequest("Me equivoqué"));
        Assert.Equal(HttpStatusCode.OK, cancelado.StatusCode);
        var dto = (await cancelado.Content.ReadFromJsonAsync<PedidoDto>())!;
        Assert.Equal(("cancelado", "cliente", "Me equivoqué"), (dto.Estado, dto.CanceladoPor, dto.MotivoCancelacion));
        Assert.Equal(0, (await VarianteEnElPanelAsync(admin, productoId)).StockReservado);

        var otraVez = await cliente.PostAsJsonAsync($"{RutaCuenta}/pedidos/{pedido.Id}/cancelar", new CancelarPedidoRequest());
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
        Assert.Equal("transicion_invalida", await CodigoAsync(otraVez));
    }

    [Fact]
    public async Task El_panel_prepara_y_cancela_con_motivo_y_valida_el_estado()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (productoId, varianteId) = await PublicarAsync(admin, stock: 5);
        var pedido = await PedidoAsync(await ClienteAsync(api), varianteId, 2);

        var invalido = await admin.GetAsync($"{RutaPanel}?estado=vendido");
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        Assert.Equal(PedidosErrores.EstadoInvalido, await CodigoAsync(invalido));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{RutaPanel}/{Guid.NewGuid()}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(admin, pedido.Id, "preparado")).StatusCode);
        var sinMotivo = await CambiarEstadoAsync(admin, pedido.Id, "cancelado");
        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        Assert.Equal("motivo_requerido", await CodigoAsync(sinMotivo));

        var cancelado = await CambiarEstadoAsync(admin, pedido.Id, "cancelado", "No vino a retirarlo");
        Assert.Equal(HttpStatusCode.OK, cancelado.StatusCode);
        var dto = (await cancelado.Content.ReadFromJsonAsync<PedidoPanelDto>())!;
        Assert.Equal(("cancelado", "local", "No vino a retirarlo"), (dto.Estado, dto.CanceladoPor, dto.MotivoCancelacion));
        var variante = await VarianteEnElPanelAsync(admin, productoId);
        Assert.Equal((5, 0), (variante.StockActual, variante.StockReservado));
        Assert.Empty((await admin.GetFromJsonAsync<PagedResult<PedidoPanelResumenDto>>($"{RutaPanel}?estado=activos"))!.Items);
        Assert.Single((await admin.GetFromJsonAsync<PagedResult<PedidoPanelResumenDto>>(RutaPanel))!.Items);
    }

    [Fact]
    public async Task Permisos_del_panel_recepcion_si_tecnico_y_cuentas_de_cliente_no()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (_, varianteId) = await PublicarAsync(admin, stock: 5);
        var cliente = await ClienteAsync(api);
        var pedido = await PedidoAsync(cliente, varianteId, 1);
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(RutaPanel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(RutaPanel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync(RutaPanel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync($"{RutaPanel}/{pedido.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CambiarEstadoAsync(tecnico, pedido.Id, "preparado")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CambiarEstadoAsync(cliente, pedido.Id, "preparado")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await recepcion.GetAsync(RutaPanel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEstadoAsync(recepcion, pedido.Id, "preparado")).StatusCode);
        Assert.Contains(Permisos.PedidosGestionar, (await EnLaBaseAsync(api, db => db.RolesPermisos
            .Where(rp => rp.RolId == RolesDeSistema.RecepcionVentasId)
            .Select(rp => rp.PermisoCodigo)
            .ToListAsync())));
    }

    [Fact]
    public async Task El_vigilante_cancela_los_pendientes_vencidos_y_libera_la_reserva()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var (productoId, varianteId) = await PublicarAsync(admin, stock: 5);
        var cliente = await ClienteAsync(api);
        var vencido = await PedidoAsync(cliente, varianteId, 2);
        var vigente = await PedidoAsync(cliente, varianteId, 1);
        await EnLaBaseAsync(api, db => db.Database.ExecuteSqlRawAsync(
            "UPDATE pedidos_tienda SET vence_en = now() - interval '1 hour' WHERE id = {0}", vencido.Id));

        int cantidad;
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            cantidad = await scope.ServiceProvider.GetRequiredService<VencerPedidosHandler>().HandleAsync(default);
        }

        Assert.Equal(1, cantidad);
        var dto = (await cliente.GetFromJsonAsync<PedidoDto>($"{RutaCuenta}/pedidos/{vencido.Id}"))!;
        Assert.Equal(("cancelado", "vencimiento", "Venció la reserva"), (dto.Estado, dto.CanceladoPor, dto.MotivoCancelacion));
        Assert.Equal("pendiente", (await cliente.GetFromJsonAsync<PedidoDto>($"{RutaCuenta}/pedidos/{vigente.Id}"))!.Estado);
        Assert.Equal(1, (await VarianteEnElPanelAsync(admin, productoId)).StockReservado);
        var accion = await EnLaBaseAsync(api, db => db.Auditoria
            .Where(r => r.Entidad == EntidadesAuditadas.Pedido && r.EntidadId == vencido.Id)
            .OrderByDescending(r => r.Fecha)
            .Select(r => r.Accion)
            .FirstAsync());
        Assert.Equal(AccionesAuditadas.Vencido, accion);
    }
}
