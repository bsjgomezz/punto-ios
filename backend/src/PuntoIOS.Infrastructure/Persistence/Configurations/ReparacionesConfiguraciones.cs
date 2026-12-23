using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

internal sealed class OrdenReparacionConfiguration : IEntityTypeConfiguration<OrdenReparacion>
{
    /// <summary>Secuencia de PostgreSQL que numera las órdenes (1, 2, 3…). Nunca repite un número.</summary>
    public const string SecuenciaNumero = "ordenes_reparacion_numero_seq";

    public void Configure(EntityTypeBuilder<OrdenReparacion> builder)
    {
        builder.ToTable("ordenes_reparacion");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(o => o.LocalId).HasColumnName("local_id");
        builder.Property(o => o.Numero).HasColumnName("numero").HasDefaultValueSql($"nextval('{SecuenciaNumero}')");
        builder.Property(o => o.ClienteId).HasColumnName("cliente_id");
        builder.Property(o => o.DispositivoId).HasColumnName("dispositivo_id");
        builder.Property(o => o.ProblemaInformado).HasColumnName("problema_informado")
            .HasMaxLength(OrdenReparacion.LargoMaximoProblema).IsRequired();
        builder.Property(o => o.TiposReparacion).HasColumnName("tipos_reparacion").IsRequired();
        builder.Property(o => o.OtroTipoDescripcion).HasColumnName("otro_tipo_descripcion")
            .HasMaxLength(OrdenReparacion.LargoMaximoOtroTipo);
        builder.Property(o => o.TecnicoUsuarioId).HasColumnName("tecnico_usuario_id");
        builder.Property(o => o.FechaEstimadaEntrega).HasColumnName("fecha_estimada_entrega");
        builder.Property(o => o.Estado).HasColumnName("estado").HasMaxLength(40).IsRequired();
        builder.Property(o => o.DesbloqueoTipo).HasColumnName("desbloqueo_tipo").HasMaxLength(20);
        builder.Property(o => o.DesbloqueoCifrado).HasColumnName("desbloqueo_cifrado").HasMaxLength(1000);
        builder.Property(o => o.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(o => o.CreadoEn).HasColumnName("creado_en");
        builder.Property(o => o.SaludBateria).HasColumnName("salud_bateria");
        builder.Property(o => o.NotasChecklist).HasColumnName("notas_checklist").HasMaxLength(ItemsDeChecklist.LargoMaximoNotas);
        builder.Property(o => o.Pruebas).HasColumnName("pruebas").HasMaxLength(OrdenReparacion.LargoMaximoTextoTecnico);
        builder.Property(o => o.Diagnostico).HasColumnName("diagnostico").HasMaxLength(OrdenReparacion.LargoMaximoTextoTecnico);
        builder.Property(o => o.Mediciones).HasColumnName("mediciones").HasMaxLength(OrdenReparacion.LargoMaximoTextoTecnico);
        builder.Property(o => o.ComponentesAfectados).HasColumnName("componentes_afectados").IsRequired();
        builder.Property(o => o.TrabajoRealizado).HasColumnName("trabajo_realizado").HasMaxLength(OrdenReparacion.LargoMaximoTextoTecnico);
        builder.Property(o => o.NotasInternas).HasColumnName("notas_internas").HasMaxLength(OrdenReparacion.LargoMaximoTextoTecnico);
        builder.Property(o => o.GarantiaCodigo).HasColumnName("garantia_codigo").HasMaxLength(20);
        builder.Property(o => o.GarantiaDias).HasColumnName("garantia_dias");
        builder.Property(o => o.GarantiaVenceEn).HasColumnName("garantia_vence_en");
        builder.Property(o => o.MontoCobrado).HasColumnName("monto_cobrado").HasPrecision(12, 2);
        builder.Property(o => o.MetodoPago).HasColumnName("metodo_pago").HasMaxLength(30);
        builder.Property(o => o.EntregadoEn).HasColumnName("entregado_en");
        builder.Property(o => o.CobroId).HasColumnName("cobro_id");
        builder.Ignore(o => o.OrigenDelCobro);
        builder.Property(o => o.InformeNoRealizado).HasColumnName("informe_no_realizado")
            .HasMaxLength(OrdenReparacion.LargoMaximoInformeNoRealizado);
        builder.Property(o => o.PlazoRetiroDesde).HasColumnName("plazo_retiro_desde");
        builder.Property(o => o.PlazoVencidoNotificadoEn).HasColumnName("plazo_vencido_notificado_en");
        builder.OwnsOne(o => o.SolicitudWeb, solicitud => solicitud.ToJson("solicitud_web"));
        builder.OwnsMany(o => o.ChecklistItems, items => items.ToJson("checklist_ingreso"));
        builder.Ignore(o => o.TieneDesbloqueo);
        builder.Ignore(o => o.NoEnciende);
        builder.Ignore(o => o.PresupuestoEditable);

        builder.HasIndex(o => o.Numero).IsUnique();
        builder.HasIndex(o => new { o.LocalId, o.CreadoEn });
        builder.HasIndex(o => new { o.LocalId, o.ClienteId });
        builder.HasIndex(o => new { o.LocalId, o.TecnicoUsuarioId, o.Estado });

        builder.HasOne<Local>().WithMany().HasForeignKey(o => o.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(o => o.ClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Dispositivo>().WithMany().HasForeignKey(o => o.DispositivoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(o => o.TecnicoUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FotoOrdenConfiguration : IEntityTypeConfiguration<FotoOrden>
{
    public void Configure(EntityTypeBuilder<FotoOrden> builder)
    {
        builder.ToTable("fotos_orden");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(f => f.LocalId).HasColumnName("local_id");
        builder.Property(f => f.OrdenId).HasColumnName("orden_id");
        builder.Property(f => f.Ruta).HasColumnName("ruta").HasMaxLength(300).IsRequired();
        builder.Property(f => f.TipoContenido).HasColumnName("tipo_contenido").HasMaxLength(50).IsRequired();
        builder.Property(f => f.Tamano).HasColumnName("tamano");
        builder.Property(f => f.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(f => f.CreadoEn).HasColumnName("creado_en");
        builder.Property(f => f.EliminadaEn).HasColumnName("eliminada_en");
        builder.Property(f => f.EliminadaPorUsuarioId).HasColumnName("eliminada_por_usuario_id");
        builder.Ignore(f => f.EstaEliminada);

        builder.HasIndex(f => new { f.LocalId, f.OrdenId, f.CreadoEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(f => f.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrdenReparacion>().WithMany().HasForeignKey(f => f.OrdenId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class VersionDePresupuestoConfiguration : IEntityTypeConfiguration<VersionDePresupuesto>
{
    public void Configure(EntityTypeBuilder<VersionDePresupuesto> builder)
    {
        builder.ToTable("versiones_presupuesto");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(v => v.LocalId).HasColumnName("local_id");
        builder.Property(v => v.OrdenId).HasColumnName("orden_id");
        builder.Property(v => v.Numero).HasColumnName("numero");
        builder.Property(v => v.Total).HasColumnName("total").HasPrecision(12, 2);
        builder.Property(v => v.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(v => v.CreadoEn).HasColumnName("creado_en");
        builder.Property(v => v.RespuestaAprobada).HasColumnName("respuesta_aprobada");
        builder.Property(v => v.RespondidoEn).HasColumnName("respondido_en");
        builder.Property(v => v.RespondidoPorUsuarioId).HasColumnName("respondido_por_usuario_id");
        builder.Property(v => v.EliminadaEn).HasColumnName("eliminada_en");
        builder.Property(v => v.EliminadaPorUsuarioId).HasColumnName("eliminada_por_usuario_id");
        builder.Property(v => v.EnviadaEn).HasColumnName("enviada_en");
        builder.Property(v => v.EnviadaPorUsuarioId).HasColumnName("enviada_por_usuario_id");
        builder.Ignore(v => v.EstaEliminada);
        builder.Ignore(v => v.EstaEnviada);
        builder.OwnsMany(v => v.Items, items => items.ToJson("items"));

        // Dos versiones de la misma orden nunca comparten número (también frena altas simultáneas).
        builder.HasIndex(v => new { v.OrdenId, v.Numero }).IsUnique();
        builder.HasOne<Local>().WithMany().HasForeignKey(v => v.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrdenReparacion>().WithMany().HasForeignKey(v => v.OrdenId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReservaDeRepuestoConfiguration : IEntityTypeConfiguration<ReservaDeRepuesto>
{
    public void Configure(EntityTypeBuilder<ReservaDeRepuesto> builder)
    {
        builder.ToTable("reservas_repuesto");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(r => r.LocalId).HasColumnName("local_id");
        builder.Property(r => r.OrdenId).HasColumnName("orden_id");
        builder.Property(r => r.VersionPresupuestoId).HasColumnName("version_presupuesto_id");
        builder.Property(r => r.VarianteId).HasColumnName("variante_id");
        builder.Property(r => r.ProductoId).HasColumnName("producto_id");
        builder.Property(r => r.Descripcion).HasColumnName("descripcion")
            .HasMaxLength(ReservaDeRepuesto.LargoMaximoDescripcion).IsRequired();
        builder.Property(r => r.Cantidad).HasColumnName("cantidad");
        builder.Property(r => r.CantidadReservada).HasColumnName("cantidad_reservada");
        builder.Property(r => r.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        builder.Property(r => r.CreadaEn).HasColumnName("creada_en");
        builder.Property(r => r.CerradaEn).HasColumnName("cerrada_en");
        builder.Ignore(r => r.Faltante);

        builder.HasIndex(r => new { r.LocalId, r.OrdenId, r.Estado });
        builder.HasIndex(r => new { r.LocalId, r.VarianteId, r.Estado });
        builder.HasOne<Local>().WithMany().HasForeignKey(r => r.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrdenReparacion>().WithMany().HasForeignKey(r => r.OrdenId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersionDePresupuesto>().WithMany().HasForeignKey(r => r.VersionPresupuestoId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Domain.Accesorios.VarianteDeProducto>().WithMany().HasForeignKey(r => r.VarianteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AjustesDePresupuestoConfiguration : IEntityTypeConfiguration<AjustesDePresupuesto>
{
    public void Configure(EntityTypeBuilder<AjustesDePresupuesto> builder)
    {
        builder.ToTable("ajustes_presupuesto");
        builder.HasKey(a => a.LocalId);
        builder.Property(a => a.LocalId).HasColumnName("local_id").ValueGeneratedNever();
        builder.Property(a => a.MultiplicadorRepuesto).HasColumnName("multiplicador_repuesto").HasPrecision(4, 2);
        builder.Property(a => a.ManoDeObraBase).HasColumnName("mano_de_obra_base").HasPrecision(12, 2);
        builder.Property(a => a.Bloqueado).HasColumnName("bloqueado");
        builder.Property(a => a.ActualizadoPorUsuarioId).HasColumnName("actualizado_por_usuario_id");
        builder.Property(a => a.ActualizadoEn).HasColumnName("actualizado_en");

        builder.HasOne<Local>().WithMany().HasForeignKey(a => a.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(a => a.ActualizadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
