using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Canjes;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// "Para hacer hoy" contra PostgreSQL real: cada cantidad es el total de la lista que abre su renglón, cada renglón pide su
/// permiso, y el panel hace una sola consulta por renglón visible.
/// </summary>
public class PanelPendientesEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/panel/pendientes";
    private const string Celulares = AyudasFinanzas.RutaCelulares;
    private const string Accesorios = AyudasCompras.RutaAccesorios;

    /// <summary>IMEI válidos (Luhn) y distintos.</summary>
    private static readonly string[] Imeis =
    [
        "355260181590838", "350166131860913", "353909960308240", "356281948219932", "355181909378654", "357975432319483",
    ];

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 1, 2, 3, 4, 5, 6];

    private static readonly Dictionary<string, string?> LimitesAltos = new()
    {
        ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "10000",
        ["MiCuenta:EscriturasPorMinutoPorIp"] = "10000",
        ["Pedidos:PedidosPorMinutoPorIp"] = "10000",
        ["Canjes:SolicitudesPor10MinutosPorIp"] = "10000",
        ["Canjes:SolicitudesPorDiaPorIp"] = "10000",
    };

    /// <summary>Los renglones en el orden acordado, con los permisos de cada uno y lo que deja <see cref="SembrarTodoAsync"/>.</summary>
    private static readonly (string Codigo, int Cantidad, string[] Permisos)[] Renglones =
    [
        ("comprobantes_por_revisar", 2, [Permisos.PedidosGestionar]),
        ("devoluciones_por_hacer", 1, [Permisos.PedidosGestionar]),
        ("pedidos_por_entregar", 2, [Permisos.PedidosGestionar]),
        ("canjes_por_cotizar", 2, [Permisos.CanjesGestionar]),
        ("reparaciones_para_entregar", 2, [Permisos.ReparacionesRecepcion]),
        ("celulares_para_publicar", 2, [Permisos.CelularesGestionar]),
        ("celulares_sin_costo", 1, [Permisos.CelularesGestionar, Permisos.CelularesVerCostos]),
        ("repuestos_por_reponer", 1, [Permisos.RepuestosGestionar]),
        ("accesorios_por_reponer", 1, [Permisos.AccesoriosStock]),
        ("caja_sin_cerrar", 1, [Permisos.CajaOperar]),
    ];

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    private static async Task<HttpResponseMessage> OkAsync(Task<HttpResponseMessage> solicitud)
    {
        var respuesta = await solicitud;
        Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return respuesta;
    }

    private static async Task<List<(string Codigo, int Cantidad)>> PendientesAsync(HttpClient http) =>
        (await http.GetFromJsonAsync<JsonElement>(Ruta)).GetProperty("pendientes").EnumerateArray()
            .Select(p => (p.GetProperty("codigo").GetString()!, p.GetProperty("cantidad").GetInt32()))
            .ToList();

    private static async Task<int> TotalAsync(HttpClient http, string lista) =>
        (await http.GetFromJsonAsync<JsonElement>("/api/v1/" + lista)).GetProperty("totalCount").GetInt32();

    /// <summary>Cuenta de cliente (como al ingresar: GET /sesion) con el perfil completo.</summary>
    private static async Task<HttpClient> CuentaAsync(TestApi api, string uid)
    {
        var http = api.Cliente(TestApi.CrearToken(uid, $"{uid}@x.com"));
        await OkAsync(http.GetAsync("/api/v1/sesion"));
        await OkAsync(http.PutAsJsonAsync(
            "/api/v1/mi-cuenta/perfil", new PerfilRequest("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe")));
        return http;
    }

    /// <summary>
    /// Un pedido por cada combinación, cada uno de una cuenta: 2 informados, 1 a devolver, 2 pagados sin entregar, y otros
    /// que no hay que contar.
    /// </summary>
    private static async Task PedidosAsync(TestApi api, HttpClient admin)
    {
        var (productoId, varianteId) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda MagSafe", stockInicial: 50);
        using var foto = new MultipartFormDataContent();
        Archivo(foto, "foto", "funda.jpg");
        await OkAsync(admin.PostAsync($"{Accesorios}/{productoId}/fotos", foto));
        await OkAsync(admin.PostAsJsonAsync($"{Accesorios}/{productoId}/estado", new CambiarEstadoProductoRequest("publicado")));

        (string Estado, string Pago)[] combinaciones =
        [
            ("pendiente", "informado"), ("preparado", "informado"), ("cancelado", "a_devolver"),
            ("pendiente", "pagado"), ("preparado", "pagado"),
            ("entregado", "pagado"), ("cancelado", "devuelto"), ("pendiente", "sin_pagar"), ("pendiente", "rechazado"),
        ];
        foreach (var ((estado, pago), numero) in combinaciones.Select((c, i) => (c, i)))
        {
            var cuenta = await CuentaAsync(api, $"uid-pedido-{numero}");
            await OkAsync(cuenta.PutAsJsonAsync("/api/v1/mi-cuenta/carrito", new CarritoRequest([new ItemDeCarritoRequest(varianteId, 1)])));
            var pedido = (await (await OkAsync(cuenta.PostAsJsonAsync(
                "/api/v1/mi-cuenta/pedidos", new CrearPedidoRequest("retiro", null, null, 10_000m, "whatsapp"))))
                .Content.ReadFromJsonAsync<PedidoDto>())!;
            await AyudasCompras.EnLaBaseAsync(api, db => db.PedidosTienda.Where(p => p.Id == pedido.Id).ExecuteUpdateAsync(
                s => s.SetProperty(p => p.Estado, estado).SetProperty(p => p.EstadoDePago, pago)));
        }
    }

    private static void Archivo(MultipartFormDataContent contenido, string campo, string nombre)
    {
        var archivo = new ByteArrayContent(Jpeg);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        contenido.Add(archivo, campo, nombre);
    }

    /// <summary>2 nuevos, 1 cotizado y 1 cerrado.</summary>
    private static async Task CanjesAsync(TestApi api, HttpClient admin)
    {
        var cuenta = await CuentaAsync(api, "uid-canje");
        async Task<Guid> PedirAsync(string imei)
        {
            using var formulario = new MultipartFormDataContent
            {
                { new StringContent("iphone_13"), "modelo" },
                { new StringContent("128 GB"), "almacenamiento" },
                { new StringContent("87"), "porcentajeBateria" },
                { new StringContent(imei), "imei" },
            };
            Archivo(formulario, "captura", "historial.jpg");
            Archivo(formulario, "fotos", "foto1.jpg");
            var creada = await OkAsync(cuenta.PostAsync("/api/v1/mi-cuenta/canjes", formulario));
            return (await creada.Content.ReadFromJsonAsync<SolicitudDeCanjeDto>())!.Id;
        }

        await OkAsync(admin.PostAsJsonAsync(
            $"/api/v1/canjes/{await PedirAsync(Imeis[0])}/cerrar", new CerrarCanjeRequest("sin_acuerdo", null)));
        await OkAsync(admin.PostAsJsonAsync(
            $"/api/v1/canjes/{await PedirAsync(Imeis[1])}/ofertas", new OfertaCanjeRequest(300_000m, null, $"{InicioDeHoy().AddDays(7):yyyy-MM-dd}")));
        await PedirAsync(Imeis[2]);
        await PedirAsync(Imeis[3]);
    }

    /// <summary>Una orden en cada estado del catálogo: esperan retiro la lista y la devolución sin reparar.</summary>
    private static async Task ReparacionesAsync(TestApi api, HttpClient admin)
    {
        foreach (var estado in EstadosDeReparacion.Catalogo.Keys)
        {
            if (estado == EstadosDeReparacion.EsperandoRecepcion)
            {
                await AyudasOrdenes.PedidoWebAsync(api, admin);
            }
            else
            {
                await AyudasOrdenes.LlevarAsync(admin, (await AyudasOrdenes.OrdenAsync(admin)).Id, estado);
            }
        }
    }

    private static Task<HttpResponseMessage> EstadoDeCelularAsync(HttpClient admin, Guid id, string estado) =>
        OkAsync(admin.PostAsJsonAsync($"{Celulares}/{id}/estado", new CambiarEstadoCelularRequest(estado)));

    /// <summary>
    /// 2 ocultos porque se cayó la venta, 1 que se cayó y se volvió a publicar y 1 ocultado a mano; 1 vendido sin costo y 1
    /// vendido con costo.
    /// </summary>
    private static async Task CelularesAsync(TestApi api, HttpClient admin)
    {
        var ids = new List<Guid>();
        foreach (var imei in Imeis)
        {
            ids.Add((await AyudasFinanzas.CelularDisponibleAsync(admin, imei)).Id);
        }

        foreach (var caido in ids.Take(3))
        {
            await AyudasFinanzas.ReservarAsync(admin, caido, 100_000m, "transferencia_bancaria");
            await OkAsync(admin.PostAsJsonAsync($"{Celulares}/{caido}/reserva/cancelar", new CancelarReservaRequest("No vino")));
        }

        await EstadoDeCelularAsync(admin, ids[2], "disponible");
        await EstadoDeCelularAsync(admin, ids[3], "oculto");
        await AyudasFinanzas.VenderCelularAsync(api, admin, ids[4], 900_000m, "transferencia_bancaria");
        await OkAsync(admin.PutAsJsonAsync($"{Celulares}/{ids[5]}/costo", new CambiarCostoCompraRequest(600_000m)));
        await AyudasFinanzas.VenderCelularAsync(api, admin, ids[5], 900_000m, "transferencia_bancaria");
    }

    /// <summary>
    /// 1 con stock bajo (con dos variantes bajas: es un solo renglón de la lista), 1 con stock de sobra, 1 cuya única variante
    /// baja está inactiva y 1 archivado sin stock, que ya no se repone.
    /// </summary>
    private static async Task StockAsync(HttpClient admin, string tipo)
    {
        var (dosBajas, _) = await AyudasCompras.ProductoConVarianteAsync(admin, $"{tipo} dos bajas", tipo, stockInicial: 1, stockMinimo: 2);
        await OkAsync(admin.PostAsJsonAsync(
            $"{Accesorios}/{dosBajas}/variantes", new AgregarVarianteRequest("Otra", null, 10_000m, null, 1, 0)));
        await AyudasCompras.ProductoConVarianteAsync(admin, $"{tipo} de sobra", tipo, stockInicial: 5, stockMinimo: 2);
        var (inactiva, variante) = await AyudasCompras.ProductoConVarianteAsync(admin, $"{tipo} inactiva", tipo);
        await OkAsync(admin.PutAsJsonAsync(
            $"{Accesorios}/{inactiva}/variantes/{variante}", new ActualizarVarianteRequest("Única", Precio: 10_000m, Activa: false)));
        var (archivado, _) = await AyudasCompras.ProductoConVarianteAsync(admin, $"{tipo} archivado", tipo);
        await OkAsync(admin.PostAsJsonAsync($"{Accesorios}/{archivado}/estado", new CambiarEstadoProductoRequest("archivado")));
    }

    /// <summary>Caja abierta, movida a ese momento.</summary>
    private static async Task CajaAbiertaAsync(TestApi api, HttpClient admin, DateTimeOffset abierta)
    {
        await OkAsync(admin.PostAsJsonAsync("/api/v1/finanzas/caja/abrir", new AbrirCajaRequest(10_000m)));
        await MoverCajaAsync(api, abierta);
    }

    private static Task<int> MoverCajaAsync(TestApi api, DateTimeOffset abierta) => AyudasCompras.EnLaBaseAsync(
        api, db => db.CajasDiarias.ExecuteUpdateAsync(s => s.SetProperty(c => c.AbiertaEn, abierta.ToUniversalTime())));

    /// <summary>Las 0:00 de hoy en Argentina.</summary>
    private static DateTimeOffset InicioDeHoy()
    {
        var huso = TimeSpan.FromHours(-3);
        return new DateTimeOffset(DateTimeOffset.UtcNow.ToOffset(huso).Date, huso);
    }

    private static async Task SembrarTodoAsync(TestApi api, HttpClient admin)
    {
        await PedidosAsync(api, admin);
        await CanjesAsync(api, admin);
        await ReparacionesAsync(api, admin);
        await CelularesAsync(api, admin);
        await StockAsync(admin, "repuesto");
        await StockAsync(admin, "funda");
        await CajaAbiertaAsync(api, admin, InicioDeHoy().AddMinutes(-1));
    }

    [Theory]
    [InlineData("comprobantes_por_revisar", "pedidos?pago=informado", 9)]
    [InlineData("devoluciones_por_hacer", "pedidos?pago=a_devolver", 9)]
    [InlineData("pedidos_por_entregar", "pedidos?pendiente=entregar", 9)]
    [InlineData("canjes_por_cotizar", "canjes?estado=nueva", 4)]
    [InlineData("reparaciones_para_entregar", "reparaciones?pendiente=entregar", 9)]
    [InlineData("celulares_para_publicar", "celulares?pendiente=publicar", 6)]
    [InlineData("celulares_sin_costo", "celulares?pendiente=costo", 6)]
    [InlineData("repuestos_por_reponer", "repuestos?stockBajo=true", 4)]
    [InlineData("accesorios_por_reponer", "accesorios?stockBajo=true", 4)]
    public async Task La_cantidad_es_el_total_de_la_lista_que_abre(string codigo, string lista, int sinFiltro)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        await (lista[..lista.IndexOf('?')] switch
        {
            "pedidos" => PedidosAsync(api, admin),
            "canjes" => CanjesAsync(api, admin),
            "reparaciones" => ReparacionesAsync(api, admin),
            "celulares" => CelularesAsync(api, admin),
            "repuestos" => StockAsync(admin, "repuesto"),
            _ => StockAsync(admin, "funda"),
        });

        var cantidad = (await PendientesAsync(admin)).Single(p => p.Codigo == codigo).Cantidad;

        Assert.Equal(Renglones.Single(r => r.Codigo == codigo).Cantidad, cantidad);
        Assert.Equal(cantidad, await TotalAsync(admin, lista));

        // Sin el parámetro (o vacío) la lista sigue trayendo todo.
        Assert.Equal(sinFiltro, await TotalAsync(admin, lista[..lista.IndexOf('?')]));
        Assert.Equal(sinFiltro, await TotalAsync(admin, lista[..(lista.IndexOf('=') + 1)]));
    }

    [Theory]
    [InlineData("repuestos", "repuesto")]
    [InlineData("accesorios", "funda")]
    public async Task Un_archivado_con_stock_bajo_solo_aparece_si_se_piden_los_archivados(string lista, string tipo)
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        await StockAsync(admin, tipo);

        Assert.Equal(1, await TotalAsync(admin, $"{lista}?stockBajo=true"));
        Assert.Equal(1, await TotalAsync(admin, $"{lista}?stockBajo=true&estado=archivado"));
    }

    [Fact]
    public async Task La_caja_cuenta_desde_el_dia_siguiente_en_Argentina_hasta_que_se_cierra()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        Assert.Empty(await PendientesAsync(admin));

        await CajaAbiertaAsync(api, admin, InicioDeHoy());
        Assert.Empty(await PendientesAsync(admin));

        await MoverCajaAsync(api, InicioDeHoy().AddSeconds(-1));
        Assert.Equal([("caja_sin_cerrar", 1)], await PendientesAsync(admin));
        Assert.True((await admin.GetFromJsonAsync<JsonElement>("/api/v1/finanzas/caja")).GetProperty("abierta").GetBoolean());

        await OkAsync(admin.PostAsJsonAsync("/api/v1/finanzas/caja/cerrar", new CerrarCajaRequest(null, 10_000m, null)));
        Assert.Empty(await PendientesAsync(admin));
    }

    [Fact]
    public async Task Cada_renglon_pide_su_permiso_y_cuesta_una_sola_consulta()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        await SembrarTodoAsync(api, admin);

        // La respuesta entera: los códigos en orden y las cantidades, nada más.
        var esperado = JsonSerializer.Serialize(new { pendientes = Renglones.Select(r => new { codigo = r.Codigo, cantidad = r.Cantidad }) });
        Assert.Equal(esperado, await admin.GetStringAsync(Ruta));

        var sinNinguno = await AyudasCompras.UsuarioConPermisosAsync(
            api, "ver@x.com", Permisos.PedidosVer, Permisos.CanjesVer, Permisos.ReparacionesVer, Permisos.CelularesVer,
            Permisos.CelularesVerCostos, Permisos.RepuestosVer, Permisos.AccesoriosVer, Permisos.AccesoriosGestionar, Permisos.FinanzasVer);
        Assert.Equal("{\"pendientes\":[]}", await sinNinguno.GetStringAsync(Ruta));
        var deIdentificarse = await ConsultasAsync(api, () => sinNinguno.GetAsync(Ruta));
        Assert.Equal(deIdentificarse + Renglones.Length, await ConsultasAsync(api, () => admin.GetAsync(Ruta)));

        foreach (var permisos in Renglones.Select(r => r.Permisos).DistinctBy(p => string.Join('+', p)))
        {
            var usuario = await AyudasCompras.UsuarioConPermisosAsync(api, $"{string.Join('-', permisos)}@x.com", permisos);
            var suyos = Renglones.Where(r => r.Permisos.All(permisos.Contains)).ToList();

            Assert.Equal(suyos.Select(r => (r.Codigo, r.Cantidad)), await PendientesAsync(usuario));
            Assert.Equal(deIdentificarse + suyos.Count, await ConsultasAsync(api, () => usuario.GetAsync(Ruta)));
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await (await CuentaAsync(api, "uid-ana")).GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(Ruta)).StatusCode);
    }

    [Fact]
    public async Task Los_filtros_se_combinan_y_rechazan_un_valor_desconocido()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        await PedidosAsync(api, admin);
        await CelularesAsync(api, admin);

        Assert.Equal(1, await TotalAsync(admin, "pedidos?pendiente=entregar&estado=preparado"));
        Assert.Equal(0, await TotalAsync(admin, "pedidos?pendiente=entregar&pago=informado"));
        Assert.Equal(0, await TotalAsync(admin, "celulares?pendiente=publicar&estado=disponible"));
        Assert.Equal(2, await TotalAsync(admin, "celulares?pendiente=publicar&q=iphone"));

        foreach (var lista in new[] { "pedidos", "reparaciones", "celulares" })
        {
            var respuesta = await admin.GetAsync($"/api/v1/{lista}?pendiente=otra");
            Assert.Equal(
                (HttpStatusCode.BadRequest, "pendiente_invalido"), (respuesta.StatusCode, await AyudasCompras.CodigoAsync(respuesta)));
        }
    }

    [Fact]
    public async Task El_filtro_de_costo_pide_ver_costos()
    {
        using var api = await CrearApiAsync();
        var sinCostos = await AyudasCompras.UsuarioConPermisosAsync(
            api, "vendedor@x.com", Permisos.CelularesVer, Permisos.CelularesGestionar);

        var respuesta = await sinCostos.GetAsync($"{Celulares}?pendiente=costo");

        Assert.Equal((HttpStatusCode.Forbidden, "sin_permiso_costos"), (respuesta.StatusCode, await AyudasCompras.CodigoAsync(respuesta)));
        Assert.Equal(HttpStatusCode.OK, (await sinCostos.GetAsync($"{Celulares}?pendiente=publicar")).StatusCode);
    }

    /// <summary>Cuántas consultas hace la solicitud en la base de esta prueba (las demás corren a la vez en otras bases).</summary>
    private static async Task<int> ConsultasAsync(TestApi api, Func<Task<HttpResponseMessage>> solicitud)
    {
        var nombre = await AyudasCompras.EnLaBaseAsync(api, db => Task.FromResult(db.Database.GetDbConnection().Database));
        using var contador = new ContadorDeConsultas(nombre);
        using (DiagnosticListener.AllListeners.Subscribe(contador))
        {
            await OkAsync(solicitud());
        }

        return contador.Cantidad;
    }

    private sealed class ContadorDeConsultas(string baseDeDatos)
        : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly List<IDisposable> _suscripciones = [];
        private int _cantidad;

        public int Cantidad => _cantidad;

        public void OnNext(DiagnosticListener value)
        {
            if (value.Name == DbLoggerCategory.Name)
            {
                _suscripciones.Add(value.Subscribe(this));
            }
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value.Key == RelationalEventId.CommandExecuted.Name
                && value.Value is CommandExecutedEventData datos
                && datos.Command.Connection?.Database == baseDeDatos)
            {
                Interlocked.Increment(ref _cantidad);
            }
        }

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void Dispose() => _suscripciones.ForEach(s => s.Dispose());
    }
}
