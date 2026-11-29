using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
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
        builder.Property(r => r.Nombre).HasColumnName("nombre").HasMaxLength(80).IsRequired();
        builder.Property(r => r.Descripcion).HasColumnName("descripcion").HasMaxLength(300).IsRequired();
        builder.Property(r => r.EsDeSistema).HasColumnName("es_de_sistema");
        builder.HasIndex(r => r.Nombre).IsUnique();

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
        var recepcion = new[]
        {
            Permisos.ClientesVer, Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesSeguimiento,
            Permisos.DispositivosVer, Permisos.DispositivosCrear, Permisos.DispositivosEditar, Permisos.DispositivosVerImei,
            Permisos.ReparacionesVer, Permisos.ReparacionesCrear, Permisos.ReparacionesRecepcion,
            Permisos.PresupuestosGestionar,
            Permisos.CelularesVer,
        };

        // El técnico ve el IMEI completo para chequear bloqueos (iCloud, denuncias); cada consulta queda registrada.
        // El desbloqueo lo carga recepción al recibir el equipo, pero solo lo ven quienes reparan (y el administrador).
        var tecnico = new[]
        {
            Permisos.ClientesVer, Permisos.DispositivosVer, Permisos.DispositivosVerImei,
            Permisos.ReparacionesVer, Permisos.ReparacionesReparar, Permisos.ReparacionesVerDesbloqueo,
            Permisos.ReparacionesTrabajoTecnico, Permisos.PresupuestosGestionar,
            Permisos.CelularesVer,
        };

        // Celulares en venta (S21): todo el personal los ve (IMEI enmascarado); cargarlos, editarlos y ver el IMEI completo
        // queda para Administrador, Admin2 y Gestión (los tres reciben todo el catálogo, ver abajo).
        // Costos de celulares (S22, celulares.ver_costos): igual, solo Administrador, Admin2 y Gestión; Recepción y Técnico no.

        // Gestión opera todo el taller (todo el catálogo) salvo la administración de usuarios y roles. Se calcula desde el
        // catálogo: un permiso nuevo que no sea de administración también le llega en la próxima migración.
        string[] administracion = [Permisos.UsuariosVer, Permisos.UsuariosGestionar, Permisos.RolesVer];
        var gestion = Permisos.Catalogo.Keys.Except(administracion);

        // Admin2 tiene exactamente los mismos permisos que el Administrador: se siembra desde el catálogo completo (igual
        // que el Administrador), así cualquier permiso que se agregue en el futuro se le concede automáticamente en la
        // migración que lo siembra, sin tener que acordarse de sumarlo a mano.
        builder.HasData(
            Permisos.Catalogo.Keys.Select(c => new RolPermiso(RolesDeSistema.AdministradorId, c))
                .Concat(recepcion.Select(c => new RolPermiso(RolesDeSistema.RecepcionVentasId, c)))
                .Concat(tecnico.Select(c => new RolPermiso(RolesDeSistema.TecnicoId, c)))
                .Concat(gestion.Select(c => new RolPermiso(RolesDeSistema.GestionId, c)))
                .Concat(Permisos.Catalogo.Keys.Select(c => new RolPermiso(RolesDeSistema.Admin2Id, c))));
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
/// Solicitudes de acceso: del sistema entero (sin local ni filtro global, igual que <see cref="Usuario"/>).
/// Una por cuenta de Firebase (uid único); el email se indexa para excluir los ya registrados y borrarlas al registrar.
/// </summary>
internal sealed class SolicitudAccesoConfiguration : IEntityTypeConfiguration<SolicitudAcceso>
{
    public void Configure(EntityTypeBuilder<SolicitudAcceso> builder)
    {
        builder.ToTable("solicitudes_acceso");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(s => s.FirebaseUid).HasColumnName("firebase_uid")
            .HasMaxLength(SolicitudAcceso.LargoMaximoFirebaseUid).IsRequired();
        builder.Property(s => s.Email).HasColumnName("email").HasMaxLength(SolicitudAcceso.LargoMaximoEmail).IsRequired();
        builder.Property(s => s.EmailVerificado).HasColumnName("email_verificado");
        builder.Property(s => s.Nombre).HasColumnName("nombre").HasMaxLength(SolicitudAcceso.LargoMaximoNombre);
        builder.Property(s => s.CreadaEn).HasColumnName("creada_en");
        builder.Property(s => s.UltimaVezEn).HasColumnName("ultima_vez_en");

        builder.HasIndex(s => s.FirebaseUid).IsUnique();
        builder.HasIndex(s => s.Email);
    }
}
