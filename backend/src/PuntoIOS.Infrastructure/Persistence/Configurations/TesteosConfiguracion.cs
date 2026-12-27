using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Testeos;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Testeos de equipos, por local, con filtro global. La ficha (orden, canje o celular) va por origen e id, sin clave foránea,
/// como en la auditoría. Los resultados se guardan como JSON en la misma fila.
/// </summary>
internal sealed class TesteoConfiguration : IEntityTypeConfiguration<Testeo>
{
    public void Configure(EntityTypeBuilder<Testeo> builder)
    {
        builder.ToTable("testeos", t =>
            t.HasCheckConstraint("CK_testeos_origen", "origen IN ('reparacion', 'canje', 'celular')"));
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(t => t.LocalId).HasColumnName("local_id");
        builder.Property(t => t.Origen).HasColumnName("origen").HasMaxLength(20).IsRequired();
        builder.Property(t => t.OrigenId).HasColumnName("origen_id");
        builder.Property(t => t.Equipo).HasColumnName("equipo").HasMaxLength(Testeo.LargoMaximoEquipo).IsRequired();
        builder.Property(t => t.Huella).HasColumnName("huella").HasMaxLength(64).IsRequired();
        builder.Property(t => t.IniciadoPorUsuarioId).HasColumnName("iniciado_por_usuario_id");
        builder.Property(t => t.CreadoEn).HasColumnName("creado_en");
        builder.Property(t => t.VenceEn).HasColumnName("vence_en");
        builder.Property(t => t.CompletadoEn).HasColumnName("completado_en");
        builder.Property(t => t.Notas).HasColumnName("notas").HasMaxLength(Testeo.LargoMaximoNotas);
        builder.OwnsMany(t => t.Resultados, resultados => resultados.ToJson("resultados"));

        builder.HasIndex(t => t.Huella).IsUnique();
        builder.HasIndex(t => new { t.LocalId, t.Origen, t.OrigenId, t.CompletadoEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(t => t.LocalId).OnDelete(DeleteBehavior.Restrict);
    }
}
