using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;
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
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Api.Sesion;
using PuntoIOS.Api.Testeos;
using PuntoIOS.Infrastructure;
using PuntoIOS.Api.Plazos;
using PuntoIOS.Infrastructure.Persistence;

DotEnv.LoadForDevelopment();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddTextosSinControles();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();

var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        // Sin esto el navegador no deja leer el nombre de los archivos que se descargan (la planilla de plata).
        .WithExposedHeaders(HeaderNames.ContentDisposition)));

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
builder.Services.AddClavesDeCifrado(builder.Configuration);
builder.Services.AddCasosDeUso();
builder.Services.AddOptions<PlazosDeRetiroOptions>().BindConfiguration(PlazosDeRetiroOptions.Seccion);
builder.Services.AddHostedService<VigilanteDePlazosDeRetiro>();
builder.Services.AddLimitesDelCatalogoPublico();
builder.Services.AddLimitesDeSesion();
builder.Services.AddLimitesDePedidosWeb();
builder.Services.AddLimitesDeMiCuenta();
builder.Services.AddPedidosDeLaTienda();
builder.Services.AddPlanCanje();
builder.Services.AddLimitesDeTesteos();
builder.Services.AddReservasDeCelulares();

builder.Services.AddHealthChecks()
    .AddCheck<PostgresReadyCheck>("postgres", tags: ["ready"]);

var app = builder.Build();

if (string.IsNullOrWhiteSpace(app.Configuration["Firebase:ProjectId"]))
{
    app.Logger.LogWarning("Falta Firebase:ProjectId: todas las solicitudes autenticadas serán rechazadas.");
}

app.AvisarSiLasClavesQuedanSinProteger();

// Aplica migraciones y crea el administrador inicial (Seed:AdminEmail). Se activa por configuración.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<InicializadorBaseDeDatos>()
        .EjecutarAsync(app.Configuration["Seed:AdminEmail"]);
}

// Lo primero: un error de cualquier paso que sigue responde sin mostrar el detalle.
app.UseErroresSinDetalle();

// El mapa de la API, solo si se pide (OpenApi:Habilitado). No depende del entorno: la PC del local corre en Development.
if (app.Configuration.GetValue<bool>("OpenApi:Habilitado"))
{
    app.MapOpenApi();
}

// La IP real detrás de un proxy inverso. Va antes de CORS y de la autenticación para que todo lo que sigue vea la IP y el
// esquema reales.
app.UseProxyDeConfianza();

if (app.Configuration.GetValue<bool>("Https:Redirect"))
{
    app.UseHttpsRedirection();
}

app.UseCors();

// Después de CORS, así el navegador también puede leer estos rechazos.
app.UseTopesDelCuerpo();
app.UseTextosSinControles();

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
