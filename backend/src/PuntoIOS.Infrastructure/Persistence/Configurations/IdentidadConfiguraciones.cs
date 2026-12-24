using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

internal sealed class PermisoConfiguration : IEntityTypeConfiguration<Permiso>
{
    public void Configure(EntityTypeBuilder<Permiso> builder)
    {
        builder.ToTable("permisos");
        builder.HasKey(p => p.Codigo);
        builder.Property(p => p.Codigo).HasColumnName("codigo").HasMaxLength(100);
        builder.Property(p => p.Descripcion).HasColumnName("descripcion").HasMaxLength(300).IsRequired();

        builder.HasData(Permisos.Catalogo.Select(p => new Permiso(p.Key, p.Value)));
    }
}

internal sealed class RolConfiguration : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> builder)
    {
        builder.ToTable("roles");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(r => r.Nombre).HasColumnName("nombre").HasMaxLength(Rol.NombreMaximo).IsRequired();
        builder.Property(r => r.NombreNormalizado).HasColumnName("nombre_normalizado")
            .HasMaxLength(Rol.NombreMaximo).IsRequired();
        builder.Property(r => r.Descripcion).HasColumnName("descripcion")
            .HasMaxLength(Rol.DescripcionMaxima).IsRequired();
        builder.Property(r => r.EsDeSistema).HasColumnName("es_de_sistema");

        // xmin es la columna de sistema de PostgreSQL que identifica la versión de la fila. Npgsql la actualiza
        // sola y la usa en el WHERE de los UPDATE/DELETE como token de concurrencia optimista.
        builder.Property(r => r.Version).HasColumnName("xmin")
            .ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.HasIndex(r => r.NombreNormalizado).IsUnique();

        builder.HasMany(r => r.Permisos).WithOne().HasForeignKey(rp => rp.RolId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Permisos).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasData(
            new Rol(RolesDeSistema.AdministradorId, RolesDeSistema.Administrador, "Acceso total al sistema", true),
            new Rol(RolesDeSistema.RecepcionVentasId, RolesDeSistema.RecepcionVentas, "Atiende clientes, recibe equipos y registra ventas", true),
            new Rol(RolesDeSistema.TecnicoId, RolesDeSistema.Tecnico, "Diagnostica y repara los equipos asignados", true),
            new Rol(
                RolesDeSistema.GestionId,
                RolesDeSistema.Gestion,
                "Opera clientes, equipos, reparaciones, presupuestos y entregas; no administra usuarios",
                true),
            new Rol(RolesDeSistema.Admin2Id, RolesDeSistema.Admin2, "Mismos permisos que el Administrador", true));
    }
}

internal sealed class RolPermisoConfiguration : IEntityTypeConfiguration<RolPermiso>
{
    public void Configure(EntityTypeBuilder<RolPermiso> builder)
    {
        builder.ToTable("roles_permisos");
        builder.HasKey(rp => new { rp.RolId, rp.PermisoCodigo });
        builder.Property(rp => rp.RolId).HasColumnName("rol_id");
        builder.Property(rp => rp.PermisoCodigo).HasColumnName("permiso_codigo").HasMaxLength(100);
        builder.HasOne<Permiso>().WithMany().HasForeignKey(rp => rp.PermisoCodigo).OnDelete(DeleteBehavior.Restrict);

        // Permisos iniciales por rol (editables luego). El Administrador tiene todo el catálogo.
        // Flujo simplificado (Fase 8b, SDD §6): Recepción marca el equipo recibido y lo entrega (eso registra el cobro:
        // es de Recepción/Ventas, no del técnico); el técnico diagnostica, no realiza y termina; cancelar es solo de
        // los roles de administración (Administrador, Admin2 y Gestión, que reciben todo el catálogo). Presupuestar
        // (presupuestos.gestionar) lo siguen teniendo Recepción y Técnico, como antes.
        // Mano de obra del presupuesto (presupuestos.mano_de_obra): todo rol que arma presupuestos, también los creados a mano (los
        // recibe una sola vez por la migración ComprobantesSinRevisarYManoDeObra). El Administrador lo saca o lo da por rol.
        // Anular una ficha duplicada (S23.8b, clientes.anular) lo tienen los roles que editan clientes: Recepción y los tres
        // de administración (que reciben todo el catálogo).
        var recepcion = new[]
        {
            Permisos.ClientesVer, Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesSeguimiento,
            Permisos.ClientesAnular,
            Permisos.DispositivosVer, Permisos.DispositivosCrear, Permisos.DispositivosEditar, Permisos.DispositivosVerImei,
            Permisos.ReparacionesVer, Permisos.ReparacionesCrear, Permisos.ReparacionesRecepcion,
            Permisos.PresupuestosGestionar, Permisos.PresupuestosManoDeObra,
            Permisos.CelularesVer, Permisos.CelularesVender,
            Permisos.AccesoriosVer, Permisos.AccesoriosGestionar, Permisos.AccesoriosStock,
            Permisos.PedidosVer, Permisos.PedidosGestionar,
            Permisos.CanjesVer, Permisos.CanjesGestionar,
            Permisos.VentasMostradorRegistrar,
            Permisos.CajaOperar,
        };

        // El técnico ve el IMEI completo para chequear bloqueos (iCloud, denuncias); cada consulta queda registrada.
        // El desbloqueo lo carga recepción al recibir el equipo, pero solo lo ven quienes reparan (y el administrador).
        var tecnico = new[]
        {
            Permisos.ClientesVer, Permisos.DispositivosVer, Permisos.DispositivosVerImei,
            Permisos.ReparacionesVer, Permisos.ReparacionesReparar, Permisos.ReparacionesVerDesbloqueo,
            Permisos.ReparacionesTrabajoTecnico, Permisos.PresupuestosGestionar, Permisos.PresupuestosAjustes,
            Permisos.PresupuestosManoDeObra,
            Permisos.CelularesVer,
            Permisos.AccesoriosVer,
            Permisos.RepuestosVer,
        };

        // Celulares en venta (S21): todo el personal los ve (IMEI enmascarado); cargarlos, editarlos y ver el IMEI completo
        // queda para Administrador, Admin2 y Gestión (los tres reciben todo el catálogo, ver abajo).
        // Costos de celulares (S22, celulares.ver_costos): igual, solo Administrador, Admin2 y Gestión; Recepción y Técnico no.
        // Accesorios (S23.9): todos los ven; Recepción/Ventas además los carga y mueve su stock (gestionar y stock); el costo
        // (accesorios.ver_costos) queda para Administrador, Admin2 y Gestión.
        // Pedidos de la tienda (S23.10): pedidos.ver y pedidos.gestionar, los mismos roles que tienen accesorios.gestionar
        // (Recepción/Ventas, arriba, y los tres de administración, que reciben todo el catálogo).
        // Plan canje: canjes.ver y canjes.gestionar, Recepción/Ventas (arriba) y los tres de administración (reciben todo el
        // catálogo). Un rol "Gestión" creado a mano los recibe una sola vez por la migración PlanCanje.
        // Comentarios de clientes (comentarios.gestionar): solo los tres de administración (reciben todo el catálogo). Los
        // roles creados a mano que correspondan lo reciben una sola vez por la migración ComentariosDeClientes.
        // Reservas y ventas de celulares (Fase 9, celulares.vender): también los mismos roles que tienen accesorios.gestionar.
        // Repuestos, compras y control del taller (S29b): repuestos.*, compras.* y control.ver son de los tres de
        // administración (reciben todo el catálogo); el Técnico solo ve los repuestos (repuestos.ver, sin costos) y
        // Recepción/Ventas no recibe ninguno. Un rol "Gestión" creado a mano los recibe una sola vez por la migración
        // ComprasProveedoresYPermisosDeRepuestos.
        // Venta de mostrador (S30b): Recepción/Ventas registra (ventas_mostrador.registrar); cobrar por debajo del precio de
        // lista (descuento) y anular quedan para los tres de administración (reciben todo el catálogo).

        // Gestión opera todo el taller salvo la administración de usuarios y roles. Admin2 hace todo lo que hace el
        // Administrador excepto gestionar roles (S23.7): ese permiso es exclusivo del Administrador. Se calcula desde el
        // catálogo: un permiso nuevo que no sea de administración también les llega en la próxima migración.
        string[] administracion =
        [
            Permisos.UsuariosVer, Permisos.UsuariosGestionar, Permisos.RolesVer, Permisos.RolesGestionar,
        ];
        // Retiros personales (decisión F11) y datos bancarios de la tienda (tienda.configurar): solo Administrador/Admin2.
        // Deshacer entregas y ventas cobradas (entregas.anular): solo Administrador.
        // Precios (precios.definir): los tres de administración. Un rol "Gestión" creado a mano lo recibe una sola vez por la
        // migración DecisionesDelLocal; los demás creados a mano, no: se lo da el Administrador si corresponde.
        var gestion = Permisos.Catalogo.Keys.Except(administracion)
            .Except([Permisos.FinanzasRetiros, Permisos.TiendaConfigurar, Permisos.EntregasAnular]);
        var admin2 = Permisos.Catalogo.Keys.Except([Permisos.RolesGestionar, Permisos.EntregasAnular]);

        builder.HasData(
            Permisos.Catalogo.Keys.Select(c => new RolPermiso(RolesDeSistema.AdministradorId, c))
                .Concat(recepcion.Select(c => new RolPermiso(RolesDeSistema.RecepcionVentasId, c)))
                .Concat(tecnico.Select(c => new RolPermiso(RolesDeSistema.TecnicoId, c)))
                .Concat(gestion.Select(c => new RolPermiso(RolesDeSistema.GestionId, c)))
                .Concat(admin2.Select(c => new RolPermiso(RolesDeSistema.Admin2Id, c))));
    }
}

internal sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuarios");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(u => u.FirebaseUid).HasColumnName("firebase_uid").HasMaxLength(128);
        builder.Property(u => u.Email).HasColumnName("email").HasMaxLength(254).IsRequired();
        builder.Property(u => u.Nombre).HasColumnName("nombre").HasMaxLength(150).IsRequired();
        builder.Property(u => u.Activo).HasColumnName("activo");
        builder.Property(u => u.RolId).HasColumnName("rol_id");
        builder.Property(u => u.CreadoEn).HasColumnName("creado_en");
        builder.Property(u => u.UltimoIngresoEn).HasColumnName("ultimo_ingreso_en");

        builder.HasIndex(u => u.Email).IsUnique();
        builder.HasIndex(u => u.FirebaseUid).IsUnique(); // varios NULL permitidos en PostgreSQL

        builder.HasOne(u => u.Rol).WithMany().HasForeignKey(u => u.RolId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(u => u.Rol).AutoInclude();
    }
}

/// <summary>
/// Cuentas de cliente: del sistema entero (sin local ni filtro global, igual que <see cref="Usuario"/>).
/// Una por cuenta de Firebase (uid único); el email se indexa para buscar y excluir las que ya son personal.
/// Perfil (S23.8): columnas opcionales y el vínculo con la ficha de cliente (una ficha, a lo sumo una cuenta).
/// </summary>
internal sealed class CuentaClienteConfiguration : IEntityTypeConfiguration<CuentaCliente>
{
    /// <summary>Nombre del índice único filtrado de <c>cliente_id</c>; el repositorio lo usa para reconocer la violación.</summary>
    public const string IndiceClienteVinculado = "IX_cuentas_cliente_cliente_id";

    public void Configure(EntityTypeBuilder<CuentaCliente> builder)
    {
        builder.ToTable("cuentas_cliente");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.FirebaseUid).HasColumnName("firebase_uid")
            .HasMaxLength(CuentaCliente.LargoMaximoFirebaseUid).IsRequired();
        builder.Property(c => c.Email).HasColumnName("email").HasMaxLength(CuentaCliente.LargoMaximoEmail).IsRequired();
        builder.Property(c => c.EmailVerificado).HasColumnName("email_verificado");
        builder.Property(c => c.Nombre).HasColumnName("nombre").HasMaxLength(CuentaCliente.LargoMaximoNombre);
        builder.Property(c => c.CreadaEn).HasColumnName("creada_en");
        builder.Property(c => c.UltimoIngresoEn).HasColumnName("ultimo_ingreso_en");
        builder.Property(c => c.Apellido).HasColumnName("apellido").HasMaxLength(CuentaCliente.LargoMaximoApellido);
        builder.Property(c => c.Telefono).HasColumnName("telefono").HasMaxLength(CuentaCliente.LargoMaximoTelefono);
        builder.Property(c => c.Localidad).HasColumnName("localidad").HasMaxLength(CuentaCliente.LargoMaximoLocalidad);
        builder.Property(c => c.Provincia).HasColumnName("provincia").HasMaxLength(Provincias.LargoMaximoCodigo);
        builder.Property(c => c.FotoClave).HasColumnName("foto_clave").HasMaxLength(CuentaCliente.LargoMaximoFotoClave);
        builder.Property(c => c.FotoActualizadaEn).HasColumnName("foto_actualizada_en");
        builder.Property(c => c.PerfilEditadoEn).HasColumnName("perfil_editado_en");
        builder.Property(c => c.ClienteId).HasColumnName("cliente_id");
        builder.Property(c => c.VinculadaEn).HasColumnName("vinculada_en");

        builder.HasIndex(c => c.FirebaseUid).IsUnique();
        builder.HasIndex(c => c.Email);

        // Una ficha de cliente se vincula con una sola cuenta; las cuentas sin vincular (null) no cuentan.
        builder.HasIndex(c => c.ClienteId)
            .IsUnique()
            .HasFilter("cliente_id IS NOT NULL")
            .HasDatabaseName(IndiceClienteVinculado);

        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.ClienteId).OnDelete(DeleteBehavior.Restrict);
    }
}
