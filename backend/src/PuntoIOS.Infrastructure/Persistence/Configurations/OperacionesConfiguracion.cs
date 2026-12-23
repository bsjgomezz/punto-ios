using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Operaciones;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>Ids de operación ya usados. La clave es (local, id): el índice único que impide registrar dos veces un envío.</summary>
internal sealed class OperacionRegistradaConfiguration : IEntityTypeConfiguration<OperacionRegistrada>
{
    public void Configure(EntityTypeBuilder<OperacionRegistrada> builder)
    {
        builder.ToTable("operaciones_registradas");
        builder.HasKey(o => new { o.LocalId, o.OperacionId });
        builder.Property(o => o.LocalId).HasColumnName("local_id");
        builder.Property(o => o.OperacionId).HasColumnName("operacion_id");
        builder.Property(o => o.Tipo).HasColumnName("tipo").HasMaxLength(OperacionRegistrada.LargoMaximoTipo).IsRequired();
        builder.Property(o => o.Huella).HasColumnName("huella").HasMaxLength(OperacionRegistrada.LargoHuella).IsRequired();
        builder.Property(o => o.ResultadoId).HasColumnName("resultado_id");
        builder.Property(o => o.CreadaEn).HasColumnName("creada_en");

        builder.HasOne<Local>().WithMany().HasForeignKey(o => o.LocalId).OnDelete(DeleteBehavior.Restrict);
    }
}
