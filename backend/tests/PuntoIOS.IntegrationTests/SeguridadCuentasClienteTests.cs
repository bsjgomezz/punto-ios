using System.Net;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// Una cuenta de cliente puede consultar su sesión y el catálogo público, pero ningún endpoint del panel:
/// la política por permiso se evalúa en backend aunque el frontend se equivoque.
/// </summary>
public class SeguridadCuentasClienteTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Cliente_recibe_403_en_un_endpoint_de_cada_controlador_del_personal()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var token = TestApi.CrearToken("uid-cliente", "cliente@x.com");
        var cliente = api.Cliente(token);

        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/v1/sesion")).StatusCode);

        string[] rutas =
        [
            "/api/v1/clientes",
            "/api/v1/dispositivos/" + Guid.NewGuid(),
            "/api/v1/reparaciones",
            // Los presupuestos viven dentro del controlador de reparaciones (no hay controlador propio).
            $"/api/v1/reparaciones/{Guid.NewGuid()}/presupuestos",
            "/api/v1/celulares",
            "/api/v1/usuarios",
            "/api/v1/roles",
            "/api/v1/notificaciones",
        ];

        foreach (var ruta in rutas)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(ruta)).StatusCode);
        }
    }
}
