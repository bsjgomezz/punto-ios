using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

internal sealed class ProveedorConfiguration : IEntityTypeConfiguration<Proveedor>
{
    public void Configure(EntityTypeBuilder<Proveedor> builder)
    {
        builder.ToTable("proveedores");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(p => p.LocalId).HasColumnName("local_id");
        builder.Property(p => p.Nombre).HasColumnName("nombre").HasMaxLength(Proveedor.LargoMaximoNombre).IsRequired();

        // Sin tildes ni mayúsculas nunca es más largo que el nombre; el margen es por las letras que se descomponen raro.
        builder.Property(p => p.NombreNormalizado)
            .HasColumnName("nombre_normalizado")
            .HasMaxLength(Proveedor.LargoMaximoNombre * 2)
            .IsRequired();
        builder.Property(p => p.Telefono).HasColumnName("telefono").HasMaxLength(Proveedor.LargoMaximoTelefono);
        builder.Property(p => p.Nota).HasColumnName("nota").HasMaxLength(Proveedor.LargoMaximoNota);

        // Baja lógica (S29b). La migración crea la columna con valor por defecto true para los proveedores que ya existían;
        // la app siempre escribe el valor (todo proveedor nace activo).
        builder.Property(p => p.Activo).HasColumnName("activo");
        builder.Property(p => p.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(p => p.CreadoEn).HasColumnName("creado_en");

        // El mismo proveedor no se carga dos veces en el local, aunque se escriba distinto (también frena altas simultáneas).
        builder.HasIndex(p => new { p.LocalId, p.NombreNormalizado }).IsUnique();

        builder.HasOne<Local>().WithMany().HasForeignKey(p => p.LocalId).OnDelete(DeleteBehavior.Restrict);
    }
}
