using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Sin claves foráneas, igual que la auditoría: el destinatario y la orden se guardan como ids sueltos (el aviso es un
/// registro histórico y no tiene que frenar nada en las tablas de usuarios u órdenes).
/// </summary>
internal sealed class NotificacionConfiguration : IEntityTypeConfiguration<Notificacion>
{
    /// <summary>Índice parcial de las no leídas: sirve al contador y al filtro <c>soloNoLeidas</c>.</summary>
    public const string IndiceNoLeidas = "IX_notificaciones_no_leidas";

    public void Configure(EntityTypeBuilder<Notificacion> builder)
    {
        builder.ToTable("notificaciones");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(n => n.LocalId).HasColumnName("local_id");
        builder.Property(n => n.UsuarioId).HasColumnName("usuario_id");
        builder.Property(n => n.Tipo).HasColumnName("tipo").HasMaxLength(Notificacion.LargoMaximoTipo).IsRequired();
        builder.Property(n => n.Titulo).HasColumnName("titulo").HasMaxLength(Notificacion.LargoMaximoTitulo).IsRequired();
        builder.Property(n => n.Texto).HasColumnName("texto").HasMaxLength(Notificacion.LargoMaximoTexto).IsRequired();
        builder.Property(n => n.Enlace).HasColumnName("enlace").HasMaxLength(Notificacion.LargoMaximoEnlace).IsRequired();
        builder.Property(n => n.EntidadId).HasColumnName("entidad_id");
        builder.Property(n => n.CreadaEn).HasColumnName("creada_en");
        builder.Property(n => n.LeidaEn).HasColumnName("leida_en");

        // Listado del usuario, más nuevas primero (el local va primero por el filtro global).
        builder.HasIndex(n => new { n.LocalId, n.UsuarioId, n.CreadaEn });

        // Mismas columnas, solo las no leídas: el contador y "soloNoLeidas" recorren únicamente esas filas.
        builder.HasIndex(n => new { n.LocalId, n.UsuarioId, n.CreadaEn }, IndiceNoLeidas)
            .HasFilter("leida_en IS NULL");
    }
}
