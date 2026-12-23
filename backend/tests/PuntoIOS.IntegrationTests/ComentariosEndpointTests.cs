using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Comentarios;
using PuntoIOS.Application.Features.Comentarios.Panel;
using PuntoIOS.Application.Features.Mostrador;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Comentarios de clientes contra PostgreSQL real: quién puede comentar qué (y que nadie se entere de lo ajeno), uno por
/// compra aunque lleguen varios a la vez, qué datos salen a la web y cómo los borran el cliente y el local.
/// </summary>
public class ComentariosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string RutaCuenta = "/api/v1/mi-cuenta/comentarios";
    private const string RutaPortal = "/api/v1/portal/comentarios";
    private const string RutaPublica = "/api/v1/publico/comentarios";
    private const string RutaPanel = "/api/v1/comentarios";
    private const string Texto = "Muy buena atención, volvería siempre.";

    private const string Apellido = "Zubizarreta";
    private const string Telefono = "3498 776655";
    private const string Email = "luz.zubizarreta@correo.com";

    private static readonly string[] Imeis = CompraDeIphonesEndpointTests.Imeis;

    private static readonly Dictionary<string, string?> LimitesAltos = new(CompraDeIphonesEndpointTests.LimitesAltos)
    {
        ["Portal:ConsultasPorMinutoPorIp"] = "10000",
        ["Portal:ConsultasPorMinutoPorCodigo"] = "10000",
        ["Portal:IntentosInvalidosParaBloquear"] = "10000",
    };

    private Task<TestApi> CrearApiAsync() => TestApi.CrearAsync(postgres, LimitesAltos);

    private static Task<ClienteDto> FichaAsync(HttpClient admin, string nombre = "Luz María", string? telefono = null) =>
        AyudasPortal.CrearClienteAsync(admin, nombre, Apellido, email: Email, telefono: telefono);

    /// <summary>Orden de la ficha, con un equipo con IMEI, llevada hasta <paramref name="estado"/>.</summary>
    private static async Task<OrdenReparacionDto> OrdenAsync(
        HttpClient admin, Guid clienteId, string estado = "entregado", string? imei = null)
    {
        var equipo = await AyudasPortal.CrearEquipoAsync(admin, clienteId, imei);
        var creada = await admin.PostAsJsonAsync(
            AyudasOrdenes.Ruta, new RecibirEquipoRequest(clienteId, equipo.Id, null, "Se cayó al agua", ["conector_carga"]));
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var orden = (await creada.Content.ReadFromJsonAsync<OrdenReparacionDto>())!;
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, estado);
        return orden;
    }

    private static async Task<VentaDeMostradorDto> VentaAsync(HttpClient admin, Guid clienteId, Guid varianteId, params Guid[] celulares)
    {
        var respuesta = await admin.PostAsJsonAsync(
            "/api/v1/mostrador/ventas",
            new RegistrarVentaRequest(
                [new ItemDeVentaRequest(varianteId, 1)],
                "efectivo",
                clienteId,
                null,
                [.. celulares.Select(c => new CelularDeVentaRequest(c, 850_000m, "30_dias"))]));
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<VentaDeMostradorDto>())!;
    }

    private static async Task<HttpClient> CuentaAsync(TestApi api, string uid, string? codigo = null)
    {
        var http = await CompraDeIphonesEndpointTests.CompradorAsync(api, uid);
        if (codigo is not null)
        {
            Assert.Equal(
                HttpStatusCode.OK, (await http.PostAsJsonAsync("/api/v1/mi-cuenta/vincular", new VincularRequest(codigo))).StatusCode);
        }

        return http;
    }

    private static async Task<MisComentariosDto> MiosAsync(HttpClient cuenta) =>
        (await cuenta.GetFromJsonAsync<MisComentariosDto>(RutaCuenta))!;

    private static async Task<MisComentariosDto> MiosPorCodigoAsync(HttpClient anonimo, string codigo)
    {
        var respuesta = await anonimo.PostAsJsonAsync($"{RutaPortal}/consulta", new ConsultaPortalRequest(codigo));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        AyudasPortal.AssertEncabezadosPrivados(respuesta);
        return (await respuesta.Content.ReadFromJsonAsync<MisComentariosDto>())!;
    }

    private static Task<HttpResponseMessage> ComentarAsync(
        HttpClient cuenta, string? tipo, object? id, decimal? estrellas = 5, string? texto = Texto) =>
        cuenta.PostAsJsonAsync(RutaCuenta, new ComentarRequest(tipo, id?.ToString(), estrellas, texto));

    private static Task<HttpResponseMessage> ComentarPorCodigoAsync(
        HttpClient anonimo, string? codigo, object? id, decimal? estrellas = 5, string? texto = Texto) =>
        anonimo.PostAsJsonAsync(RutaPortal, new ComentarPortalRequest(codigo, id?.ToString(), estrellas, texto));

    private static async Task<MiComentarioDto> CreadoAsync(HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<MiComentarioDto>())!;
    }

    private static Task ProblemaAsync(HttpResponseMessage respuesta, HttpStatusCode estado, string codigo) =>
        CompraDeIphonesEndpointTests.ProblemaAsync(respuesta, estado, codigo);

    private static async Task<PagedResult<ComentarioPublicoDto>> PublicosAsync(TestApi api, string filtro = "") =>
        (await api.Cliente().GetFromJsonAsync<PagedResult<ComentarioPublicoDto>>(RutaPublica + filtro))!;

    private static async Task<PagedResult<ComentarioPanelDto>> PanelAsync(HttpClient http, string filtro = "") =>
        (await http.GetFromJsonAsync<PagedResult<ComentarioPanelDto>>(RutaPanel + filtro))!;

    private static async Task<ComentarioPanelDto> CambiarAsync(HttpClient http, Guid id, string accion)
    {
        var respuesta = await http.PostAsync($"{RutaPanel}/{id}/{accion}", null);
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<ComentarioPanelDto>())!;
    }

    [Fact]
    public async Task Con_la_ficha_vinculada_comenta_una_vez_cada_compra_y_a_la_web_sale_solo_lo_publico()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var ficha = await FichaAsync(admin, telefono: Telefono);
        var orden = await OrdenAsync(admin, ficha.Id, imei: "356938035643809");
        await OrdenAsync(admin, ficha.Id, "listo_para_retirar");

        // Un celular suelto, uno dentro de una venta de mostrador y otro dentro de un pedido web: los dos últimos no van aparte.
        var suelto = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[0]);
        var deMostrador = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[1]);
        var dePedido = await CompraDeIphonesEndpointTests.PublicarIphoneAsync(admin, Imeis[2]);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin, costo: 9_123m);
        Assert.Equal(
            HttpStatusCode.Created,
            (await admin.PostAsJsonAsync(
                $"{AyudasFinanzas.RutaCelulares}/{suelto}/venta", new VenderCelularRequest(ficha.Id, 850_000m, "efectivo", "30_dias"))).StatusCode);
        var ventaDeCelular = await AyudasCompras.EnLaBaseAsync(
            api, db => db.VentasCelular.Where(v => v.CelularId == suelto).Select(v => v.Id).SingleAsync());
        var venta = await VentaAsync(admin, ficha.Id, funda, deMostrador);
        await AyudasFinanzas.VentaMostradorAsync(admin, funda, 1, "efectivo"); // de nadie

        var cuenta = await CuentaAsync(api, "uid-luz", await AyudasPortal.GenerarCodigoAsync(admin, ficha.Id));
        await CompraDeIphonesEndpointTests.PonerEnElCarritoAsync(cuenta, [], dePedido);
        var pedido = await CompraDeIphonesEndpointTests.PedidoAsync(
            await CompraDeIphonesEndpointTests.PedirAsync(cuenta, 850_000m, [dePedido]));
        Assert.DoesNotContain((await MiosAsync(cuenta)).ParaComentar, c => c.Tipo == "pedido");
        var entregado = await admin.PostAsJsonAsync(
            $"/api/v1/pedidos/{pedido.Id}/estado",
            new { estado = "entregado", montoCobrado = 850_000m, metodoPago = "efectivo", garantias = new[] { new { celularId = dePedido, garantia = "30_dias" } } });
        Assert.True(entregado.StatusCode == HttpStatusCode.OK, await entregado.Content.ReadAsStringAsync());

        // Lo que puede comentar: el nombre es el de la cuenta (Ana Pérez), no el de la ficha.
        var mios = await MiosAsync(cuenta);
        Assert.Equal("Ana P.", mios.NombrePublico);
        Assert.Empty(mios.Hechos);
        Assert.Equal(
            new (string, Guid, string, long?)[]
            {
                ("celular", ventaDeCelular, "iPhone 13 128 GB Azul", null),
                ("pedido", pedido.Id, $"Pedido {pedido.Numero}", null),
                ("reparacion", orden.Id, "Reparación · iPhone 13", orden.Numero),
                ("venta", venta.Id, "Funda MagSafe y 1 más", null),
            },
            mios.ParaComentar.OrderBy(c => c.Tipo, StringComparer.Ordinal).Select(c => (c.Tipo, c.Id, c.Titulo, c.Numero)));

        foreach (var compra in mios.ParaComentar)
        {
            var respuesta = await ComentarAsync(cuenta, compra.Tipo, compra.Id, 4, $"  Todo   perfecto con mi {compra.Tipo} \n");
            AyudasPortal.AssertEncabezadosPrivados(respuesta);
            var hecho = await CreadoAsync(respuesta);
            Assert.Equal(
                (compra.Tipo, compra.Id, compra.Titulo, 4, $"Todo perfecto con mi {compra.Tipo}", false, compra.Numero),
                (hecho.Tipo, hecho.ReferenciaId, hecho.Titulo, hecho.Estrellas, hecho.Texto, hecho.QuitadoPorElLocal, hecho.Numero));
            await ProblemaAsync(await ComentarAsync(cuenta, compra.Tipo, compra.Id), HttpStatusCode.Conflict, "ya_comentado");
        }

        mios = await MiosAsync(cuenta);
        Assert.Empty(mios.ParaComentar);
        Assert.Equal(4, mios.Hechos.Count);
        Assert.Equal(orden.Numero, Assert.Single(mios.Hechos, h => h.Numero is not null).Numero);

        // La web: sin sesión, la caché es breve y el JSON entero no lleva nada más que lo del contrato.
        var publica = await api.Cliente().GetAsync(RutaPublica);
        Assert.Equal(HttpStatusCode.OK, publica.StatusCode);
        Assert.True(publica.Headers.CacheControl!.MaxAge <= TimeSpan.FromSeconds(60));
        var json = await publica.Content.ReadAsStringAsync();
        var raiz = JsonDocument.Parse(json).RootElement;
        Assert.Equal(["items", "page", "pageSize", "totalCount", "totalPages"], raiz.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        var items = raiz.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(4, items.Count);
        Assert.All(items, item => Assert.Equal(
            ["equipo", "estrellas", "id", "mes", "motivo", "nombre", "texto"],
            item.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)));
        Assert.Equal(
            [("compra", null), ("compra", null), ("compra", null), ("reparacion", "iPhone 13")],
            items.Select(i => (i.GetProperty("motivo").GetString(), i.GetProperty("equipo").GetString()))
                .OrderBy(x => x.Item1, StringComparer.Ordinal));

        // Los ids son al azar: se sacan para que sus dígitos no coincidan de casualidad con un IMEI o un monto.
        var ids = mios.Hechos.SelectMany(h => new[] { h.ReferenciaId }).Append(ficha.Id).Append(suelto).ToList();
        Assert.All(ids, id => Assert.DoesNotContain(id.ToString(), json, StringComparison.OrdinalIgnoreCase));
        var visible = Regex.Unescape(Regex.Replace(json, "\"id\":\"[^\"]+\"", string.Empty));
        string[] prohibidos =
        [
            Apellido, "Pérez", "Luz", "3498", "776655", "123456", Email, "@", "uid-luz", "356938035643809", "3809",
            .. Imeis, .. Imeis.Select(i => i[^4..]), "PED-", "V-0", pedido.Numero, venta.Numero, "850", "8000", "25000", "9123", "agua",
            "conector", "128", "Azul", "Negro", "Funda",
        ];
        Assert.All(prohibidos, dato => Assert.DoesNotContain(dato, visible, StringComparison.OrdinalIgnoreCase));

        // En el panel, el celular suelto se enlaza por su ficha (no por la venta); los demás, por su propio id.
        var panel = (await PanelAsync(admin)).Items.ToDictionary(c => c.Referencia.Tipo, c => c.Referencia);
        Assert.Equal(new ReferenciaDeComentarioDto("celular", suelto, null), panel["celular"]);
        Assert.Equal(new ReferenciaDeComentarioDto("reparacion", orden.Id, orden.Numero.ToString()), panel["reparacion"]);
        Assert.Equal(new ReferenciaDeComentarioDto("pedido", pedido.Id, pedido.Numero), panel["pedido"]);
        Assert.Equal(new ReferenciaDeComentarioDto("venta", venta.Id, venta.Numero), panel["venta"]);
        var delCelular = (await PanelAsync(admin)).Items.Single(c => c.Referencia.Tipo == "celular").Id;
        Assert.Equal(suelto, (await CambiarAsync(admin, delCelular, "borrar")).Referencia.Id);
        Assert.Equal(suelto, (await CambiarAsync(admin, delCelular, "mostrar")).Referencia.Id);
        Assert.Equal(ventaDeCelular, (await MiosAsync(cuenta)).Hechos.Single(h => h.Id == delCelular).ReferenciaId);
    }

    [Fact]
    public async Task Lo_ajeno_lo_inexistente_y_lo_no_entregado_responden_exactamente_lo_mismo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var otra = await FichaAsync(admin, "Eva");
        var entregadaDeLuz = await OrdenAsync(admin, luz.Id);
        var sinEntregar = await OrdenAsync(admin, otra.Id, "listo_para_retirar");
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);
        var ventaDeLuz = await VentaAsync(admin, luz.Id, funda);
        var ventaDeNadie = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 1, "efectivo");
        var codigoDeEva = await AyudasPortal.GenerarCodigoAsync(admin, otra.Id);
        await AyudasPortal.GenerarCodigoAsync(admin, luz.Id);
        var eva = await CuentaAsync(api, "uid-eva", codigoDeEva);
        var sinFicha = await CuentaAsync(api, "uid-nadie");

        // La de Luz ya está comentada: tampoco se nota.
        var luzCuenta = await CuentaAsync(api, "uid-luz", (await (await admin.PostAsync(
            $"/api/v1/clientes/{luz.Id}/seguimiento/consultar", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        var deLuz = await CreadoAsync(await ComentarAsync(luzCuenta, "reparacion", entregadaDeLuz.Id));

        var respuestas = new List<HttpResponseMessage>();
        foreach (var cuenta in new[] { eva, sinFicha })
        {
            respuestas.AddRange([
                await ComentarAsync(cuenta, "reparacion", entregadaDeLuz.Id),
                await ComentarAsync(cuenta, "reparacion", sinEntregar.Id),
                await ComentarAsync(cuenta, "reparacion", Guid.NewGuid()),
                await ComentarAsync(cuenta, "venta", ventaDeLuz.Id),
                await ComentarAsync(cuenta, "venta", ventaDeNadie.Id),
                await ComentarAsync(cuenta, "pedido", ventaDeLuz.Id),
                await ComentarAsync(cuenta, "canje", ventaDeLuz.Id),
                await ComentarAsync(cuenta, null, null),
                await ComentarAsync(cuenta, "reparacion", "1"),
            ]);
        }

        var anonimo = api.Cliente();
        respuestas.AddRange([
            await ComentarPorCodigoAsync(anonimo, codigoDeEva, entregadaDeLuz.Id),
            await ComentarPorCodigoAsync(anonimo, codigoDeEva, sinEntregar.Id),
            await ComentarPorCodigoAsync(anonimo, codigoDeEva, Guid.NewGuid()),
            await ComentarPorCodigoAsync(anonimo, codigoDeEva, null),
        ]);

        var cuerpos = new HashSet<string>();
        foreach (var respuesta in respuestas)
        {
            Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
            var cuerpo = (await respuesta.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>())!;
            Assert.Equal("compra_inexistente", cuerpo["codigo"].GetString());
            cuerpos.Add(string.Join('|', cuerpo.Where(p => p.Key != "traceId").OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}")));
        }

        Assert.Single(cuerpos);
        Assert.Empty((await MiosAsync(eva)).ParaComentar);
        Assert.Empty((await MiosAsync(eva)).Hechos);

        // Borrar uno ajeno es lo mismo que borrar uno que no existe.
        await ProblemaAsync(await eva.DeleteAsync($"{RutaCuenta}/{deLuz.Id}"), HttpStatusCode.NotFound, "comentario_inexistente");
        await ProblemaAsync(await eva.DeleteAsync($"{RutaCuenta}/{Guid.NewGuid()}"), HttpStatusCode.NotFound, "comentario_inexistente");
        Assert.Equal(1, (await PublicosAsync(api)).TotalCount);

        // Sin sesión y sin cuenta de cliente.
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(RutaCuenta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ComentarAsync(anonimo, "reparacion", entregadaDeLuz.Id)).StatusCode);
        await ProblemaAsync(await ComentarAsync(admin, "reparacion", entregadaDeLuz.Id), HttpStatusCode.NotFound, "cuenta_inexistente");
    }

    [Fact]
    public async Task Estrellas_texto_y_enlaces_invalidos_no_guardan_nada_ni_revelan_si_la_compra_existe()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var orden = await OrdenAsync(admin, luz.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, luz.Id);
        var cuenta = await CuentaAsync(api, "uid-luz", codigo);
        var anonimo = api.Cliente();

        (decimal? Estrellas, string? Texto, string Codigo)[] casos =
        [
            (null, Texto, "estrellas_invalidas"), (0, Texto, "estrellas_invalidas"), (6, Texto, "estrellas_invalidas"),
            (4.5m, Texto, "estrellas_invalidas"), (5, null, "texto_invalido"), (5, "Muy bueno", "texto_invalido"),
            (5, "\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B\u200B", "texto_invalido"),
            (5, new string('a', 500) + "b", "texto_invalido"), (5, "Entren a sitio.com que conviene", "texto_con_enlaces"),
            (5, "Entren a https://sitio que conviene", "texto_con_enlaces"),
        ];
        foreach (var (estrellas, texto, esperado) in casos)
        {
            foreach (var id in new[] { orden.Id, Guid.NewGuid() })
            {
                await ProblemaAsync(await ComentarAsync(cuenta, "reparacion", id, estrellas, texto), HttpStatusCode.BadRequest, esperado);
                await ProblemaAsync(await ComentarPorCodigoAsync(anonimo, codigo, id, estrellas, texto), HttpStatusCode.BadRequest, esperado);
            }
        }

        Assert.Equal(0, (await PublicosAsync(api)).TotalCount);
        Assert.Equal(0, await AyudasCompras.EnLaBaseAsync(api, db => db.ComentariosCliente.CountAsync()));

        // En el límite, y con HTML: se guarda tal cual, como texto.
        var justo = "<script>alert('hola')</script> & \"todo\" 👨‍👩‍👧‍👦".PadRight(490, 'a');
        var hecho = await CreadoAsync(await ComentarPorCodigoAsync(anonimo, codigo, orden.Id, 1, justo));
        Assert.Equal(justo, hecho.Texto);
        Assert.Equal(justo, Assert.Single((await PublicosAsync(api)).Items).Texto);
    }

    [Fact]
    public async Task Por_el_codigo_solo_sus_reparaciones_con_los_controles_del_portal()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var orden = await OrdenAsync(admin, luz.Id);
        await VentaAsync(admin, luz.Id, await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin));
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, luz.Id);
        var anonimo = api.Cliente();

        var mios = await MiosPorCodigoAsync(anonimo, codigo);
        Assert.Equal("Luz Z.", mios.NombrePublico);
        var reparacion = Assert.Single(mios.ParaComentar);
        var enElPortal = Assert.Single((await (await AyudasPortal.ConsultarAsync(anonimo, codigo)).Content.ReadFromJsonAsync<PortalDto>())!.Reparaciones);
        Assert.Equal(("reparacion", orden.Id, (long?)enElPortal.Numero), (reparacion.Tipo, reparacion.Id, reparacion.Numero));
        Assert.Equal(enElPortal.EntregadoEn, reparacion.Fecha);

        var respuesta = await ComentarPorCodigoAsync(anonimo, codigo, orden.Id);
        AyudasPortal.AssertEncabezadosPrivados(respuesta);
        var hecho = await CreadoAsync(respuesta);
        Assert.Equal(orden.Numero, hecho.Numero);
        await ProblemaAsync(await ComentarPorCodigoAsync(anonimo, codigo, orden.Id), HttpStatusCode.Conflict, "ya_comentado");
        var guardado = Assert.Single((await MiosPorCodigoAsync(anonimo, codigo)).Hechos);
        Assert.Equal(hecho, guardado with { Fecha = hecho.Fecha }); // PostgreSQL redondea la fecha a microsegundos

        // El código inválido se ve igual que en el portal.
        var delPortal = await AyudasPortal.ConsultarAsync(anonimo, "XXXX");
        foreach (var invalida in new[]
        {
            await anonimo.PostAsJsonAsync($"{RutaPortal}/consulta", new ConsultaPortalRequest("XXXX")),
            await ComentarPorCodigoAsync(anonimo, "XXXX", orden.Id),
            await ComentarPorCodigoAsync(anonimo, null, orden.Id),
        })
        {
            Assert.Equal(delPortal.StatusCode, invalida.StatusCode);
            AyudasPortal.AssertEncabezadosPrivados(invalida);
            Assert.Equal("codigo_invalido", await AyudasPortal.CodigoDeErrorAsync(invalida));
        }

        // Al vincular la ficha, la cuenta ve hecho el que se escribió por el código y lo puede borrar.
        var cuenta = await CuentaAsync(api, "uid-luz", codigo);
        var desdeLaCuenta = await MiosAsync(cuenta);
        Assert.Equal(guardado, Assert.Single(desdeLaCuenta.Hechos));
        Assert.Equal("venta", Assert.Single(desdeLaCuenta.ParaComentar).Tipo);
        Assert.Equal(HttpStatusCode.NoContent, (await cuenta.DeleteAsync($"{RutaCuenta}/{hecho.Id}")).StatusCode);
        Assert.Equal(orden.Id, Assert.Single((await MiosPorCodigoAsync(anonimo, codigo)).ParaComentar).Id);
    }

    [Fact]
    public async Task Los_codigos_equivocados_bloquean_tambien_desde_los_comentarios_y_comparten_el_cupo()
    {
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?>
        {
            ["Portal:ConsultasPorMinutoPorIp"] = "4",
            ["Portal:IntentosInvalidosParaBloquear"] = "2",
        });
        var admin = api.ClienteAdministrador();
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, (await FichaAsync(admin)).Id);
        var anonimo = api.Cliente();

        Assert.Equal(HttpStatusCode.NotFound, (await ComentarPorCodigoAsync(anonimo, "XXXX", Guid.NewGuid())).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await anonimo.PostAsJsonAsync($"{RutaPortal}/consulta", new ConsultaPortalRequest("XXXX"))).StatusCode);

        // Bloqueada: ni el código bueno, ni por acá ni por el portal.
        foreach (var respuesta in new[]
        {
            await ComentarPorCodigoAsync(anonimo, codigo, Guid.NewGuid()),
            await anonimo.PostAsJsonAsync($"{RutaPortal}/consulta", new ConsultaPortalRequest(codigo)),
            await AyudasPortal.ConsultarAsync(anonimo, codigo),
        })
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, respuesta.StatusCode);
            Assert.True(respuesta.Headers.RetryAfter?.Delta > TimeSpan.Zero);
            Assert.Equal("demasiados_intentos", await AyudasPortal.CodigoDeErrorAsync(respuesta));
        }
    }

    [Fact]
    public async Task Si_llegan_varios_a_la_vez_por_la_cuenta_y_por_el_codigo_queda_uno_solo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var orden = await OrdenAsync(admin, luz.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, luz.Id);
        var cuenta = await CuentaAsync(api, "uid-luz", codigo);
        var anonimo = api.Cliente();

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 12).Select(i =>
            i % 2 == 0 ? ComentarAsync(cuenta, "reparacion", orden.Id) : ComentarPorCodigoAsync(anonimo, codigo, orden.Id)));

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var repetida in respuestas.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await ProblemaAsync(repetida, HttpStatusCode.Conflict, "ya_comentado");
        }

        Assert.Equal(1, (await PublicosAsync(api)).TotalCount);

        // El que perdió no deja nada escrito: ni aviso ni auditoría.
        Assert.Equal(1, await AyudasCompras.EnLaBaseAsync(api, db => db.Auditoria.CountAsync(a => a.Entidad == "comentario")));
        Assert.Equal(1, await AyudasCompras.EnLaBaseAsync(api, db => db.Notificaciones.CountAsync(n => n.Tipo == "comentario_nuevo")));
    }

    [Fact]
    public async Task El_indice_unico_frena_el_segundo_aunque_se_saltee_la_verificacion()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var orden = await OrdenAsync(admin, luz.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, luz.Id);
        await CreadoAsync(await ComentarPorCodigoAsync(api.Cliente(), codigo, orden.Id));

        async Task<string?> DuplicarAsync(bool borrado, bool quitado) => await AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            try
            {
                await db.Database.ExecuteSqlAsync($"""
                    INSERT INTO comentarios_cliente (id, local_id, tipo, referencia_id, titulo, nombre, estrellas, texto, texto_busqueda,
                        creado_en, borrado_por_el_cliente_en, quitado_en)
                    SELECT gen_random_uuid(), local_id, tipo, referencia_id, titulo, nombre, estrellas, texto, texto_busqueda, creado_en,
                        CASE WHEN {borrado} THEN now() END, CASE WHEN {quitado} THEN now() END
                    FROM comentarios_cliente LIMIT 1
                    """);
                return null;
            }
            catch (Npgsql.PostgresException ex)
            {
                return ex.ConstraintName;
            }
        });

        Assert.Equal("IX_comentarios_cliente_uno_por_compra", await DuplicarAsync(borrado: false, quitado: false));
        Assert.Equal("IX_comentarios_cliente_uno_por_compra", await DuplicarAsync(borrado: false, quitado: true));
        Assert.Null(await DuplicarAsync(borrado: true, quitado: false));
    }

    [Fact]
    public async Task El_cliente_borra_el_suyo_y_escribe_otro_y_desvincular_la_ficha_no_le_quita_los_que_hizo()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var orden = await OrdenAsync(admin, luz.Id);
        var venta = await VentaAsync(admin, luz.Id, await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin));
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, luz.Id);
        var cuenta = await CuentaAsync(api, "uid-luz", codigo);

        var primero = await CreadoAsync(await ComentarAsync(cuenta, "reparacion", orden.Id));
        Assert.Equal(HttpStatusCode.NoContent, (await cuenta.DeleteAsync($"{RutaCuenta}/{primero.Id}")).StatusCode);
        Assert.Equal(0, (await PublicosAsync(api)).TotalCount);
        await ProblemaAsync(await cuenta.DeleteAsync($"{RutaCuenta}/{primero.Id}"), HttpStatusCode.NotFound, "comentario_inexistente");

        // El que borró el cliente no figura en el panel, ni se puede volver a mostrar.
        Assert.Empty((await PanelAsync(admin, "?estado=borrados")).Items);
        await ProblemaAsync(await admin.PostAsync($"{RutaPanel}/{primero.Id}/mostrar", null), HttpStatusCode.NotFound, "comentario_inexistente");
        await ProblemaAsync(await admin.PostAsync($"{RutaPanel}/{primero.Id}/borrar", null), HttpStatusCode.NotFound, "comentario_inexistente");

        var segundo = await CreadoAsync(await ComentarAsync(cuenta, "reparacion", orden.Id, 3, "Pensándolo mejor, tres estrellas."));
        await CreadoAsync(await ComentarAsync(cuenta, "venta", venta.Id));

        // Desvinculada: los dos siguen en la web y en su cuenta, y los puede borrar; no puede comentar nada nuevo de la ficha.
        Assert.Equal(HttpStatusCode.OK, (await cuenta.DeleteAsync("/api/v1/mi-cuenta/vincular")).StatusCode);
        var mios = await MiosAsync(cuenta);
        Assert.Equal((0, 2), (mios.ParaComentar.Count, mios.Hechos.Count));
        Assert.Equal(2, (await PublicosAsync(api)).TotalCount);
        Assert.Equal(HttpStatusCode.NoContent, (await cuenta.DeleteAsync($"{RutaCuenta}/{segundo.Id}")).StatusCode);
        Assert.Equal(1, (await PublicosAsync(api)).TotalCount);
        await ProblemaAsync(await ComentarAsync(cuenta, "reparacion", orden.Id), HttpStatusCode.NotFound, "compra_inexistente");
    }

    [Fact]
    public async Task El_local_lo_borra_y_lo_vuelve_a_mostrar_y_mientras_tanto_el_cliente_no_puede_escribir_otro()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var luz = await FichaAsync(admin);
        var orden = await OrdenAsync(admin, luz.Id);
        var otra = await OrdenAsync(admin, luz.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, luz.Id);
        var cuenta = await CuentaAsync(api, "uid-luz", codigo);
        var malo = await CreadoAsync(await ComentarAsync(cuenta, "reparacion", orden.Id, 1, "Un desastre, no vuelvo más."));
        var bueno = await CreadoAsync(await ComentarAsync(cuenta, "reparacion", otra.Id));

        // Aviso en la campanita de quien puede borrar.
        var avisos = (await gestion.GetFromJsonAsync<PagedResult<NotificacionDto>>("/api/v1/notificaciones"))!.Items
            .Where(n => n.Tipo == "comentario_nuevo").ToList();
        Assert.Equal(2, avisos.Count);
        Assert.All(avisos, a => Assert.Equal(("Ana P. dejó un comentario", "/comentarios"), (a.Titulo, a.Enlace)));
        Assert.Contains(avisos, a => a.Texto == "1 estrella: Un desastre, no vuelvo más.");

        Assert.Equal([bueno.Id, malo.Id], (await PanelAsync(gestion)).Items.Select(c => c.Id));
        Assert.Equal(malo.Id, Assert.Single((await PanelAsync(gestion, "?q=DESASTRE%20ana")).Items).Id);
        Assert.Equal(malo.Id, Assert.Single((await PanelAsync(gestion, $"?estado=visibles&q=desastre%20{orden.Numero}")).Items).Id);
        Assert.Empty((await PanelAsync(gestion, "?q=%25%25%25")).Items);
        await ProblemaAsync(await gestion.GetAsync($"{RutaPanel}?estado=otros"), HttpStatusCode.BadRequest, "estado_invalido");

        var borrado = await CambiarAsync(gestion, malo.Id, "borrar");
        Assert.Equal(("borrado", "gestion@x.com", true), (borrado.Estado, borrado.BorradoPor, borrado.BorradoEn is not null));
        Assert.Equal(bueno.Id, Assert.Single((await PublicosAsync(api)).Items).Id);
        Assert.Equal(bueno.Id, Assert.Single((await PanelAsync(gestion)).Items).Id);

        // Repetir no falla ni cambia quién lo borró.
        var repetido = await CambiarAsync(admin, malo.Id, "borrar");
        Assert.Equal("gestion@x.com", repetido.BorradoPor);
        Assert.Equal("gestion@x.com", Assert.Single((await PanelAsync(gestion, "?estado=borrados")).Items).BorradoPor);

        // El cliente lo ve como quitado: no lo puede borrar ni escribir otro, ni por la cuenta ni por el código.
        Assert.True((await MiosAsync(cuenta)).Hechos.Single(h => h.Id == malo.Id).QuitadoPorElLocal);
        Assert.Empty((await MiosAsync(cuenta)).ParaComentar);
        await ProblemaAsync(await cuenta.DeleteAsync($"{RutaCuenta}/{malo.Id}"), HttpStatusCode.Conflict, "quitado_por_el_local");
        await ProblemaAsync(await ComentarAsync(cuenta, "reparacion", orden.Id), HttpStatusCode.Conflict, "ya_comentado");
        await ProblemaAsync(await ComentarPorCodigoAsync(api.Cliente(), codigo, orden.Id), HttpStatusCode.Conflict, "ya_comentado");

        var mostrado = await CambiarAsync(gestion, malo.Id, "mostrar");
        Assert.Equal(("visible", null, null), (mostrado.Estado, mostrado.BorradoPor, mostrado.BorradoEn));
        await CambiarAsync(gestion, malo.Id, "mostrar");
        Assert.Equal(2, (await PublicosAsync(api)).TotalCount);
        await ProblemaAsync(await admin.PostAsync($"{RutaPanel}/{Guid.NewGuid()}/borrar", null), HttpStatusCode.NotFound, "comentario_inexistente");

        // Auditado una vez cada cambio, con quién.
        var auditoria = await AyudasCompras.EnLaBaseAsync(api, db => db.Auditoria.AsNoTracking()
            .Where(a => a.EntidadId == malo.Id).OrderBy(a => a.Fecha).ToListAsync());
        Assert.Equal(["creado", "comentario_quitado", "comentario_mostrado"], auditoria.Select(a => a.Accion));
        Assert.Null(auditoria[0].UsuarioId);
        Assert.All(auditoria.Skip(1), a => Assert.NotNull(a.UsuarioId));
    }

    [Fact]
    public async Task Si_el_cliente_lo_borra_mientras_el_local_lo_quita_gana_uno_y_el_otro_se_entera()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var orden = await OrdenAsync(admin, luz.Id);
        var cuenta = await CuentaAsync(api, "uid-luz", await AyudasPortal.GenerarCodigoAsync(admin, luz.Id));

        for (var i = 0; i < 6; i++)
        {
            var hecho = await CreadoAsync(await ComentarAsync(cuenta, "reparacion", orden.Id));
            var borrar = cuenta.DeleteAsync($"{RutaCuenta}/{hecho.Id}");
            var quitar = admin.PostAsync($"{RutaPanel}/{hecho.Id}/borrar", null);
            var (delCliente, delLocal) = (await borrar, await quitar);

            if (delCliente.StatusCode == HttpStatusCode.NoContent)
            {
                await ProblemaAsync(delLocal, HttpStatusCode.NotFound, "comentario_inexistente");
            }
            else
            {
                await ProblemaAsync(delCliente, HttpStatusCode.Conflict, "quitado_por_el_local");
                Assert.Equal(HttpStatusCode.OK, delLocal.StatusCode);
                await CambiarAsync(admin, hecho.Id, "mostrar");
                Assert.Equal(HttpStatusCode.NoContent, (await cuenta.DeleteAsync($"{RutaCuenta}/{hecho.Id}")).StatusCode);
            }
        }
    }

    [Fact]
    public async Task Al_anular_la_venta_su_comentario_deja_de_verse_y_ya_no_se_puede_comentar()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var funda = await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin);
        var comentada = await VentaAsync(admin, luz.Id, funda);
        var sinComentar = await VentaAsync(admin, luz.Id, funda);
        var cuenta = await CuentaAsync(api, "uid-luz", await AyudasPortal.GenerarCodigoAsync(admin, luz.Id));
        var hecho = await CreadoAsync(await ComentarAsync(cuenta, "venta", comentada.Id));
        Assert.Equal(1, (await PublicosAsync(api)).TotalCount);

        Assert.Equal(HttpStatusCode.OK, (await AyudasFinanzas.AnularMostradorAsync(admin, comentada.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AyudasFinanzas.AnularMostradorAsync(admin, sinComentar.Id)).StatusCode);

        var publicos = await PublicosAsync(api);
        Assert.Equal((0, 0), (publicos.TotalCount, publicos.Items.Count));
        Assert.Empty((await PanelAsync(admin)).Items);
        await ProblemaAsync(await ComentarAsync(cuenta, "venta", sinComentar.Id), HttpStatusCode.NotFound, "compra_inexistente");

        // Quien lo escribió lo sigue pudiendo borrar.
        Assert.Empty((await MiosAsync(cuenta)).ParaComentar);
        Assert.Equal(HttpStatusCode.NoContent, (await cuenta.DeleteAsync($"{RutaCuenta}/{hecho.Id}")).StatusCode);
    }

    [Fact]
    public async Task Al_reemplazar_una_ficha_duplicada_valen_las_compras_de_la_vieja()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var vieja = await FichaAsync(admin, "Lucecita", "3498 700001");
        var orden = await OrdenAsync(admin, vieja.Id);
        var venta = await VentaAsync(admin, vieja.Id, await CompraDeIphonesEndpointTests.PublicarFundaAsync(admin));
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, vieja.Id);
        var hecho = await CreadoAsync(await ComentarPorCodigoAsync(api.Cliente(), codigo, orden.Id));

        // Reemplazada dos veces seguidas: vieja → del medio → vigente.
        var actual = vieja.Id;
        foreach (var nombre in new[] { "Luz", "Lucía" })
        {
            var respuesta = await admin.PostAsJsonAsync(
                "/api/v1/clientes", new CrearClienteRequest(nombre, Apellido, "3498 700001", null, null, null, AnularClienteId: actual));
            Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
            actual = (await respuesta.Content.ReadFromJsonAsync<ClienteDto>())!.Id;
        }

        var porCodigo = await MiosPorCodigoAsync(api.Cliente(), codigo);
        Assert.Equal("Lucía Z.", porCodigo.NombrePublico);
        Assert.Equal(hecho.Id, Assert.Single(porCodigo.Hechos).Id);

        var cuenta = await CuentaAsync(api, "uid-luz", codigo);
        var mios = await MiosAsync(cuenta);
        Assert.Equal(hecho.Id, Assert.Single(mios.Hechos).Id);
        Assert.Equal(venta.Id, Assert.Single(mios.ParaComentar).Id);
        await CreadoAsync(await ComentarAsync(cuenta, "venta", venta.Id));
        await ProblemaAsync(await ComentarAsync(cuenta, "reparacion", orden.Id), HttpStatusCode.Conflict, "ya_comentado");

        // El nombre quedó copiado al comentar.
        Assert.Equal(["Ana P.", "Lucecita Z."], (await PublicosAsync(api)).Items.Select(c => c.Nombre));
    }

    [Fact]
    public async Task El_nombre_de_google_no_filtra_el_apellido()
    {
        using var api = await CrearApiAsync();
        var http = api.Cliente(TestApi.CrearToken("uid-google", "persona@x.com")); // name = "Usuario de prueba"
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/sesion")).StatusCode);

        var respuesta = await http.GetAsync(RutaCuenta);
        AyudasPortal.AssertEncabezadosPrivados(respuesta);
        Assert.Equal("Usuario P.", (await respuesta.Content.ReadFromJsonAsync<MisComentariosDto>())!.NombrePublico);
    }

    [Fact]
    public async Task Una_persona_no_puede_escribir_y_borrar_sin_fin()
    {
        using var api = await CrearApiAsync();
        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var orden = await OrdenAsync(admin, luz.Id);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, luz.Id);
        var cuenta = await CuentaAsync(api, "uid-luz", codigo);
        for (var i = 0; i < 10; i++)
        {
            var hecho = await CreadoAsync(await ComentarAsync(cuenta, "reparacion", orden.Id));
            Assert.Equal(HttpStatusCode.NoContent, (await cuenta.DeleteAsync($"{RutaCuenta}/{hecho.Id}")).StatusCode);
        }

        // Tampoco cambiando de la cuenta al código.
        foreach (var respuesta in new[]
        {
            await ComentarAsync(cuenta, "reparacion", orden.Id), await ComentarPorCodigoAsync(api.Cliente(), codigo, orden.Id),
        })
        {
            await ProblemaAsync(respuesta, HttpStatusCode.TooManyRequests, "demasiadas_consultas");
            Assert.InRange(respuesta.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromHours(23), TimeSpan.FromHours(24));
        }

        Assert.Equal(0, (await PublicosAsync(api)).TotalCount);
    }

    [Fact]
    public async Task Los_limites_por_ip_valen_para_escribir_y_para_leer()
    {
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?>
        {
            ["MiCuenta:EscriturasPorMinutoPorIp"] = "2",
            ["CatalogoPublico:ConsultasPorMinutoPorIp"] = "2",
        });
        var cuenta = api.Cliente(TestApi.CrearToken("uid-ana", "ana@x.com"));
        Assert.Equal(HttpStatusCode.OK, (await cuenta.GetAsync("/api/v1/sesion")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await ComentarAsync(cuenta, "reparacion", Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cuenta.DeleteAsync($"{RutaCuenta}/{Guid.NewGuid()}")).StatusCode);
        await ProblemaAsync(await ComentarAsync(cuenta, "reparacion", Guid.NewGuid()), HttpStatusCode.TooManyRequests, "demasiadas_consultas");

        var anonimo = api.Cliente();
        await anonimo.GetAsync(RutaPublica);
        await anonimo.GetAsync(RutaPublica);
        await ProblemaAsync(await anonimo.GetAsync(RutaPublica), HttpStatusCode.TooManyRequests, "demasiadas_consultas");
    }

    [Fact]
    public async Task La_pagina_publica_va_del_mas_nuevo_al_mas_viejo_de_a_doce_como_mucho()
    {
        using var api = await CrearApiAsync();
        var vacia = await PublicosAsync(api);
        Assert.Equal((0, 0, 12), (vacia.TotalCount, vacia.Items.Count, vacia.PageSize)); // sin comentarios de ejemplo

        var admin = api.ClienteAdministrador();
        var luz = await FichaAsync(admin);
        var codigo = await AyudasPortal.GenerarCodigoAsync(admin, luz.Id);
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add((await CreadoAsync(await ComentarPorCodigoAsync(api.Cliente(), codigo, (await OrdenAsync(admin, luz.Id)).Id))).Id);
        }

        ids.Reverse();
        Assert.Equal(ids, (await PublicosAsync(api, "?pageSize=100")).Items.Select(c => c.Id));
        Assert.Equal(12, (await PublicosAsync(api, "?pageSize=100")).PageSize);
        var segunda = await PublicosAsync(api, "?page=2&pageSize=2");
        Assert.Equal((2, 2, 3, 2), (segunda.Page, segunda.PageSize, segunda.TotalCount, segunda.TotalPages));
        Assert.Equal(ids[2], Assert.Single(segunda.Items).Id);
    }

    [Fact]
    public async Task Matriz_de_autorizacion_del_panel()
    {
        using var api = await CrearApiAsync();
        var id = Guid.NewGuid();
        (HttpClient Http, bool Puede)[] casos =
        [
            (api.ClienteAdministrador(), true),
            (api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id)), true),
            (api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId)), true),
            (api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId)), false),
            (api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId)), false),
            (await CuentaAsync(api, "uid-ana"), false),
        ];
        foreach (var (http, puede) in casos)
        {
            Assert.Equal(puede ? HttpStatusCode.OK : HttpStatusCode.Forbidden, (await http.GetAsync(RutaPanel)).StatusCode);
            foreach (var accion in new[] { "borrar", "mostrar" })
            {
                Assert.Equal(
                    puede ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden,
                    (await http.PostAsync($"{RutaPanel}/{id}/{accion}", null)).StatusCode);
            }
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(RutaPanel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().PostAsync($"{RutaPanel}/{id}/borrar", null)).StatusCode);
    }
}
