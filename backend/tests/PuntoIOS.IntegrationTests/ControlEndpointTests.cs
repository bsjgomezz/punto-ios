using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Control;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>S30c: control del taller (tablero, consumos, historial de stock). Solo lectura, permiso control.ver.</summary>
public class ControlEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/control";

    [Fact]
    public async Task Requiere_autenticacion_y_permiso_control_ver()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var anonimo = api.Cliente();
        var sinPermiso = api.Cliente(await api.RegistrarUsuarioAsync("sincontrol@local.test", RolesDeSistema.RecepcionVentasId));

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"{Ruta}/tablero")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sinPermiso.GetAsync($"{Ruta}/tablero")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sinPermiso.GetAsync($"{Ruta}/consumos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sinPermiso.GetAsync($"{Ruta}/movimientos")).StatusCode);
    }

    [Fact]
    public async Task Movimientos_filtra_accesorios_segun_permiso_y_consumos_lista()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador(); // tiene accesorios.ver
        var soloControl = api.Cliente(await TokenConPermisoAsync(api, "controlsolo@local.test", Permisos.ControlVer));

        await EnLaBaseAsync(api, async db =>
        {
            var local = await db.Locales.Select(l => l.Id).FirstAsync();
            var adminId = await db.Usuarios.Where(u => u.Email == TestApi.EmailAdministrador).Select(u => u.Id).FirstAsync();
            var ahora = DateTimeOffset.UtcNow;

            var repuesto = Producto.Registrar(local, new DatosDeProducto(TiposDeAccesorio.Repuesto, "Pantalla iPhone 13", null, null, []), adminId, ahora);
            var varianteRep = VarianteDeProducto.Crear(local, repuesto.Id, "OLED", "REP-CTRL-1", 100m, 50m, 1, ahora);
            db.Productos.Add(repuesto);
            db.VariantesProducto.Add(varianteRep);
            var ingresoRep = varianteRep.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 10, null, null, adminId, ahora);
            db.MovimientosStock.Add(ingresoRep.Movimiento);
            var consumo = varianteRep.RegistrarMovimiento(TiposDeMovimientoDeStock.ConsumoReparacion, 1, "Orden 999", 50m, adminId, ahora);
            db.MovimientosStock.Add(consumo.Movimiento);

            var accesorio = Producto.Registrar(local, new DatosDeProducto(TiposDeAccesorio.Funda, "Funda", null, null, []), adminId, ahora);
            var varianteAcc = VarianteDeProducto.Crear(local, accesorio.Id, "Negra", "ACC-CTRL-1", 10m, 5m, 1, ahora);
            db.Productos.Add(accesorio);
            db.VariantesProducto.Add(varianteAcc);
            var ingresoAcc = varianteAcc.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 10, null, null, adminId, ahora);
            db.MovimientosStock.Add(ingresoAcc.Movimiento);

            await db.SaveChangesAsync();
            return 0;
        });

        var resMovAdmin = await admin.GetFromJsonAsync<PagedResult<MovimientoStockControlDto>>($"{Ruta}/movimientos?pageSize=50");
        var resMovSoloControl = await soloControl.GetFromJsonAsync<PagedResult<MovimientoStockControlDto>>($"{Ruta}/movimientos?pageSize=50");
        Assert.NotNull(resMovAdmin);
        Assert.NotNull(resMovSoloControl);
        Assert.Contains(resMovAdmin.Items, m => m.TipoProducto == "funda");
        Assert.DoesNotContain(resMovSoloControl.Items, m => m.TipoProducto == "funda");
        Assert.All(resMovSoloControl.Items, m => Assert.Equal("repuesto", m.TipoProducto));
        Assert.True(resMovAdmin.TotalCount > resMovSoloControl.TotalCount);

        var resConsumos = await admin.GetFromJsonAsync<PagedResult<ConsumoRepuestoDto>>($"{Ruta}/consumos?pageSize=50");
        Assert.NotNull(resConsumos);
        Assert.Contains(resConsumos.Items, c => c.NumeroOrden == 999 && c.ProductoNombre == "Pantalla iPhone 13");
    }

    [Fact]
    public async Task Tablero_responde_ok_con_permiso()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var respuesta = await admin.GetAsync($"{Ruta}/tablero");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var tablero = await respuesta.Content.ReadFromJsonAsync<TableroControlDto>();
        Assert.NotNull(tablero);
        Assert.NotNull(tablero.Tecnicos);
    }

    private static async Task<string> TokenConPermisoAsync(TestApi api, string email, params string[] permisos)
    {
        var rolId = await EnLaBaseAsync(api, async db =>
        {
            var localId = await db.Locales.Select(l => l.Id).FirstAsync();
            var rol = new Rol(Guid.CreateVersion7(), $"Rol {Guid.NewGuid():N}"[..20], "", false);
            rol.ReemplazarPermisos(permisos);
            db.Roles.Add(rol);
            await db.SaveChangesAsync();
            return rol.Id;
        });
        return await api.RegistrarUsuarioAsync(email, rolId);
    }

    private static async Task<T> EnLaBaseAsync<T>(TestApi api, Func<PuntoIosDbContext, Task<T>> accion)
    {
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        return await accion(db);
    }
}
