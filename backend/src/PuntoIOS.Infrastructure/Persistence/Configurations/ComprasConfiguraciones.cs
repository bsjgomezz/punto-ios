using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Compras;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Compras a proveedores (S29b): por local (filtro global), número único por local, ítems como JSON (copia de los nombres,
/// cantidad y costo unitario) y montos en pesos con 2 decimales.
/// </summary>
internal sealed class CompraAProveedorConfiguration : IEntityTypeConfiguration<CompraAProveedor>
{
    /// <summary>Secuencia de los números de compra (<c>C-000001</c>, …).</summary>
    public const string SecuenciaNumero = "compras_numero_seq";

    /// <summary>Índice único del número por local.</summary>
    public const string IndiceNumero = "IX_compras_local_id_numero";

    public void Configure(EntityTypeBuilder<CompraAProveedor> builder)
    {
        builder.ToTable("compras", t =>
        {
            t.HasCheckConstraint("CK_compras_total", "total >= 0");
            t.HasCheckConstraint("CK_compras_estado", "estado IN ('registrada', 'anulada')");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.LocalId).HasColumnName("local_id");
        builder.Property(c => c.Numero).HasColumnName("numero").HasMaxLength(CompraAProveedor.LargoMaximoNumero).IsRequired();
        builder.Property(c => c.ProveedorId).HasColumnName("proveedor_id");
        builder.Property(c => c.Fecha).HasColumnName("fecha");
        builder.Property(c => c.Comprobante).HasColumnName("comprobante").HasMaxLength(CompraAProveedor.LargoMaximoComprobante);
        builder.Property(c => c.Nota).HasColumnName("nota").HasMaxLength(CompraAProveedor.LargoMaximoNota);
        builder.Property(c => c.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();

        // Hasta 100 ítems × 9999 unidades × 99.999.999,99: el total necesita más dígitos que el resto de los montos.
        builder.Property(c => c.Total).HasColumnName("total").HasPrecision(16, 2);
        builder.Property(c => c.UsuarioId).HasColumnName("usuario_id");
        builder.Property(c => c.RegistradaEn).HasColumnName("registrada_en");
        builder.Property(c => c.AnuladaEn).HasColumnName("anulada_en");
        builder.Property(c => c.AnuladaPorUsuarioId).HasColumnName("anulada_por_usuario_id");
        builder.Property(c => c.MotivoAnulacion).HasColumnName("motivo_anulacion").HasMaxLength(CompraAProveedor.LargoMaximoMotivo);
        builder.Ignore(c => c.EstaAnulada);
        builder.Ignore(c => c.CantidadDeUnidades);
        builder.OwnsMany(c => c.Items, items => items.ToJson("items"));

        builder.HasIndex(c => new { c.LocalId, c.Numero }).IsUnique().HasDatabaseName(IndiceNumero);
        builder.HasIndex(c => new { c.LocalId, c.Fecha });
        builder.HasIndex(c => new { c.LocalId, c.ProveedorId, c.Fecha });
        builder.HasOne<Local>().WithMany().HasForeignKey(c => c.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Proveedor>().WithMany().HasForeignKey(c => c.ProveedorId).OnDelete(DeleteBehavior.Restrict);
    }
}
