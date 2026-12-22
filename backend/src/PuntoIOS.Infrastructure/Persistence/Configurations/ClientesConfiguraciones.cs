using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

internal sealed class LocalConfiguration : IEntityTypeConfiguration<Local>
{
    public void Configure(EntityTypeBuilder<Local> builder)
    {
        builder.ToTable("locales", t =>
        {
            t.HasCheckConstraint(
                "CK_locales_porcentaje_sena_reserva",
                $"porcentaje_sena_reserva >= {Local.PorcentajeSenaMinimo} AND porcentaje_sena_reserva <= {Local.PorcentajeSenaMaximo}");
            t.HasCheckConstraint(
                "CK_locales_horas_de_reserva",
                $"horas_de_reserva >= {Local.HorasDeReservaMinimas} AND horas_de_reserva <= {Local.HorasDeReservaMaximas}");
        });
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(l => l.Nombre).HasColumnName("nombre").HasMaxLength(100).IsRequired();

        // Ajustes de reservas de celulares (Fase 9). El valor por defecto de la columna completa el local que ya existe.
        builder.Property(l => l.PorcentajeSenaReserva).HasColumnName("porcentaje_sena_reserva")
            .HasDefaultValue(Local.PorcentajeSenaPorDefecto);
        builder.Property(l => l.HorasDeReserva).HasColumnName("horas_de_reserva")
            .HasDefaultValue(Local.HorasDeReservaPorDefecto);

        // Datos bancarios para cobrar por transferencia: vacíos hasta que el dueño los carga desde el panel.
        builder.Property(l => l.TransferenciaAlias).HasColumnName("transferencia_alias")
            .HasMaxLength(DatosParaTransferir.LargoMaximoAlias);
        builder.Property(l => l.TransferenciaCbu).HasColumnName("transferencia_cbu").HasMaxLength(DatosParaTransferir.LargoCbu);
        builder.Property(l => l.TransferenciaTitular).HasColumnName("transferencia_titular")
            .HasMaxLength(DatosParaTransferir.LargoMaximoTitular);
        builder.Property(l => l.TransferenciaBanco).HasColumnName("transferencia_banco")
            .HasMaxLength(DatosParaTransferir.LargoMaximoBanco);
        builder.Property(l => l.TransferenciaCuit).HasColumnName("transferencia_cuit").HasMaxLength(DatosParaTransferir.LargoCuit);
        builder.Ignore(l => l.DatosParaTransferir);

        builder.HasData(new Local(LocalesDeSistema.PrincipalId, LocalesDeSistema.PrincipalNombre));
    }
}

internal sealed class ClienteConfiguration : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> builder)
    {
        builder.ToTable("clientes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.LocalId).HasColumnName("local_id");
        builder.Property(c => c.Nombre).HasColumnName("nombre").HasMaxLength(Cliente.LargoMaximoNombre).IsRequired();
        builder.Property(c => c.Apellido).HasColumnName("apellido").HasMaxLength(Cliente.LargoMaximoNombre).IsRequired();
        builder.Property(c => c.Telefono).HasColumnName("telefono").HasMaxLength(50).IsRequired();
        builder.Property(c => c.TelefonoNormalizado).HasColumnName("telefono_normalizado").HasMaxLength(20).IsRequired();
        builder.Property(c => c.Email).HasColumnName("email").HasMaxLength(Cliente.LargoMaximoEmail);
        builder.Property(c => c.Direccion).HasColumnName("direccion").HasMaxLength(Cliente.LargoMaximoDireccion);
        builder.Property(c => c.Observaciones).HasColumnName("observaciones").HasMaxLength(Cliente.LargoMaximoObservaciones);
        builder.Property(c => c.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(c => c.CreadoEn).HasColumnName("creado_en");
        builder.Property(c => c.CodigoSeguimientoHuella).HasColumnName("codigo_seguimiento_huella").HasMaxLength(64);
        builder.Property(c => c.CodigoSeguimientoCifrado).HasColumnName("codigo_seguimiento_cifrado").HasMaxLength(500);
        builder.Property(c => c.CodigoSeguimientoGeneradoEn).HasColumnName("codigo_seguimiento_generado_en");

        // Ficha anulada (S23.8b): no se borra; queda reemplazada por otra ficha del mismo local.
        builder.Property(c => c.AnuladaEn).HasColumnName("anulada_en");
        builder.Property(c => c.AnuladaPorUsuarioId).HasColumnName("anulada_por_usuario_id");
        builder.Property(c => c.ReemplazadaPorClienteId).HasColumnName("reemplazada_por_cliente_id");
        builder.Ignore(c => c.EstaAnulada);

        // El portal busca al cliente por la huella del código: única en todo el sistema.
        builder.HasIndex(c => c.CodigoSeguimientoHuella)
            .IsUnique()
            .HasFilter("codigo_seguimiento_huella IS NOT NULL");

        // Un teléfono puede repetirse a propósito (familiares), por eso el índice no es único.
        builder.HasIndex(c => new { c.LocalId, c.TelefonoNormalizado });
        builder.HasIndex(c => new { c.LocalId, c.Apellido, c.Nombre });

        builder.HasOne<Local>().WithMany().HasForeignKey(c => c.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.ReemplazadaPorClienteId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DispositivoConfiguration : IEntityTypeConfiguration<Dispositivo>
{
    public void Configure(EntityTypeBuilder<Dispositivo> builder)
    {
        builder.ToTable("dispositivos");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(d => d.LocalId).HasColumnName("local_id");
        builder.Property(d => d.ClienteId).HasColumnName("cliente_id");
        builder.Property(d => d.Marca).HasColumnName("marca").HasMaxLength(Dispositivo.LargoMaximoMarca).IsRequired();
        builder.Property(d => d.Modelo).HasColumnName("modelo").HasMaxLength(Dispositivo.LargoMaximoModelo).IsRequired();
        builder.Property(d => d.Almacenamiento).HasColumnName("almacenamiento").HasMaxLength(Dispositivo.LargoMaximoAlmacenamiento);
        builder.Property(d => d.Color).HasColumnName("color").HasMaxLength(Dispositivo.LargoMaximoColor);
        builder.Property(d => d.ImeiSerie).HasColumnName("imei_serie").HasMaxLength(Dispositivo.MaximoCaracteresImei);
        builder.Property(d => d.Observaciones).HasColumnName("observaciones").HasMaxLength(Dispositivo.LargoMaximoObservaciones);
        builder.Property(d => d.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(d => d.CreadoEn).HasColumnName("creado_en");
        builder.Ignore(d => d.ImeiSerieEnmascarado);

        // Un IMEI no puede repetirse dentro del local: la base lo garantiza aunque dos personas carguen a la vez.
        builder.HasIndex(d => new { d.LocalId, d.ImeiSerie })
            .IsUnique()
            .HasFilter("imei_serie IS NOT NULL");
        builder.HasIndex(d => new { d.LocalId, d.ClienteId });

        builder.HasOne<Local>().WithMany().HasForeignKey(d => d.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(d => d.ClienteId).OnDelete(DeleteBehavior.Restrict);
    }
}
