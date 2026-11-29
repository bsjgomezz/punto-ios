using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>Catálogo de celulares (módulo propio): fichas de celulares en venta, sus fotos y sus gastos de reacondicionamiento.</summary>
internal sealed class CelularEnVentaConfiguration : IEntityTypeConfiguration<CelularEnVenta>
{
    public void Configure(EntityTypeBuilder<CelularEnVenta> builder)
    {
        builder.ToTable("celulares_en_venta");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.LocalId).HasColumnName("local_id");
        builder.Property(c => c.Marca).HasColumnName("marca").HasMaxLength(CelularEnVenta.LargoMaximoMarca).IsRequired();
        builder.Property(c => c.Modelo).HasColumnName("modelo").HasMaxLength(CelularEnVenta.LargoMaximoModelo).IsRequired();
        builder.Property(c => c.Almacenamiento).HasColumnName("almacenamiento")
            .HasMaxLength(CelularEnVenta.LargoMaximoAlmacenamiento).IsRequired();
        builder.Property(c => c.Color).HasColumnName("color").HasMaxLength(CelularEnVenta.LargoMaximoColor);
        builder.Property(c => c.EstadoFisico).HasColumnName("estado_fisico").HasMaxLength(20).IsRequired();
        builder.Property(c => c.SaludBateria).HasColumnName("salud_bateria");
        builder.Property(c => c.Imei).HasColumnName("imei").HasMaxLength(CelularEnVenta.LargoMaximoImei).IsRequired();
        builder.Property(c => c.Defectos).HasColumnName("defectos").HasMaxLength(CelularEnVenta.LargoMaximoDefectos);
        builder.Property(c => c.Accesorios).HasColumnName("accesorios").IsRequired();
        builder.Property(c => c.OtrosAccesorios).HasColumnName("otros_accesorios").HasMaxLength(CelularEnVenta.LargoMaximoOtrosAccesorios);

        // Pesos con 2 decimales, igual que los montos del presupuesto.
        builder.Property(c => c.PrecioVenta).HasColumnName("precio_venta").HasPrecision(12, 2);
        builder.Property(c => c.CostoCompra).HasColumnName("costo_compra").HasPrecision(12, 2);
        builder.Property(c => c.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        builder.Property(c => c.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(c => c.CreadoEn).HasColumnName("creado_en");
        builder.Ignore(c => c.ImeiEnmascarado);
        builder.Ignore(c => c.EsEditable);
        builder.Ignore(c => c.AdmiteCambiosDeCostos);

        // Un IMEI no puede repetirse en el local entre los celulares que no están archivados: la base lo garantiza aunque
        // dos personas carguen a la vez. Un archivado libera su IMEI (al restaurarlo se vuelve a controlar).
        builder.HasIndex(c => new { c.LocalId, c.Imei })
            .IsUnique()
            .HasFilter("estado <> 'archivado'");
        builder.HasIndex(c => new { c.LocalId, c.Estado, c.CreadoEn });

        builder.HasOne<Local>().WithMany().HasForeignKey(c => c.LocalId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FotoCelularConfiguration : IEntityTypeConfiguration<FotoCelular>
{
    public void Configure(EntityTypeBuilder<FotoCelular> builder)
    {
        builder.ToTable("fotos_celular");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(f => f.LocalId).HasColumnName("local_id");
        builder.Property(f => f.CelularId).HasColumnName("celular_id");
        builder.Property(f => f.Ruta).HasColumnName("ruta").HasMaxLength(300).IsRequired();
        builder.Property(f => f.TipoContenido).HasColumnName("tipo_contenido").HasMaxLength(50).IsRequired();
        builder.Property(f => f.Tamano).HasColumnName("tamano");
        builder.Property(f => f.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(f => f.CreadoEn).HasColumnName("creado_en");
        builder.Property(f => f.Orden).HasColumnName("orden");
        builder.Property(f => f.EliminadaEn).HasColumnName("eliminada_en");
        builder.Property(f => f.EliminadaPorUsuarioId).HasColumnName("eliminada_por_usuario_id");
        builder.Ignore(f => f.EstaEliminada);

        builder.HasIndex(f => new { f.LocalId, f.CelularId, f.CreadoEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(f => f.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CelularEnVenta>().WithMany().HasForeignKey(f => f.CelularId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Gastos de reacondicionamiento: solo se agregan o se borran (la auditoría del celular guarda los dos).</summary>
internal sealed class GastoReacondicionamientoConfiguration : IEntityTypeConfiguration<GastoReacondicionamiento>
{
    public void Configure(EntityTypeBuilder<GastoReacondicionamiento> builder)
    {
        builder.ToTable("gastos_reacondicionamiento");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(g => g.LocalId).HasColumnName("local_id");
        builder.Property(g => g.CelularId).HasColumnName("celular_id");
        builder.Property(g => g.Concepto).HasColumnName("concepto")
            .HasMaxLength(GastoReacondicionamiento.LargoMaximoConcepto).IsRequired();
        builder.Property(g => g.Monto).HasColumnName("monto").HasPrecision(12, 2);
        builder.Property(g => g.CreadoEn).HasColumnName("creado_en");
        builder.Property(g => g.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");

        builder.HasIndex(g => new { g.LocalId, g.CelularId });
        builder.HasOne<Local>().WithMany().HasForeignKey(g => g.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CelularEnVenta>().WithMany().HasForeignKey(g => g.CelularId).OnDelete(DeleteBehavior.Restrict);
    }
}
