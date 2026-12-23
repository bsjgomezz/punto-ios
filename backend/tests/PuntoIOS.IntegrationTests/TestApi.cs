using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

/// <summary>
/// API de prueba: PostgreSQL real (migrado al arrancar, con administrador inicial) y Firebase simulado
/// firmando los tokens con una clave de prueba, para no depender de internet.
/// </summary>
public sealed class TestApi : IDisposable
{
    public const string ProjectId = "proyecto-test";
    public const string EmailAdministrador = "admin@puntoios.test";
    public const string UidAdministrador = "uid-admin";

    private static readonly SymmetricSecurityKey TestKey = new(RandomNumberGenerator.GetBytes(32));

    private readonly WebApplicationFactory<Program> _factory;

    private TestApi(WebApplicationFactory<Program> factory) => _factory = factory;

    /// <summary>Servicios de la API, para revisar directamente lo que quedó guardado en la base.</summary>
    public IServiceProvider Servicios => _factory.Services;

    /// <param name="postgres">Contenedor compartido; cada API trabaja en una base nueva.</param>
    /// <param name="configuracion">Valores extra (o que reemplazan a los de prueba), p. ej. los límites del portal.</param>
    /// <param name="entorno">Entorno de la API ("Development" es como arranca en la PC del local).</param>
    /// <param name="servicios">Reemplazos de servicios para una prueba puntual.</param>
    public static async Task<TestApi> CrearAsync(
        PostgresFixture postgres,
        IReadOnlyDictionary<string, string?>? configuracion = null,
        string entorno = "Testing",
        Action<IServiceCollection>? servicios = null)
    {
        var cadena = await postgres.CrearBaseDeDatosAsync();

        var valores = new Dictionary<string, string?>
        {
            ["Firebase:ProjectId"] = ProjectId,
            ["ConnectionStrings:Default"] = cadena,
            ["Database:MigrateOnStartup"] = "true",
            ["Seed:AdminEmail"] = EmailAdministrador,
            ["Archivos:Carpeta"] = Path.Combine(Path.GetTempPath(), "puntoios-tests", Guid.NewGuid().ToString("N")),
            // El vigilante de plazos corre al arrancar: en integración no debe generar avisos fuera de cada prueba.
            ["PlazosDeRetiro:Habilitado"] = "false",
            // Igual el vigilante de pedidos vencidos (S23.10): las pruebas llaman al caso de uso cuando lo necesitan.
            ["Pedidos:VigilanteHabilitado"] = "false",
            // Igual el de reservas de celulares vencidas (Fase 9).
            ["ReservasDeCelulares:VigilanteHabilitado"] = "false",
        };
        foreach (var (clave, valor) in configuracion ?? new Dictionary<string, string?>())
        {
            valores[clave] = valor;
        }

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(entorno);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(valores));
            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    options.ConfigurationManager =
                        new StaticConfigurationManager<OpenIdConnectConfiguration>(new OpenIdConnectConfiguration());
                    options.TokenValidationParameters.IssuerSigningKey = TestKey;
                });
                services.AddSingleton<IStartupFilter, IpDePrueba>();
                servicios?.Invoke(services);
            });
        });

        return new TestApi(factory);
    }

    public HttpClient Cliente(string? bearerToken = null)
    {
        var client = _factory.CreateClient();
        if (bearerToken is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        return client;
    }

    /// <summary>Cliente autenticado como el administrador inicial (ya vinculado a su uid de Firebase).</summary>
    public HttpClient ClienteAdministrador() => Cliente(CrearToken(UidAdministrador, EmailAdministrador));

    /// <summary>Registra un usuario directamente en la base y devuelve un token de Firebase válido para él.</summary>
    public async Task<string> RegistrarUsuarioAsync(string email, Guid rolId, bool activo = true)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var rol = await db.Roles.SingleAsync(r => r.Id == rolId);
        var usuario = Usuario.Registrar(email, email, rol, DateTimeOffset.UtcNow);
        if (!activo)
        {
            usuario.Desactivar();
        }

        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return CrearToken("uid-" + email, email);
    }

    public static string CrearToken(
        string uid,
        string email,
        bool emailVerificado = true,
        string project = ProjectId,
        SecurityKey? key = null,
        TimeSpan? vigencia = null,
        string nombre = "Usuario de prueba")
    {
        var now = DateTime.UtcNow;
        var expires = now.Add(vigencia ?? TimeSpan.FromHours(1));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = $"https://securetoken.google.com/{project}",
            Audience = project,
            NotBefore = expires < now ? expires.AddHours(-1) : now.AddMinutes(-1),
            Expires = expires,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = uid,
                ["email"] = email,
                ["email_verified"] = emailVerificado,
                ["name"] = nombre,
            },
            SigningCredentials = new SigningCredentials(key ?? TestKey, SecurityAlgorithms.HmacSha256),
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    /// <summary>Encabezado con la IP desde la que "llega" un pedido de prueba (el servidor de pruebas no tiene una).</summary>
    public const string EncabezadoIp = "X-Prueba-Ip";

    /// <summary>Pone la IP de <see cref="EncabezadoIp"/> como la de la conexión, antes de todo lo que hace la API.</summary>
    private sealed class IpDePrueba : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, seguir) =>
            {
                if (IPAddress.TryParse(http.Request.Headers[EncabezadoIp], out var ip))
                {
                    http.Connection.RemoteIpAddress = ip;
                }

                return seguir(http);
            });
            next(app);
        };
    }

    public static SymmetricSecurityKey OtraClave() => new(RandomNumberGenerator.GetBytes(32));

    public void Dispose() => _factory.Dispose();
}
