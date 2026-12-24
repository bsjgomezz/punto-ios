using System.Net;
using System.Net.Http.Json;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Application.Features.Reparaciones.AjustesDelPresupuesto;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Quién escribe la mano de obra (<c>presupuestos.mano_de_obra</c>), contra PostgreSQL real: con el permiso, libre aunque los montos
/// estén regulados; sin él, la base o la que ya estaba. El Administrador lo prende y lo apaga por rol, y vale enseguida.
/// </summary>
public class ManoDeObraEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasOrdenes.Ruta;
    private const string Ajustes = $"{Ruta}/presupuesto/ajustes";
    private const decimal Base = 25_000m;

    /// <summary>El administrador, un técnico y una orden en diagnóstico, con la mano de obra base en $ 25.000.</summary>
    private async Task<(TestApi Api, HttpClient Admin, HttpClient Tecnico, Guid OrdenId)> PrepararAsync(bool regulado, bool conPermiso)
    {
        var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        await OkAsync(await admin.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(2m, Base, regulado)));
        if (!conPermiso)
        {
            await PermisoDelTecnicoAsync(admin, false);
        }

        var orden = await AyudasOrdenes.OrdenAsync(admin);
        await AyudasOrdenes.LlevarAsync(admin, orden.Id, "diagnosticando");
        return (api, admin, tecnico, orden.Id);
    }

    /// <summary>Lo mismo que hace la casilla de "Quién puede cambiar la mano de obra": cambia ese permiso y conserva los demás.</summary>
    private static async Task PermisoDelTecnicoAsync(HttpClient admin, bool puede)
    {
        var rol = (await admin.GetFromJsonAsync<List<RolDto>>("/api/v1/roles"))!.Single(r => r.Id == RolesDeSistema.TecnicoId);
        var otros = rol.Permisos.Where(p => p != Permisos.PresupuestosManoDeObra).ToList();
        await OkAsync(await admin.PutAsJsonAsync($"/api/v1/roles/{rol.Id}", new ActualizarRolRequest(
            rol.Nombre, rol.Descripcion, puede ? [.. otros, Permisos.PresupuestosManoDeObra] : otros, rol.Version)));
    }

    private static async Task OkAsync(HttpResponseMessage respuesta) => Assert.True(
        respuesta.StatusCode == HttpStatusCode.OK, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");

    private static Task<HttpResponseMessage> PresupuestarAsync(HttpClient quien, Guid ordenId, params decimal[] manosDeObra) =>
        quien.PostAsJsonAsync(
            $"{Ruta}/{ordenId}/presupuestos",
            new CrearVersionPresupuestoRequest([.. manosDeObra.Select(m => new ItemPresupuestoRequest(null, "mano_obra", m))]));

    private static async Task<decimal[]> MontosAsync(HttpResponseMessage respuesta) =>
        [.. (await AyudasOrdenes.OrdenDeAsync(respuesta)).PresupuestoVigente!.Items.Select(i => i.Monto)];

    private static async Task AssertReguladaAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("monto_regulado", await AyudasOrdenes.CodigoAsync(respuesta));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Con_el_permiso_el_tecnico_la_escribe_libre_aunque_los_montos_esten_regulados(bool regulado)
    {
        var (api, _, tecnico, ordenId) = await PrepararAsync(regulado, conPermiso: true);
        using var _1 = api;

        Assert.True((await tecnico.GetFromJsonAsync<AjustesDePresupuestoDto>(Ajustes))!.PuedeCambiarManoDeObra);
        Assert.Equal([41_500.50m], await MontosAsync(await PresupuestarAsync(tecnico, ordenId, 41_500.50m)));
        Assert.Equal([9_000m, 1_000m], await MontosAsync(await PresupuestarAsync(tecnico, ordenId, 9_000m, 1_000m)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sin_el_permiso_vale_la_base_o_la_que_ya_tenia_la_version_vigente(bool regulado)
    {
        var (api, admin, tecnico, ordenId) = await PrepararAsync(regulado, conPermiso: false);
        using var _ = api;

        Assert.False((await tecnico.GetFromJsonAsync<AjustesDePresupuestoDto>(Ajustes))!.PuedeCambiarManoDeObra);
        await AssertReguladaAsync(await PresupuestarAsync(tecnico, ordenId, 40_000m));
        await AssertReguladaAsync(await PresupuestarAsync(tecnico, ordenId, Base, Base));
        Assert.Equal([Base], await MontosAsync(await PresupuestarAsync(tecnico, ordenId, 0m)));
        Assert.Equal([Base], await MontosAsync(await PresupuestarAsync(tecnico, ordenId, Base)));

        // Alguien que puede la cambia: el técnico la conserva o vuelve a la base, y no la usa dos veces.
        Assert.Equal([40_000m], await MontosAsync(await PresupuestarAsync(admin, ordenId, 40_000m)));
        await AssertReguladaAsync(await PresupuestarAsync(tecnico, ordenId, 40_000m, 40_000m));
        await AssertReguladaAsync(await PresupuestarAsync(tecnico, ordenId, 40_000m, Base));
        Assert.Equal([40_000m], await MontosAsync(await PresupuestarAsync(tecnico, ordenId, 40_000m)));
        Assert.Equal([Base], await MontosAsync(await PresupuestarAsync(tecnico, ordenId, 0m)));

        // Ya no es la vigente.
        await AssertReguladaAsync(await PresupuestarAsync(tecnico, ordenId, 40_000m));
    }

    [Fact]
    public async Task El_administrador_lo_apaga_y_lo_prende_y_vale_en_el_acto_con_la_misma_sesion()
    {
        var (api, admin, tecnico, ordenId) = await PrepararAsync(regulado: true, conPermiso: true);
        using var _ = api;
        await OkAsync(await PresupuestarAsync(tecnico, ordenId, 30_000m));

        await PermisoDelTecnicoAsync(admin, false);
        await AssertReguladaAsync(await PresupuestarAsync(tecnico, ordenId, 31_000m));

        await PermisoDelTecnicoAsync(admin, true);
        await OkAsync(await PresupuestarAsync(tecnico, ordenId, 31_000m));
    }

    [Fact]
    public async Task La_base_la_cambia_quien_puede_los_ajustes_y_la_mano_de_obra_y_reenviar_la_misma_no_es_cambiarla()
    {
        var (api, admin, tecnico, _) = await PrepararAsync(regulado: false, conPermiso: false);
        using var _1 = api;

        var otra = await tecnico.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(null, 1_000m));
        Assert.Equal(HttpStatusCode.Forbidden, otra.StatusCode);
        Assert.Equal("sin_permiso_mano_de_obra", await AyudasOrdenes.CodigoAsync(otra));
        await OkAsync(await tecnico.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(null, Base)));

        await PermisoDelTecnicoAsync(admin, true);
        await OkAsync(await tecnico.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(null, 27_000m)));

        // Con los montos regulados, los ajustes siguen siendo de quien puede bloquear.
        await OkAsync(await admin.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(null, 28_000m, true)));
        var regulado = await tecnico.PutAsJsonAsync(Ajustes, new AjustesDePresupuestoRequest(null, 1_000m));
        Assert.Equal(HttpStatusCode.Conflict, regulado.StatusCode);
        Assert.Equal(28_000m, (await tecnico.GetFromJsonAsync<AjustesDePresupuestoDto>(Ajustes))!.ManoDeObraBase);
    }
}
