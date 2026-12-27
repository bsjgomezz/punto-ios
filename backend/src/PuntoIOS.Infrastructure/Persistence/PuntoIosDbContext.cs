using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Canjes;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Comentarios;
using PuntoIOS.Domain.Compras;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Operaciones;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Domain.Proveedores;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Domain.Testeos;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

public sealed class PuntoIosDbContext(DbContextOptions<PuntoIosDbContext> options, ILocalActual localActual)
    : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<Rol> Roles => Set<Rol>();

    public DbSet<Permiso> Permisos => Set<Permiso>();

    public DbSet<RolPermiso> RolesPermisos => Set<RolPermiso>();

    public DbSet<CuentaCliente> CuentasCliente => Set<CuentaCliente>();

    public DbSet<Local> Locales => Set<Local>();

    public DbSet<Cliente> Clientes => Set<Cliente>();

    public DbSet<Dispositivo> Dispositivos => Set<Dispositivo>();

    public DbSet<OrdenReparacion> OrdenesReparacion => Set<OrdenReparacion>();

    public DbSet<FotoOrden> FotosOrden => Set<FotoOrden>();

    public DbSet<VersionDePresupuesto> VersionesPresupuesto => Set<VersionDePresupuesto>();

    public DbSet<ReservaDeRepuesto> ReservasRepuesto => Set<ReservaDeRepuesto>();

    public DbSet<AjustesDePresupuesto> AjustesPresupuesto => Set<AjustesDePresupuesto>();

    public DbSet<Proveedor> Proveedores => Set<Proveedor>();

    public DbSet<CelularEnVenta> CelularesEnVenta => Set<CelularEnVenta>();

    public DbSet<FotoCelular> FotosCelular => Set<FotoCelular>();

    public DbSet<GastoReacondicionamiento> GastosReacondicionamiento => Set<GastoReacondicionamiento>();

    public DbSet<ReservaDeCelular> ReservasCelular => Set<ReservaDeCelular>();

    public DbSet<VentaDeCelular> VentasCelular => Set<VentaDeCelular>();

    public DbSet<Producto> Productos => Set<Producto>();

    public DbSet<VarianteDeProducto> VariantesProducto => Set<VarianteDeProducto>();

    public DbSet<MovimientoDeStock> MovimientosStock => Set<MovimientoDeStock>();

    public DbSet<FotoProducto> FotosProducto => Set<FotoProducto>();

    public DbSet<PedidoDeTienda> PedidosTienda => Set<PedidoDeTienda>();

    public DbSet<SolicitudDeCanje> SolicitudesCanje => Set<SolicitudDeCanje>();

    public DbSet<Testeo> Testeos => Set<Testeo>();

    public DbSet<ComentarioDeCliente> ComentariosCliente => Set<ComentarioDeCliente>();

    public DbSet<ItemDeCarrito> ItemsCarrito => Set<ItemDeCarrito>();

    public DbSet<CelularDeCarrito> CelularesCarrito => Set<CelularDeCarrito>();

    public DbSet<CompraAProveedor> Compras => Set<CompraAProveedor>();

    public DbSet<VentaDeMostrador> VentasMostrador => Set<VentaDeMostrador>();

    public DbSet<CuentaDeDinero> CuentasDeDinero => Set<CuentaDeDinero>();

    public DbSet<CuentaMetodoDePago> CuentasMetodosDePago => Set<CuentaMetodoDePago>();

    public DbSet<MovimientoDeDinero> MovimientosDeDinero => Set<MovimientoDeDinero>();

    public DbSet<ConteoDeEfectivo> ConteosDeEfectivo => Set<ConteoDeEfectivo>();

    public DbSet<RegistroAuditoria> Auditoria => Set<RegistroAuditoria>();

    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();

    public DbSet<OperacionRegistrada> OperacionesRegistradas => Set<OperacionRegistrada>();

    /// <summary>Local de la solicitud actual; lo usa el filtro global de las entidades operativas.</summary>
    private Guid LocalActualId => localActual.LocalId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>(OrdenReparacionConfiguration.SecuenciaNumero).StartsAt(1);
        modelBuilder.HasSequence<long>(VarianteDeProductoConfiguration.SecuenciaSku).StartsAt(1);
        modelBuilder.HasSequence<long>(PedidoDeTiendaConfiguration.SecuenciaNumero).StartsAt(1);
        modelBuilder.HasSequence<long>(SolicitudDeCanjeConfiguration.SecuenciaNumero).StartsAt(1);
        modelBuilder.HasSequence<long>(CompraAProveedorConfiguration.SecuenciaNumero).StartsAt(1);
        modelBuilder.HasSequence<long>(VentaDeMostradorConfiguration.SecuenciaNumero).StartsAt(1);
        modelBuilder.HasSequence<long>(MovimientoDeDineroConfiguration.SecuenciaOrden).StartsAt(1);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PuntoIosDbContext).Assembly);

        // Filtro por local aplicado de forma centralizada a toda entidad operativa.
        modelBuilder.Entity<Cliente>().HasQueryFilter(c => c.LocalId == LocalActualId);
        modelBuilder.Entity<Dispositivo>().HasQueryFilter(d => d.LocalId == LocalActualId);
        modelBuilder.Entity<OrdenReparacion>().HasQueryFilter(o => o.LocalId == LocalActualId);
        modelBuilder.Entity<FotoOrden>().HasQueryFilter(f => f.LocalId == LocalActualId);
        modelBuilder.Entity<VersionDePresupuesto>().HasQueryFilter(v => v.LocalId == LocalActualId);
        modelBuilder.Entity<ReservaDeRepuesto>().HasQueryFilter(r => r.LocalId == LocalActualId);
        modelBuilder.Entity<AjustesDePresupuesto>().HasQueryFilter(a => a.LocalId == LocalActualId);
        modelBuilder.Entity<Proveedor>().HasQueryFilter(p => p.LocalId == LocalActualId);
        modelBuilder.Entity<CelularEnVenta>().HasQueryFilter(c => c.LocalId == LocalActualId);
        modelBuilder.Entity<FotoCelular>().HasQueryFilter(f => f.LocalId == LocalActualId);
        modelBuilder.Entity<GastoReacondicionamiento>().HasQueryFilter(g => g.LocalId == LocalActualId);
        modelBuilder.Entity<ReservaDeCelular>().HasQueryFilter(r => r.LocalId == LocalActualId);
        modelBuilder.Entity<VentaDeCelular>().HasQueryFilter(v => v.LocalId == LocalActualId);
        modelBuilder.Entity<Producto>().HasQueryFilter(p => p.LocalId == LocalActualId);
        modelBuilder.Entity<VarianteDeProducto>().HasQueryFilter(v => v.LocalId == LocalActualId);
        modelBuilder.Entity<MovimientoDeStock>().HasQueryFilter(m => m.LocalId == LocalActualId);
        modelBuilder.Entity<FotoProducto>().HasQueryFilter(f => f.LocalId == LocalActualId);
        modelBuilder.Entity<PedidoDeTienda>().HasQueryFilter(p => p.LocalId == LocalActualId);
        modelBuilder.Entity<SolicitudDeCanje>().HasQueryFilter(s => s.LocalId == LocalActualId);
        modelBuilder.Entity<Testeo>().HasQueryFilter(t => t.LocalId == LocalActualId);
        modelBuilder.Entity<ComentarioDeCliente>().HasQueryFilter(c => c.LocalId == LocalActualId);
        modelBuilder.Entity<CompraAProveedor>().HasQueryFilter(c => c.LocalId == LocalActualId);
        modelBuilder.Entity<VentaDeMostrador>().HasQueryFilter(v => v.LocalId == LocalActualId);
        modelBuilder.Entity<CuentaDeDinero>().HasQueryFilter(c => c.LocalId == LocalActualId);
        modelBuilder.Entity<CuentaMetodoDePago>().HasQueryFilter(c => c.LocalId == LocalActualId);
        modelBuilder.Entity<MovimientoDeDinero>().HasQueryFilter(m => m.LocalId == LocalActualId);
        modelBuilder.Entity<ConteoDeEfectivo>().HasQueryFilter(c => c.LocalId == LocalActualId);
        modelBuilder.Entity<RegistroAuditoria>().HasQueryFilter(r => r.LocalId == LocalActualId);
        modelBuilder.Entity<Notificacion>().HasQueryFilter(n => n.LocalId == LocalActualId);
        modelBuilder.Entity<OperacionRegistrada>().HasQueryFilter(o => o.LocalId == LocalActualId);
    }
}
