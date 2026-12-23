using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Efectivo;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Contar la plata: lo que tiene que haber en el cajón, los conteos con su ajuste en el libro y los cruces reales con cobros,
/// gastos, transferencias y otros conteos. <see cref="AyudasFinanzas.EfectivoAsync"/> comprueba en cada lectura que lo último
/// contado + lo que entró − lo que salió sea lo que tiene que haber.
/// </summary>
public class EfectivoEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasFinanzas.Ruta;
    private static readonly TimeSpan Plazo = TimeSpan.FromSeconds(30);

    private static DateOnly Hoy => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-3)).DateTime);

    private static Task<HttpResponseMessage> GastoAsync(HttpClient http, Guid cuentaId, decimal monto, DateOnly? dia = null) =>
        http.PostAsJsonAsync($"{Ruta}/gastos", new RegistrarGastoRequest(dia, cuentaId, CategoriasDeGasto.Insumos, monto, null));

    private static Task<HttpResponseMessage> TransferirAsync(HttpClient http, Guid origen, Guid destino, decimal monto) =>
        http.PostAsJsonAsync($"{Ruta}/transferencias", new RegistrarTransferenciaRequest(origen, destino, monto, null));

    private static async Task CreadoAsync(Task<HttpResponseMessage> solicitud)
    {
        var respuesta = await solicitud.WaitAsync(Plazo);
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
    }

    private static async Task<decimal> SaldoAsync(HttpClient http, string codigo = "efectivo") =>
        (await http.GetFromJsonAsync<List<CuentaDeDineroDto>>($"{Ruta}/cuentas"))!.Single(c => c.Codigo == codigo).Saldo;

    private static async Task CambioAsync(HttpResponseMessage respuesta, decimal tieneQueHaber)
    {
        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ("cambio_el_efectivo", tieneQueHaber),
            (problema.GetProperty("codigo").GetString(), problema.GetProperty("tieneQueHaber").GetDecimal()));
    }

    /// <summary>Un cobro en efectivo a medio hacer: escrito y sin confirmar hasta que se llame a la devolución.</summary>
    private static async Task<Func<Task>> CobroEnCursoAsync(TestApi api, decimal monto)
    {
        var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var transaccion = await db.Database.BeginTransactionAsync();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<RegistradorDeMovimientosDeDinero>().RegistrarIngresoPorMetodoPagoAsync(
            "efectivo", monto, CategoriasDeMovimientoDeDinero.VentaMostrador, OrigenesDeMovimientoDeDinero.Mostrador, Guid.NewGuid(),
            null, null, DateTimeOffset.UtcNow, default));
        await db.SaveChangesAsync();
        return async () =>
        {
            await transaccion.CommitAsync();
            await scope.DisposeAsync();
        };
    }

    /// <summary>Para comparar: la base guarda la fecha con microsegundos y la respuesta de recién guardado trae un dígito más.</summary>
    private static ConteoDto SinFecha(ConteoDto? conteo) => conteo! with { Fecha = default };

    private static async Task SigueEsperandoAsync(Task tarea)
    {
        await Task.Delay(500);
        Assert.False(tarea.IsCompleted);
    }

    [Fact]
    public async Task De_punta_a_punta_con_cobros_gastos_de_ayer_transferencias_y_una_venta_anulada()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");
        Assert.Equal(
            """{"tieneQueHaber":0,"ultimoConteo":null,"entro":0,"salio":0,"movimientos":[],"cantidadDeMovimientos":0,"hayMovimientosOcultos":false}""",
            await admin.GetStringAsync($"{Ruta}/efectivo"));

        // Antes de contar por primera vez cuenta todo el libro.
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 2_000m, "efectivo");
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 7_000m, "tarjeta_debito");
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", stockInicial: 5);
        var venta = await AyudasFinanzas.VentaMostradorAsync(admin, funda, 1, "efectivo");
        var sinContar = await AyudasFinanzas.EfectivoAsync(admin);
        Assert.Equal((2_000m + venta.Total, null, 2), (sinContar.TieneQueHaber, sinContar.UltimoConteo, sinContar.CantidadDeMovimientos));

        // Primer conteo: punto de partida, con su propio origen y sin contar como sobrante.
        var primero = await AyudasFinanzas.ContarAsync(admin, 50_000m, sinContar.TieneQueHaber);
        Assert.True(primero.EsInicial);
        Assert.Equal((sinContar.TieneQueHaber, 50_000m - sinContar.TieneQueHaber, "Administrador inicial"), (primero.Esperado, primero.Diferencia, primero.UsuarioNombre));
        var (inicial, cuentaInicial) = Assert.Single(await AyudasFinanzas.DeAsync(api, "efectivo_inicial", primero.Id));
        Assert.Equal(
            ("efectivo", TiposDeMovimientoDeDinero.Ingreso, primero.Diferencia, "Efectivo inicial"),
            (cuentaInicial, inicial.Tipo, inicial.Monto, inicial.Categoria));
        var recien = await AyudasFinanzas.EfectivoAsync(admin);
        Assert.Equal((50_000m, SinFecha(primero), 0m, 0m, 0), (recien.TieneQueHaber, SinFecha(recien.UltimoConteo), recien.Entro, recien.Salio, recien.CantidadDeMovimientos));

        // Después: un cobro, un gasto con fecha de ayer, un depósito y la anulación de la venta de antes del conteo.
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 5_000m, "efectivo");
        await CreadoAsync(GastoAsync(admin, efectivo, 1_000m, Hoy.AddDays(-1)));
        await CreadoAsync(TransferirAsync(admin, efectivo, banco, 4_000m));
        Assert.Equal(HttpStatusCode.OK, (await AyudasFinanzas.AnularMostradorAsync(admin, venta.Id)).StatusCode);
        var despues = await AyudasFinanzas.EfectivoAsync(admin);
        Assert.Equal((50_000m - venta.Total, SinFecha(primero)), (despues.TieneQueHaber, SinFecha(despues.UltimoConteo)));
        Assert.Equal((5_000m, 5_000m + venta.Total, 4), (despues.Entro, despues.Salio, despues.CantidadDeMovimientos));
        Assert.Equal(["mostrador", "transferencia", "reparacion", "gasto"], despues.Movimientos.Select(m => m.Origen));

        // Lo que se mandó tiene que ser lo que hay ahora.
        await CambioAsync(await AyudasFinanzas.EnviarConteoAsync(admin, 50_000m, 50_000m), despues.TieneQueHaber);
        await CambioAsync(await AyudasFinanzas.EnviarConteoAsync(admin, 50_000m, null), despues.TieneQueHaber);

        // Faltan 300: egreso "Ajuste de caja" con la nota.
        var falto = await AyudasFinanzas.ContarAsync(admin, despues.TieneQueHaber - 300m, despues.TieneQueHaber, " Vuelto de más ");
        Assert.Equal((-300m, false, "Vuelto de más"), (falto.Diferencia, falto.EsInicial, falto.Nota));
        var (ajuste, _) = Assert.Single(await AyudasFinanzas.DeAsync(api, "cierre", falto.Id));
        Assert.Equal((TiposDeMovimientoDeDinero.Egreso, 300m, "Ajuste de caja", "Vuelto de más"), (ajuste.Tipo, ajuste.Monto, ajuste.Categoria, ajuste.Descripcion));
        Assert.Equal((falto.Contado, falto.Contado), ((await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber, await SaldoAsync(admin)));

        // Sacar todo: contar 0 también vale.
        var cero = await AyudasFinanzas.ContarAsync(admin, 0m, falto.Contado);
        Assert.Equal((-falto.Contado, 0m), (cero.Diferencia, await SaldoAsync(admin)));

        foreach (var (contado, nota, codigo) in new (decimal?, string?, string)[]
        {
            (null, null, "efectivo_contado_invalido"),
            (-1m, null, "efectivo_contado_invalido"),
            (1.001m, null, "efectivo_contado_invalido"),
            (100_000_000m, null, "efectivo_contado_invalido"),
            (0m, new string('x', 301), "nota_invalida"),
        })
        {
            var invalido = await AyudasFinanzas.EnviarConteoAsync(admin, contado, 0m, nota);
            Assert.Equal((HttpStatusCode.BadRequest, codigo), (invalido.StatusCode, await AyudasCompras.CodigoAsync(invalido)));
        }

        // Los conteos, el más nuevo primero, y con la forma acordada.
        var pagina = (await admin.GetFromJsonAsync<PagedResult<ConteoDto>>($"{Ruta}/efectivo/conteos?page=1&pageSize=2"))!;
        Assert.Equal((3, 2), (pagina.TotalCount, pagina.TotalPages));
        Assert.Equal([SinFecha(cero), SinFecha(falto)], pagina.Items.Select(SinFecha));
        var json = (await admin.GetFromJsonAsync<JsonElement>($"{Ruta}/efectivo/conteos")).GetProperty("items")[0];
        Assert.Equal(
            ["id", "fecha", "esperado", "contado", "diferencia", "esInicial", "nota", "usuarioId", "usuarioNombre"],
            json.EnumerateObject().Select(p => p.Name));

        // En el resumen solo cuenta lo que sobró o faltó, no el efectivo inicial.
        var resumen = (await admin.GetFromJsonAsync<ResumenFinancieroDto>($"{Ruta}/resumen?desde={Hoy.AddDays(-1):yyyy-MM-dd}&hasta={Hoy:yyyy-MM-dd}"))!;
        Assert.Equal(falto.Diferencia + cero.Diferencia, resumen.AjustesDeCaja);
        Assert.Equal(
            1, (await admin.GetFromJsonAsync<PagedResult<MovimientoDeDineroDto>>($"{Ruta}/movimientos?origen=efectivo_inicial"))!.TotalCount);
    }

    [Theory]
    [InlineData(-900, 5_000)]
    [InlineData(-900, 0)]
    [InlineData(1_200, 1_200)]
    [InlineData(1_200, 0)]
    [InlineData(0, 0)]
    public async Task El_primer_conteo_arranca_de_cualquier_saldo(decimal saldo, decimal contado)
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        if (saldo > 0)
        {
            await AyudasFinanzas.ReparacionEntregadaAsync(admin, saldo, "efectivo");
        }
        else if (saldo < 0)
        {
            await CreadoAsync(GastoAsync(admin, await AyudasFinanzas.CuentaIdAsync(api, "efectivo"), -saldo));
        }

        Assert.Equal(saldo, (await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber);
        var conteo = await AyudasFinanzas.ContarAsync(admin, contado, saldo);

        Assert.Equal((true, contado - saldo), (conteo.EsInicial, conteo.Diferencia));
        Assert.Equal(contado == saldo ? 0 : 1, (await AyudasFinanzas.DeAsync(api, "efectivo_inicial", conteo.Id)).Count);
        Assert.Equal((contado, contado), ((await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber, await SaldoAsync(admin)));

        // El que sigue ya no es el punto de partida.
        var segundo = await AyudasFinanzas.ContarAsync(admin, contado + 100m, contado);
        Assert.Equal((false, 100m), (segundo.EsInicial, segundo.Diferencia));
    }

    [Fact]
    public async Task El_corte_no_depende_de_las_fechas_ni_del_reloj()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        await AyudasFinanzas.ReparacionEntregadaAsync(admin, 1_000m, "efectivo");
        var conteo = await AyudasFinanzas.ContarAsync(admin, 1_100m, 1_000m);
        await CreadoAsync(GastoAsync(admin, efectivo, 10m));
        await CreadoAsync(GastoAsync(admin, efectivo, 20m));

        // Todo en el mismo instante; después, lo de antes del conteo con fecha posterior y lo de después con fecha anterior.
        foreach (var sql in new[]
        {
            "UPDATE movimientos_dinero m SET fecha = c.fecha, creado_en = c.fecha FROM conteos_de_efectivo c",
            "UPDATE movimientos_dinero m SET (fecha, creado_en) = (SELECT f, f FROM (SELECT c.fecha"
            + " + CASE WHEN m.orden < c.orden THEN interval '1 hour' ELSE interval '-1 hour' END AS f FROM conteos_de_efectivo c) x)",
        })
        {
            await AyudasCompras.EnLaBaseAsync(api, db => db.Database.ExecuteSqlRawAsync(sql));
            var ahora = await AyudasFinanzas.EfectivoAsync(admin);
            Assert.Equal((1_070m, conteo.Id, 0m, 30m, 2), (ahora.TieneQueHaber, ahora.UltimoConteo!.Id, ahora.Entro, ahora.Salio, ahora.CantidadDeMovimientos));
        }
    }

    [Fact]
    public async Task Trae_hasta_200_movimientos_pero_suma_todos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        await AyudasFinanzas.ContarAsync(admin, 100m, 0m);
        await AyudasCompras.EnLaBaseAsync(api, db =>
        {
            db.MovimientosDeDinero.AddRange(Enumerable.Range(1, 205).Select(i => MovimientoDeDinero.Crear(
                LocalesDeSistema.PrincipalId, efectivo, DateTimeOffset.UtcNow, TiposDeMovimientoDeDinero.Ingreso,
                CategoriasDeMovimientoDeDinero.VentaMostrador, i, OrigenesDeMovimientoDeDinero.Mostrador, Guid.NewGuid(), null, null,
                DateTimeOffset.UtcNow)));
            return db.SaveChangesAsync();
        });

        var actual = await AyudasFinanzas.EfectivoAsync(admin);

        Assert.Equal((205, 200, 205m * 206m / 2m), (actual.CantidadDeMovimientos, actual.Movimientos.Count, actual.Entro));
    }

    [Fact]
    public async Task Sin_cuenta_de_efectivo_no_se_puede_contar_y_un_movimiento_pide_transaccion()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var registrador = scope.ServiceProvider.GetRequiredService<RegistradorDeMovimientosDeDinero>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => registrador.RegistrarIngresoPorMetodoPagoAsync(
                "efectivo", 1m, "Venta", OrigenesDeMovimientoDeDinero.Mostrador, Guid.NewGuid(), null, null, DateTimeOffset.UtcNow, default));
        }

        await AyudasCompras.EnLaBaseAsync(api, db => db.Database.ExecuteSqlRawAsync("UPDATE cuentas_dinero SET activa = false WHERE es_efectivo"));
        var respuesta = await AyudasFinanzas.EnviarConteoAsync(admin, 0m, 0m);
        Assert.Equal((HttpStatusCode.Conflict, "cuenta_efectivo_inexistente"), (respuesta.StatusCode, await AyudasCompras.CodigoAsync(respuesta)));
        Assert.Equal((0m, null), ((await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber, (await AyudasFinanzas.EfectivoAsync(admin)).UltimoConteo));
    }

    [Fact]
    public async Task Un_conteo_espera_al_cobro_en_curso_y_ve_lo_que_entro()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await AyudasFinanzas.ContarAsync(admin, 1_000m, 0m);

        var confirmar = await CobroEnCursoAsync(api, 500m);
        var conteo = AyudasFinanzas.EnviarConteoAsync(admin, 1_000m, 1_000m, "Con un cobro en el medio");
        await SigueEsperandoAsync(conteo);
        await confirmar();

        await CambioAsync(await conteo.WaitAsync(Plazo), 1_500m);
        Assert.Equal(1_500m, (await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber);
        Assert.Equal(0m, (await AyudasFinanzas.ContarAsync(admin, 1_500m, 1_500m)).Diferencia);
    }

    [Fact]
    public async Task Un_cobro_que_llega_durante_un_conteo_espera_y_queda_despues()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        await AyudasFinanzas.ContarAsync(admin, 1_000m, 0m);

        // Un conteo a medio hacer: la cuenta bloqueada y su orden ya tomado.
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        await using var transaccion = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM cuentas_dinero WHERE id = {efectivo} FOR UPDATE");
        var conteo = ConteoDeEfectivo.Contar(LocalesDeSistema.PrincipalId, efectivo, 1_000m, 900m, false, null, null, DateTimeOffset.UtcNow);
        db.ConteosDeEfectivo.Add(conteo);
        db.MovimientosDeDinero.Add(conteo.Ajuste()!);

        var gasto = GastoAsync(admin, efectivo, 50m);
        await SigueEsperandoAsync(gasto);
        // Los de otra cuenta no esperan.
        await CreadoAsync(GastoAsync(admin, await AyudasFinanzas.CuentaIdAsync(api, "banco"), 5m));
        await db.SaveChangesAsync();
        await transaccion.CommitAsync();
        await CreadoAsync(gasto);

        var actual = await AyudasFinanzas.EfectivoAsync(admin);
        Assert.Equal((850m, conteo.Id, 50m, 1), (actual.TieneQueHaber, actual.UltimoConteo!.Id, actual.Salio, actual.CantidadDeMovimientos));
    }

    [Theory]
    [InlineData(false, 0, 5_000)] // el primero
    [InlineData(true, 5_000, 5_000)] // justo: lo esperado no cambia
    [InlineData(true, 5_000, 4_800)] // con diferencia
    public async Task El_mismo_conteo_mandado_a_la_vez_queda_una_sola_vez(bool yaSeConto, decimal esperado, decimal contado)
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        if (yaSeConto)
        {
            await AyudasFinanzas.ContarAsync(admin, esperado, 0m);
        }

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => AyudasFinanzas.EnviarConteoAsync(admin, contado, esperado, "Cierre"))).WaitAsync(Plazo);

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var conteos = await Task.WhenAll(respuestas.Select(r => r.Content.ReadFromJsonAsync<ConteoDto>()));
        var unico = Assert.Single(conteos.Select(SinFecha).Distinct());
        Assert.Equal(!yaSeConto, unico.EsInicial);
        Assert.Equal(yaSeConto ? 2 : 1, await AyudasCompras.EnLaBaseAsync(api, db => db.ConteosDeEfectivo.CountAsync()));
        Assert.Equal((contado, contado), ((await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber, await SaldoAsync(admin)));
    }

    [Fact]
    public async Task De_dos_conteos_distintos_a_la_vez_queda_el_primero_y_el_otro_se_entera()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await AyudasFinanzas.ContarAsync(admin, 1_000m, 0m);

        var respuestas = await Task.WhenAll(
            AyudasFinanzas.EnviarConteoAsync(admin, 900m, 1_000m), AyudasFinanzas.EnviarConteoAsync(admin, 800m, 1_000m)).WaitAsync(Plazo);

        var guardado = (await respuestas.Single(r => r.StatusCode == HttpStatusCode.Created).Content.ReadFromJsonAsync<ConteoDto>())!;
        await CambioAsync(respuestas.Single(r => r.StatusCode != HttpStatusCode.Created), guardado.Contado);
        Assert.Equal(SinFecha(guardado), SinFecha((await AyudasFinanzas.EfectivoAsync(admin)).UltimoConteo));
    }

    [Fact]
    public async Task Muchos_cobros_en_efectivo_a_la_vez_no_se_esperan_entre_si()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        await AyudasFinanzas.ContarAsync(admin, 10_000m, 0m);

        // Con un cobro sin confirmar, los demás terminan igual: si se esperaran, no terminaría ninguno.
        var confirmar = await CobroEnCursoAsync(api, 500m);
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => CreadoAsync(GastoAsync(admin, efectivo, 10m))));
        Assert.Equal((9_800m, 20), ((await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber, (await AyudasFinanzas.EfectivoAsync(admin)).CantidadDeMovimientos));
        await confirmar();

        Assert.Equal((10_300m, 21), ((await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber, (await AyudasFinanzas.EfectivoAsync(admin)).CantidadDeMovimientos));
    }

    /// <summary>Ventas, gastos, transferencias cruzadas, conteos y lecturas, todo junto: nada se traba y la cuenta cierra.</summary>
    [Fact]
    public async Task Todo_a_la_vez_no_se_traba_y_la_cuenta_cierra()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");
        var (_, funda) = await AyudasCompras.ProductoConVarianteAsync(admin, "Funda", stockInicial: 100);
        await AyudasFinanzas.ContarAsync(admin, 100_000m, 0m);

        async Task RepetirAsync(int veces, Func<int, Task> accion)
        {
            for (var i = 0; i < veces; i++)
            {
                await accion(i);
            }
        }

        var guardados = 0;
        async Task ContarAsync(int i)
        {
            var tieneQueHaber = (await AyudasFinanzas.EfectivoAsync(admin)).TieneQueHaber;
            var respuesta = await AyudasFinanzas.EnviarConteoAsync(admin, tieneQueHaber + (i % 3) - 1, tieneQueHaber);
            Assert.True(respuesta.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, await respuesta.Content.ReadAsStringAsync());
            guardados += respuesta.StatusCode == HttpStatusCode.Created ? 1 : 0;
        }

        await Task.WhenAll(
            RepetirAsync(12, _ => CreadoAsync(GastoAsync(admin, efectivo, 7m))),
            RepetirAsync(12, _ => CreadoAsync(GastoAsync(admin, efectivo, 3m, Hoy.AddDays(-1)))),
            RepetirAsync(12, _ => CreadoAsync(TransferirAsync(admin, efectivo, banco, 11m))),
            RepetirAsync(12, _ => CreadoAsync(TransferirAsync(admin, banco, efectivo, 5m))),
            RepetirAsync(12, _ => AyudasFinanzas.VentaMostradorAsync(admin, funda, 1, "efectivo")),
            RepetirAsync(30, _ => AyudasFinanzas.EfectivoAsync(admin)),
            RepetirAsync(25, ContarAsync)).WaitAsync(TimeSpan.FromMinutes(2));

        var final = await AyudasFinanzas.EfectivoAsync(admin);
        Assert.Equal(await SaldoAsync(admin), final.TieneQueHaber);
        Assert.Equal(12m * 11m - 12m * 5m, await SaldoAsync(admin, "banco"));
        await AyudasFinanzas.ContarAsync(admin, final.TieneQueHaber, final.TieneQueHaber, "Final");

        // Cada conteo arranca de lo contado en el anterior y espera eso más todo lo que pasó en el medio.
        await AyudasCompras.EnLaBaseAsync(api, async db =>
        {
            var conteos = await db.ConteosDeEfectivo.AsNoTracking().OrderBy(c => c.Orden).ToListAsync();
            var movimientos = await db.MovimientosDeDinero.AsNoTracking().Where(m => m.CuentaId == efectivo).ToListAsync();
            Assert.Equal(guardados + 2, conteos.Count);
            foreach (var (anterior, conteo) in conteos.Zip(conteos.Skip(1)))
            {
                var enElMedio = movimientos.Where(m => m.Orden > anterior.Orden && m.Orden < conteo.Orden && m.OrigenId != anterior.Id && m.OrigenId != conteo.Id);
                Assert.Equal(conteo.Esperado, anterior.Contado + enElMedio.Sum(m => m.EfectoSobreSaldo));
            }

            return true;
        });
    }

    [Fact]
    public async Task Transferencias_cruzadas_a_la_vez_no_se_traban()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var efectivo = await AyudasFinanzas.CuentaIdAsync(api, "efectivo");
        var banco = await AyudasFinanzas.CuentaIdAsync(api, "banco");

        await Task.WhenAll(Enumerable.Range(0, 30).Select(i =>
            CreadoAsync(i % 2 == 0 ? TransferirAsync(admin, efectivo, banco, 10m) : TransferirAsync(admin, banco, efectivo, 10m))));

        Assert.Equal((0m, 0m), (await SaldoAsync(admin), await SaldoAsync(admin, "banco")));
        var actual = await AyudasFinanzas.EfectivoAsync(admin);
        Assert.Equal((150m, 150m, 30), (actual.Entro, actual.Salio, actual.CantidadDeMovimientos));
    }
}
