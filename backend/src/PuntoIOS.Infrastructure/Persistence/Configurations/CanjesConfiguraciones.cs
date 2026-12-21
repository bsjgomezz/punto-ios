using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Canjes;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Solicitudes de canje (plan canje), por local, con filtro global. Las imágenes y las ofertas se guardan como JSON en la
/// misma fila (como los ítems de los pedidos). El celular de interés es una referencia informativa sin clave foránea: su
/// nombre queda copiado.
/// </summary>
internal sealed class SolicitudDeCanjeConfiguration : IEntityTypeConfiguration<SolicitudDeCanje>
{
    /// <summary>Secuencia de los números de canje (<c>CAN-000001</c>, …).</summary>
    public const string SecuenciaNumero = "canjes_numero_seq";

    /// <summary>Índice único del número por local.</summary>
    public const string IndiceNumero = "IX_solicitudes_canje_local_id_numero";

    public void Configure(EntityTypeBuilder<SolicitudDeCanje> builder)
    {
        builder.ToTable("solicitudes_canje", t =>
        {
            t.HasCheckConstraint(
                "CK_solicitudes_canje_estado",
                "estado IN ('nueva', 'cotizada', 'aceptada', 'rechazada', 'cerrada', 'cancelada')");
            t.HasCheckConstraint(
                "CK_solicitudes_canje_porcentaje_bateria", "porcentaje_bateria >= 0 AND porcentaje_bateria <= 100");
        });
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(s => s.LocalId).HasColumnName("local_id");
        builder.Property(s => s.Numero).HasColumnName("numero").HasMaxLength(SolicitudDeCanje.LargoMaximoNumero).IsRequired();
        builder.Property(s => s.CuentaClienteId).HasColumnName("cuenta_cliente_id");
        builder.Property(s => s.ClienteId).HasColumnName("cliente_id");
        builder.Property(s => s.NombreCliente).HasColumnName("nombre_cliente")
            .HasMaxLength(SolicitudDeCanje.LargoMaximoNombreCliente).IsRequired();
        builder.Property(s => s.TelefonoCliente).HasColumnName("telefono_cliente")
            .HasMaxLength(CuentaCliente.LargoMaximoTelefono).IsRequired();
        builder.Property(s => s.CelularInteresId).HasColumnName("celular_interes_id");
        builder.Property(s => s.CelularInteresNombre).HasColumnName("celular_interes_nombre")
            .HasMaxLength(SolicitudDeCanje.LargoMaximoCelularInteresNombre);
        builder.Property(s => s.Modelo).HasColumnName("modelo").HasMaxLength(50).IsRequired();
        builder.Property(s => s.Almacenamiento).HasColumnName("almacenamiento").HasMaxLength(20).IsRequired();
        builder.Property(s => s.PorcentajeBateria).HasColumnName("porcentaje_bateria");
        builder.Property(s => s.Imei).HasColumnName("imei").HasMaxLength(SolicitudDeCanje.LargoImei).IsRequired();
        builder.Property(s => s.SinHistorialDePiezas).HasColumnName("sin_historial_de_piezas");
        builder.Property(s => s.Comentario).HasColumnName("comentario").HasMaxLength(SolicitudDeCanje.LargoMaximoComentario);
        builder.Property(s => s.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        builder.Property(s => s.PlazoVigenteHasta).HasColumnName("plazo_vigente_hasta");
        builder.Property(s => s.MotivoCierre).HasColumnName("motivo_cierre").HasMaxLength(20);
        builder.Property(s => s.NotaCierre).HasColumnName("nota_cierre").HasMaxLength(SolicitudDeCanje.LargoMaximoNota);
        builder.Property(s => s.CerradaEn).HasColumnName("cerrada_en");
        builder.Property(s => s.CerradaPorUsuarioId).HasColumnName("cerrada_por_usuario_id");
        builder.Property(s => s.CanceladaEn).HasColumnName("cancelada_en");
        builder.Property(s => s.CreadaEn).HasColumnName("creada_en");
        builder.Property(s => s.ActualizadaEn).HasColumnName("actualizada_en");
        builder.Property(s => s.TextoBusqueda).HasColumnName("texto_busqueda")
            .HasMaxLength(SolicitudDeCanje.LargoMaximoTextoBusqueda).IsRequired();
        builder.Ignore(s => s.OfertaVigente);
        builder.Ignore(s => s.ModeloNombre);
        builder.OwnsMany(s => s.Imagenes, imagenes => imagenes.ToJson("imagenes"));

        // Pesos con 2 decimales, como el resto de los montos.
        builder.OwnsMany(s => s.Ofertas, ofertas =>
        {
            ofertas.ToJson("ofertas");
            ofertas.Property(o => o.Monto).HasPrecision(12, 2);
        });

        builder.HasIndex(s => new { s.LocalId, s.Numero }).IsUnique().HasDatabaseName(IndiceNumero);
        builder.HasIndex(s => new { s.LocalId, s.Estado, s.ActualizadaEn });
        builder.HasIndex(s => new { s.CuentaClienteId, s.CreadaEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(s => s.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CuentaCliente>().WithMany().HasForeignKey(s => s.CuentaClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(s => s.ClienteId).OnDelete(DeleteBehavior.Restrict);
    }
}
