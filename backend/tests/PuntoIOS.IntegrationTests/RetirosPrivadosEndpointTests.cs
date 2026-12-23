using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Gastos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Domain.Identidad;
using static PuntoIOS.IntegrationTests.AyudasFinanzas;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Los retiros personales son del dueño: a quien no tiene finanzas.retiros no le llega el monto, la nota ni el concepto de
/// ninguno en ninguna respuesta; y lo que tiene que haber en el cajón sigue siendo lo correcto.
/// </summary>
public class RetirosPrivadosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const decimal Monto = 77_351.27m;
    private const string Nota = "Vacaciones en la costa";
    private static readonly string Hoy = RangoDelReporte.DiaDe(DateTimeOffset.UtcNow).ToString("yyyy-MM-dd");

    [Fact]
    public async Task Ninguna_respuesta_le_muestra_un_retiro_a_quien_no_puede_verlos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var efectivo = await CuentaIdAsync(api, "efectivo");
        await ContarAsync(admin, 500_000m, 0m);
        await admin.PostAsJsonAsync($"{Ruta}/gastos", new RegistrarGastoRequest(null, efectivo, "Insumos", 1_000m, "Cinta"));

        // Uno vigente y uno anulado (que además es un ingreso con el motivo).
        await RetirarAsync(admin, efectivo);
        var anulado = await RetirarAsync(admin, efectivo);
        Assert.Equal(
            HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"{Ruta}/retiros/{anulado}/anular", new AnularEgresoManualRequest($"{Nota} no"))).StatusCode);

        const decimal Queda = 500_000m - 1_000m - Monto;
        var rango = $"desde={Hoy}&hasta={Hoy}";
        foreach (var (quien, http, veFinanzas) in new[] { ("recepción", recepcion, false), ("gestión", gestion, true) })
        {
            foreach (var ruta in new[]
            {
                "/efectivo", "/efectivo/conteos", "/cuentas", "/movimientos", "/movimientos?origen=retiro", $"/movimientos?{rango}",
                $"/movimientos?cuentaId={efectivo}&sortBy=monto", $"/movimientos/exportar?{rango}",
                $"/movimientos/exportar?{rango}&cuentaId={efectivo}", $"/resumen?{rango}", "/gastos", "/retiros",
                $"/ventas?{rango}", $"/ventas/dia?fecha={Hoy}",
            }.Select(r => Ruta + r).Concat(["/api/v1/notificaciones", "/api/v1/panel/pendientes"]))
            {
                var respuesta = await http.GetAsync(ruta);
                var texto = Encoding.UTF8.GetString(await respuesta.Content.ReadAsByteArrayAsync());
                foreach (var dato in new[] { "77351", "154702", "Vacaciones", "Retiro por gasto personal", "\"retiro\"", ";Retiro;" })
                {
                    Assert.False(texto.Contains(dato, StringComparison.Ordinal), $"{quien} ve \"{dato}\" en {ruta}: {texto}");
                }

                Assert.False(respuesta.StatusCode == HttpStatusCode.NotFound, ruta);
            }

            // Lo del cajón es lo verdadero, y se puede contar contra eso.
            var cajon = await http.GetFromJsonAsync<Application.Features.Finanzas.Efectivo.EfectivoDto>($"{Ruta}/efectivo");
            Assert.Equal((Queda, 0m, 1_000m), (cajon!.TieneQueHaber, cajon.Entro, cajon.Salio));
            Assert.Equal((1, true), (cajon.CantidadDeMovimientos, cajon.HayMovimientosOcultos));
            Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"{Ruta}/retiros")).StatusCode);
            if (!veFinanzas)
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"{Ruta}/movimientos")).StatusCode);
                continue;
            }

            var movimientos = (await http.GetFromJsonAsync<PaginaDeMovimientosDto>($"{Ruta}/movimientos"))!;
            Assert.Equal((2, 2, 1, true), (movimientos.TotalCount, movimientos.Items.Count, movimientos.TotalPages, movimientos.HayMovimientosOcultos));
            var soloRetiros = (await http.GetFromJsonAsync<PaginaDeMovimientosDto>($"{Ruta}/movimientos?origen=retiro"))!;
            Assert.Equal((0, true), (soloRetiros.TotalCount, soloRetiros.HayMovimientosOcultos));
            Assert.False((await http.GetFromJsonAsync<PaginaDeMovimientosDto>($"{Ruta}/movimientos?origen=gasto"))!.HayMovimientosOcultos);
            Assert.False((await http.GetFromJsonAsync<PaginaDeMovimientosDto>($"{Ruta}/movimientos?hasta=2020-01-01"))!.HayMovimientosOcultos);

            var resumen = await http.GetFromJsonAsync<JsonElement>($"{Ruta}/resumen?{rango}");
            Assert.Equal(JsonValueKind.Null, resumen.GetProperty("retiros").ValueKind);
            Assert.True(resumen.GetProperty("hayMovimientosOcultos").GetBoolean());
            Assert.Equal(-1_000m, resumen.GetProperty("gananciaNeta").GetDecimal());
            var cuenta = resumen.GetProperty("cuentas").EnumerateArray().Single(c => c.GetProperty("codigo").GetString() == "efectivo");
            Assert.Equal((1_000m, Queda), (cuenta.GetProperty("egresos").GetDecimal(), cuenta.GetProperty("saldoActual").GetDecimal()));

            var planilla = Encoding.UTF8.GetString(await http.GetByteArrayAsync($"{Ruta}/movimientos/exportar?{rango}"));
            Assert.Equal($";;;;;{MovimientosOcultos.Aviso};;", planilla.TrimEnd().Split("\r\n")[^1]);
        }

        // Quien puede, ve todo y nada le avisa que falte algo.
        var completo = (await admin.GetFromJsonAsync<ResumenFinancieroDto>($"{Ruta}/resumen?{rango}"))!;
        Assert.Equal(((decimal?)Monto, false), (completo.Retiros, completo.HayMovimientosOcultos));
        var todos = (await admin.GetFromJsonAsync<PaginaDeMovimientosDto>($"{Ruta}/movimientos"))!;
        Assert.Equal((5, false), (todos.TotalCount, todos.HayMovimientosOcultos));
        Assert.DoesNotContain(MovimientosOcultos.Aviso, await admin.GetStringAsync($"{Ruta}/movimientos/exportar?{rango}"), StringComparison.Ordinal);

        // Recepción cuenta bien aunque no sepa por qué hay menos.
        await ContarAsync(recepcion, Queda, Queda);

        // Ni la auditoría ni la campanita guardan nada de los retiros.
        var auditoria = await AyudasCompras.EnLaBaseAsync(api, db => db.Auditoria.AsNoTracking().ToListAsync());
        Assert.DoesNotContain(auditoria, a => JsonSerializer.Serialize(a.Cambios).Contains("Vacaciones", StringComparison.Ordinal)
            || a.Cambios.Any(c => c.Nuevo?.Contains("77351", StringComparison.Ordinal) == true));
        Assert.False(await AyudasCompras.EnLaBaseAsync(api, db => db.Notificaciones.AnyAsync(n => n.Texto.Contains("Vacaciones"))));
    }

    private static async Task<Guid> RetirarAsync(HttpClient admin, Guid cuenta)
    {
        var retiro = await admin.PostAsJsonAsync($"{Ruta}/retiros", new RegistrarRetiroRequest(null, cuenta, Monto, Nota));
        Assert.Equal(HttpStatusCode.Created, retiro.StatusCode);
        return (await retiro.Content.ReadFromJsonAsync<EgresoManualDto>())!.Id;
    }
}
