using System.Net;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using PuntoIOS.Api.Authentication;
using PuntoIOS.Api.Canjes;
using PuntoIOS.Api.CatalogoPublico;
using PuntoIOS.Api.Configuration;
using PuntoIOS.Api.Extensions;
using PuntoIOS.Api.Health;
using PuntoIOS.Api.MiCuenta;
using PuntoIOS.Api.Celulares;
using PuntoIOS.Api.Pedidos;
using PuntoIOS.Api.PedidosWeb;
using PuntoIOS.Api.Sesion;
using PuntoIOS.Infrastructure;
using PuntoIOS.Api.Plazos;
using PuntoIOS.Infrastructure.Persistence;

DotEnv.LoadForDevelopment();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();

var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()));

// Autenticación: Firebase ID Token (JWT). Las claves públicas se descargan de Google.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

// Se configura de forma diferida para leer Firebase:ProjectId de la configuración final.
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IConfiguration>((options, configuration) =>
    {
        var projectId = configuration["Firebase:ProjectId"];
        options.MapInboundClaims = false; // se conservan los nombres originales: sub, email, name...
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = UsuarioLocalClaims.AsociarAsync,
            OnAuthenticationFailed = context =>
            {
                // Se registra el motivo (sin el token) para poder diagnosticar un 401.
                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("PuntoIOS.Autenticacion")
                    .LogWarning(
                        "Autenticación rechazada ({Tipo}): {Motivo}",
                        context.Exception.GetType().Name,
                        context.Exception.Message);
                return Task.CompletedTask;
            },
        };

        if (string.IsNullOrWhiteSpace(projectId))
        {
            return; // sin proyecto configurado ningún token es válido (siempre 401)
        }

        var issuer = $"https://securetoken.google.com/{projectId}";
        options.Authority = issuer;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = projectId,
            ValidateLifetime = true,
            RequireSignedTokens = true,
        };
    });

builder.Services.AddPoliticasDeAutorizacion();
builder.Services.AddInfrastructure(
    sp => sp.GetRequiredService<IConfiguration>().GetConnectionString("Default"),
    sp => sp.GetRequiredService<IConfiguration>()["Archivos:Carpeta"]);
builder.Services.AddCasosDeUso();
builder.Services.AddOptions<PlazosDeRetiroOptions>().BindConfiguration(PlazosDeRetiroOptions.Seccion);
builder.Services.AddHostedService<VigilanteDePlazosDeRetiro>();
builder.Services.AddLimitesDelCatalogoPublico();
builder.Services.AddLimitesDeSesion();
builder.Services.AddLimitesDePedidosWeb();
builder.Services.AddLimitesDeMiCuenta();
builder.Services.AddPedidosDeLaTienda();
builder.Services.AddPlanCanje();
builder.Services.AddReservasDeCelulares();

builder.Services.AddHealthChecks()
    .AddCheck<PostgresReadyCheck>("postgres", tags: ["ready"]);

var app = builder.Build();

if (string.IsNullOrWhiteSpace(app.Configuration["Firebase:ProjectId"]))
{
    app.Logger.LogWarning("Falta Firebase:ProjectId: todas las solicitudes autenticadas serán rechazadas.");
}

// Aplica migraciones y crea el administrador inicial (Seed:AdminEmail). Se activa por configuración.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<InicializadorBaseDeDatos>()
        .EjecutarAsync(app.Configuration["Seed:AdminEmail"]);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Detrás de un proxy inverso (nginx, Caddy...): toma la IP real del cliente de X-Forwarded-For. Apagado por defecto
// para que nadie pueda falsear su IP mandando ese encabezado (el portal limita y bloquea por IP). Solo se confía en
// proxies de loopback y en los que se listen en Proxy:ProxiesConfiables (IPs separadas por coma). Va antes de
// CORS y de la autenticación para que todo lo que sigue vea la IP y el esquema reales.
if (app.Configuration.GetValue<bool>("Proxy:ConfiarEnEncabezadosReenviados"))
{
    var reenviados = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    };
    var proxies = (app.Configuration["Proxy:ProxiesConfiables"] ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    foreach (var proxy in proxies)
    {
        if (IPAddress.TryParse(proxy, out var direccion))
        {
            reenviados.KnownProxies.Add(direccion);
        }
        else
        {
            app.Logger.LogWarning("Proxy:ProxiesConfiables tiene una IP inválida que se ignora: {Proxy}", proxy);
        }
    }

    app.UseForwardedHeaders(reenviados);
}

if (app.Configuration.GetValue<bool>("Https:Redirect"))
{
    app.UseHttpsRedirection();
}

app.UseCors();

// Límites por IP de los endpoints que los piden (catálogo público). Después de CORS, así un 429 también lleva sus
// encabezados y el navegador puede leerlo.
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// /health: el proceso está vivo (no consulta dependencias).
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });

// /health/ready: además verifica PostgreSQL.
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
});

app.MapControllers();

app.Run();

// Necesario para las pruebas de integración (WebApplicationFactory<Program>).
public partial class Program;
