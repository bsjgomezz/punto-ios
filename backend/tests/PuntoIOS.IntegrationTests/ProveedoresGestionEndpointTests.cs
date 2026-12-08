using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Proveedores;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>S29b: gestión de proveedores (teléfono, nota, edición, baja y alta lógicas, listado y permisos).</summary>
public class ProveedoresGestionEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = AyudasCompras.RutaProveedores;

    [Fact]
    public async Task Alta_edicion_baja_y_alta_con_listado_y_busqueda()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var alta = await admin.PostAsJsonAsync(Ruta, new CrearProveedorRequest("  Repuestos   Ñandú ", " 342 555-1234 ", "Entrega martes"));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var nandu = (await alta.Content.ReadFromJsonAsync<ProveedorDto>())!;
        Assert.Equal(new ProveedorDto(nandu.Id, "Repuestos Ñandú", "342 555-1234", "Entrega martes", true), nandu);
        var guemes = await AyudasCompras.ProveedorAsync(admin, "Celulares Güemes");
        Assert.Equal("telefono_invalido", await AyudasCompras.CodigoAsync(
            await admin.PostAsJsonAsync(Ruta, new CrearProveedorRequest("Otro", new string('1', 31)))));
        Assert.Equal("nota_invalida", await AyudasCompras.CodigoAsync(
            await admin.PostAsJsonAsync(Ruta, new CrearProveedorRequest("Otro", null, new string('n', 501)))));

        // Edición: reemplazo total; el nombre sigue siendo único sin importar cómo se escriba.
        var editado = await admin.PutAsJsonAsync($"{Ruta}/{nandu.Id}", new ActualizarProveedorRequest("Repuestos Ñandú SRL", null, "Paga a 30 días"));
        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);
        Assert.Equal(
            new ProveedorDto(nandu.Id, "Repuestos Ñandú SRL", null, "Paga a 30 días", true),
            await editado.Content.ReadFromJsonAsync<ProveedorDto>());
        var choca = await admin.PutAsJsonAsync($"{Ruta}/{nandu.Id}", new ActualizarProveedorRequest("CELULARES guemes"));
        Assert.Equal(HttpStatusCode.Conflict, choca.StatusCode);
        var problema = await choca.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("proveedor_existente", problema.GetProperty("codigo").GetString());
        Assert.Equal(guemes, problema.GetProperty("proveedor").GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Ruta}/{nandu.Id}", new ActualizarProveedorRequest(" "))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{Ruta}/{Guid.NewGuid()}", new ActualizarProveedorRequest("X"))).StatusCode);

        // Baja lógica: sale de la búsqueda del presupuesto y del listado (salvo que se pidan los inactivos).
        var baja = await admin.PostAsync($"{Ruta}/{nandu.Id}/baja", null);
        Assert.Equal(HttpStatusCode.OK, baja.StatusCode);
        Assert.False((await baja.Content.ReadFromJsonAsync<ProveedorDto>())!.Activo);
        Assert.Equal("proveedor_ya_inactivo", await AyudasCompras.CodigoAsync(await admin.PostAsync($"{Ruta}/{nandu.Id}/baja", null)));
        Assert.Equal(["Celulares Güemes"], (await admin.GetFromJsonAsync<List<ProveedorDto>>(Ruta))!.Select(p => p.Nombre));
        Assert.Empty((await admin.GetFromJsonAsync<List<ProveedorDto>>($"{Ruta}?buscar=nandu"))!);
        Assert.Equal(["Celulares Güemes"], (await admin.GetFromJsonAsync<PagedResult<ProveedorDto>>($"{Ruta}/listado"))!.Items.Select(p => p.Nombre));
        var conInactivos = await admin.GetFromJsonAsync<PagedResult<ProveedorDto>>($"{Ruta}/listado?incluirInactivos=true");
        Assert.Equal(["Celulares Güemes", "Repuestos Ñandú SRL"], conInactivos!.Items.Select(p => p.Nombre));
        Assert.Equal(2, conInactivos.TotalCount);
        Assert.Equal(["Repuestos Ñandú SRL"], (await admin.GetFromJsonAsync<PagedResult<ProveedorDto>>(
            $"{Ruta}/listado?incluirInactivos=true&buscar=NANDU&page=1&pageSize=1"))!.Items.Select(p => p.Nombre));
        Assert.False((await admin.GetFromJsonAsync<ProveedorDto>($"{Ruta}/{nandu.Id}"))!.Activo);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Ruta}/{Guid.NewGuid()}")).StatusCode);

        // Un alta con el nombre de uno dado de baja choca con él (no se duplica: se lo vuelve a dar de alta).
        var duplicado = await admin.PostAsJsonAsync(Ruta, new CrearProveedorRequest("repuestos nandu srl"));
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);
        var alta2 = await admin.PostAsync($"{Ruta}/{nandu.Id}/alta", null);
        Assert.Equal(HttpStatusCode.OK, alta2.StatusCode);
        Assert.Equal("proveedor_ya_activo", await AyudasCompras.CodigoAsync(await admin.PostAsync($"{Ruta}/{nandu.Id}/alta", null)));
        Assert.Equal(2, (await admin.GetFromJsonAsync<List<ProveedorDto>>(Ruta))!.Count);

        var acciones = await AyudasCompras.EnLaBaseAsync(api, db => db.Auditoria.AsNoTracking()
            .Where(r => r.Entidad == EntidadesAuditadas.Proveedor && r.EntidadId == nandu.Id)
            .OrderBy(r => r.Fecha).Select(r => r.Accion).ToListAsync());
        Assert.Equal(
            [AccionesAuditadas.Creado, AccionesAuditadas.Editado, AccionesAuditadas.DadoDeBaja, AccionesAuditadas.DadoDeAlta],
            acciones);
    }

    [Fact]
    public async Task El_alta_rapida_sigue_con_presupuestos_y_la_gestion_pide_compras()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId));
        var soloVer = await AyudasCompras.UsuarioConPermisosAsync(api, "ver@x.com", Permisos.ComprasVer);
        var comprador = await AyudasCompras.UsuarioConPermisosAsync(api, "compras@x.com", Permisos.ComprasVer, Permisos.ComprasGestionar);
        var id = await AyudasCompras.ProveedorAsync(admin);

        // Técnico (presupuestos.gestionar): busca y da de alta desde el presupuesto, nada más.
        Assert.Equal(HttpStatusCode.OK, (await tecnico.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await tecnico.PostAsJsonAsync(Ruta, new CrearProveedorRequest("Desde el presupuesto"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync($"{Ruta}/listado")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync($"{Ruta}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.PutAsJsonAsync($"{Ruta}/{id}", new ActualizarProveedorRequest("X"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.PostAsync($"{Ruta}/{id}/baja", null)).StatusCode);

        // compras.ver: lista y ve; no escribe.
        Assert.Equal(HttpStatusCode.OK, (await soloVer.GetAsync($"{Ruta}/listado")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await soloVer.GetAsync($"{Ruta}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await soloVer.PostAsJsonAsync(Ruta, new CrearProveedorRequest("No"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await soloVer.PostAsync($"{Ruta}/{id}/baja", null)).StatusCode);

        // compras.gestionar: alta, edición, baja y alta.
        Assert.Equal(HttpStatusCode.Created, (await comprador.PostAsJsonAsync(Ruta, new CrearProveedorRequest("Nuevo", "111"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await comprador.PutAsJsonAsync($"{Ruta}/{id}", new ActualizarProveedorRequest("Renombrado"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await comprador.PostAsync($"{Ruta}/{id}/baja", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await comprador.PostAsync($"{Ruta}/{id}/alta", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comprador.GetAsync(Ruta)).StatusCode); // la búsqueda es del presupuesto
    }
}
