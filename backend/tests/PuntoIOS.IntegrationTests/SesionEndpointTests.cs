using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Application.Features.Identidad.ObtenerSesion;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>S23.6: toda cuenta con token válido tiene sesión; las cuentas de cliente nunca reciben 403.</summary>
public class SesionEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Ruta = "/api/v1/sesion";

    private static async Task<string?> CodigoAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    [Fact]
    public async Task Sin_token_y_con_token_invalido_responde_401()
    {
        using var api = await TestApi.CrearAsync(postgres);

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente("token-basura").GetAsync(Ruta)).StatusCode);
    }

    [Fact]
    public async Task Personal_activo_recibe_tipo_personal_con_rol_y_permisos()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var token = await api.RegistrarUsuarioAsync("tecnico@x.com", RolesDeSistema.TecnicoId);

        var sesion = await SesionDtoPruebas.LeerAsync(api.Cliente(token).GetAsync(Ruta));

        Assert.IsType<SesionDto.Personal>(sesion);
        var personal = (SesionDto.Personal)sesion!;
        Assert.Equal("personal", personal.Tipo);
        Assert.Equal("tecnico@x.com", personal.Nombre);
        Assert.Equal(RolesDeSistema.Tecnico, personal.Rol);
        Assert.Contains(Permisos.ReparacionesVer, personal.Permisos);
    }

    [Fact]
    public async Task Cuenta_nueva_recibe_tipo_cliente_y_queda_guardada()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var token = TestApi.CrearToken("uid-cliente", "Cliente@X.com", emailVerificado: false);

        var respuesta = await api.Cliente(token).GetAsync(Ruta);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cliente = Assert.IsType<SesionDto.Cliente>(await SesionDtoPruebas.LeerAsync(respuesta));
        Assert.Equal("cliente@x.com", cliente.Email);
        Assert.Equal("Usuario de prueba", cliente.Nombre);
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var cuenta = Assert.Single(await db.CuentasCliente.ToListAsync());
        Assert.Equal("uid-cliente", cuenta.FirebaseUid);
        Assert.False(cuenta.EmailVerificado);
    }

    [Fact]
    public async Task Cuenta_sin_email_recibe_tipo_cliente_y_no_se_confunde_con_el_personal()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var token = TestApi.CrearToken("uid-sin-email", string.Empty, emailVerificado: false);

        var sesion = await SesionDtoPruebas.LeerAsync(api.Cliente(token).GetAsync(Ruta));

        var cliente = Assert.IsType<SesionDto.Cliente>(sesion);
        Assert.Equal(string.Empty, cliente.Email);
    }

    [Fact]
    public async Task Personal_desactivado_y_otro_uid_con_su_email_reciben_tipo_cliente()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var tokenPersonal = await api.RegistrarUsuarioAsync("personal@x.com", RolesDeSistema.TecnicoId, activo: false);

        var desactivado = await SesionDtoPruebas.LeerAsync(api.Cliente(tokenPersonal).GetAsync(Ruta));
        Assert.IsType<SesionDto.Cliente>(desactivado);

        var otroUid = await SesionDtoPruebas.LeerAsync(
            api.Cliente(TestApi.CrearToken("uid-otro", "personal@x.com")).GetAsync(Ruta));
        Assert.IsType<SesionDto.Cliente>(otroUid);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(tokenPersonal).GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Dos_solicitudes_en_paralelo_dejan_una_sola_cuenta()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var token = TestApi.CrearToken("uid-paralelo", "paralelo@x.com");

        var respuestas = await Task.WhenAll(
            api.Cliente(token).GetAsync(Ruta),
            api.Cliente(token).GetAsync(Ruta),
            api.Cliente(token).GetAsync(Ruta));

        foreach (var respuesta in respuestas)
        {
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.IsType<SesionDto.Cliente>(await SesionDtoPruebas.LeerAsync(respuesta));
        }
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        Assert.Equal("paralelo@x.com", Assert.Single(await db.CuentasCliente.ToListAsync()).Email);
    }

    [Fact]
    public async Task Superar_el_cupo_de_la_seccion_responde_429_con_retry_after()
    {
        using var api = await TestApi.CrearAsync(postgres, new Dictionary<string, string?>
        {
            ["Sesion:ConsultasPorMinutoPorIp"] = "2",
        });
        var token = TestApi.CrearToken("uid-limite", "limite@x.com");
        var cliente = api.Cliente(token);

        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(Ruta)).StatusCode);
        var tercera = await cliente.GetAsync(Ruta);

        Assert.Equal(HttpStatusCode.TooManyRequests, tercera.StatusCode);
        Assert.Equal("demasiadas_consultas", await CodigoAsync(tercera));
        Assert.True(tercera.Headers.RetryAfter?.Delta > TimeSpan.Zero);
    }
}
