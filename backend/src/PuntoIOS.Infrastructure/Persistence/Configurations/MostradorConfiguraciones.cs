using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Mostrador;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Ventas de mostrador (S30b): por local (filtro global), número único por local, ítems como JSON (copia de nombres, SKU,
/// tipo, cantidad y precios; cada uno, de un accesorio o de un celular) y montos en pesos con 2 decimales.
/// </summary>
internal sealed class VentaDeMostradorConfiguration : IEntityTypeConfiguration<VentaDeMostrador>
{
    /// <summary>Secuencia de los números de venta (<c>V-000001</c>, …).</summary>
    public const string SecuenciaNumero = "ventas_mostrador_numero_seq";

    public const string IndiceNumero = "IX_ventas_mostrador_local_id_numero";

    public void Configure(EntityTypeBuilder<VentaDeMostrador> builder)
    {
        builder.ToTable("ventas_mostrador", t =>
        {
            t.HasCheckConstraint("CK_ventas_mostrador_total", "total > 0");

            // Cada ítem del JSON es de un accesorio o de un celular: nunca los dos ni ninguno. En los de antes de vender celulares
            // la clave CelularId no está, que es lo mismo que null.
            t.HasCheckConstraint(
                "CK_ventas_mostrador_items",
                "NOT jsonb_path_exists(items, '$[*] ? ((@.VarianteId != null && @.CelularId != null)"
                + " || !(@.VarianteId != null || @.CelularId != null))')");
            t.HasCheckConstraint("CK_ventas_mostrador_estado", "estado IN ('registrada', 'anulada')");
            t.HasCheckConstraint(
                "CK_ventas_mostrador_metodo_pago",
                "metodo_pago IN ('efectivo', 'transferencia_bancaria', 'tarjeta_debito', 'tarjeta_credito', 'mercado_pago')");
        });
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(v => v.LocalId).HasColumnName("local_id");
        builder.Property(v => v.Numero).HasColumnName("numero").HasMaxLength(VentaDeMostrador.LargoMaximoNumero).IsRequired();

        // Hasta 50 ítems × 999 unidades × 99.999.999,99.
        builder.Property(v => v.Total).HasColumnName("total").HasPrecision(16, 2);
        builder.Property(v => v.MetodoPago).HasColumnName("metodo_pago").HasMaxLength(30).IsRequired();
        builder.Property(v => v.ClienteId).HasColumnName("cliente_id");
        builder.Property(v => v.Nota).HasColumnName("nota").HasMaxLength(VentaDeMostrador.LargoMaximoNota);
        builder.Property(v => v.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        builder.Property(v => v.UsuarioId).HasColumnName("usuario_id");
        builder.Property(v => v.RegistradaEn).HasColumnName("registrada_en");
        builder.Property(v => v.AnuladaEn).HasColumnName("anulada_en");
        builder.Property(v => v.AnuladaPorUsuarioId).HasColumnName("anulada_por_usuario_id");
        builder.Property(v => v.MotivoAnulacion).HasColumnName("motivo_anulacion").HasMaxLength(VentaDeMostrador.LargoMaximoMotivo);
        builder.Ignore(v => v.EstaAnulada);
        builder.Ignore(v => v.CantidadDeUnidades);
        builder.Ignore(v => v.TieneDescuento);
        builder.Ignore(v => v.Accesorios);
        builder.Ignore(v => v.Celulares);
        builder.OwnsMany(v => v.Items, items =>
        {
            items.ToJson("items");
            items.Ignore(i => i.TieneDescuento);
            items.Ignore(i => i.EsCelular);
            items.Ignore(i => i.NombreCompleto);
        });

        builder.HasIndex(v => new { v.LocalId, v.Numero }).IsUnique().HasDatabaseName(IndiceNumero);
        builder.HasIndex(v => new { v.LocalId, v.RegistradaEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(v => v.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(v => v.ClienteId).OnDelete(DeleteBehavior.Restrict);
    }
}
