using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Operaciones;
using PuntoIOS.Infrastructure.Archivos;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.CatalogoPublico.Puertos;
using PuntoIOS.Application.Features.Canjes.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Comentarios.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.Puertos;
using PuntoIOS.Application.Features.Compras.Puertos;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Mostrador.Puertos;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.TiendaPublica.Puertos;
using PuntoIOS.Application.Features.Testeos.Puertos;
using PuntoIOS.Infrastructure.Pedidos;
using PuntoIOS.Infrastructure.Persistence;
using PuntoIOS.Infrastructure.Portal;

namespace PuntoIOS.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registra la persistencia (EF Core + PostgreSQL) y los adaptadores de los puertos de Application.</summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        Func<IServiceProvider, string?> connectionString,
        Func<IServiceProvider, string?>? carpetaArchivos = null)
    {
        // La cadena se lee de forma diferida (al crear el contexto) para respetar la configuración final,
        // incluida la que agregan las pruebas de integración.
        services.AddDbContext<PuntoIosDbContext>((sp, options) =>
        {
            // Sin cadena de conexión el contexto se crea igual; las consultas fallan y /health/ready lo informa.
            var cadena = connectionString(sp);
            options.UseNpgsql(string.IsNullOrWhiteSpace(cadena)
                ? "Host=localhost;Database=puntoios_sin_configurar"
                : cadena);
        });
        services.AddScoped<IUsuarioRepositorio, UsuarioRepositorio>();
        services.AddScoped<IRolRepositorio, RolRepositorio>();
        services.AddScoped<ICuentaClienteRepositorio, CuentaClienteRepositorio>();
        services.AddScoped<IClienteRepositorio, ClienteRepositorio>();
        services.AddScoped<IDispositivoRepositorio, DispositivoRepositorio>();
        services.AddScoped<IOrdenReparacionRepositorio, OrdenReparacionRepositorio>();
        services.AddScoped<IProveedorRepositorio, ProveedorRepositorio>();
        services.AddScoped<ICelularRepositorio, CelularRepositorio>();
        services.AddScoped<ICatalogoPublicoRepositorio, CatalogoPublicoRepositorio>();
        services.AddScoped<IProductoRepositorio, ProductoRepositorio>();
        services.AddScoped<ICompraRepositorio, CompraRepositorio>();
        services.AddScoped<IVentaDeMostradorRepositorio, VentaDeMostradorRepositorio>();
        services.AddScoped<IFinanzasRepositorio, FinanzasRepositorio>();
        services.AddScoped<IResumenFinancieroRepositorio, ResumenFinancieroRepositorio>();
        services.AddScoped<IConteoDeEfectivoRepositorio, ConteoDeEfectivoRepositorio>();
        services.AddScoped<PuntoIOS.Application.Features.Control.Puertos.IControlRepositorio, ControlRepositorio>();
        services.AddScoped<ITiendaPublicaRepositorio, TiendaPublicaRepositorio>();
        services.AddScoped<IPedidoRepositorio, PedidoRepositorio>();
        services.AddScoped<ICanjeRepositorio, CanjeRepositorio>();
        services.AddScoped<ITesteoRepositorio, TesteoRepositorio>();
        services.AddScoped<IComentarioRepositorio, ComentarioRepositorio>();
        services.AddScoped<IAuditoriaRepositorio, AuditoriaRepositorio>();
        services.AddScoped<IOperacionesRepositorio, OperacionesRepositorio>();
        services.AddScoped<IDirectorioDeUsuarios, DirectorioDeUsuarios>();
        services.AddScoped<INotificacionRepositorio, NotificacionRepositorio>();
        services.AddScoped<IDestinatariosDeNotificaciones, DestinatariosDeNotificaciones>();
        services.AddSingleton<ILocalActual, LocalUnico>();
        services.AddScoped<InicializadorBaseDeDatos>();
        services.AddSingleton<IAlmacenDeArchivos>(sp => new AlmacenEnDisco(carpetaArchivos?.Invoke(sp)));

        services.AddSingleton<ITopeDiarioPorConexion, TopeDiarioPorConexionEnMemoria>();

        // Singleton: guarda los cupos y bloqueos del portal entre solicitudes (en memoria, por instancia).
        // Las opciones (sección "Portal") y el TimeProvider los registra la API.
        services.AddSingleton<IControlDeIntentosDelPortal>(sp => new ControlDeIntentosEnMemoria(
            sp.GetRequiredService<IOptions<PortalOptions>>().Value,
            sp.GetRequiredService<TimeProvider>()));
        return services;
    }
}
