using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

internal sealed class CuentaDeDineroConfiguration : IEntityTypeConfiguration<CuentaDeDinero>
{
    public void Configure(EntityTypeBuilder<CuentaDeDinero> builder)
    {
        builder.ToTable("cuentas_dinero");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.LocalId).HasColumnName("local_id");
        builder.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(60).IsRequired();
        builder.Property(x => x.Codigo).HasColumnName("codigo").HasMaxLength(40).IsRequired();
        builder.Property(x => x.Activa).HasColumnName("activa");
        builder.Property(x => x.EsEfectivo).HasColumnName("es_efectivo");
        builder.HasIndex(x => new { x.LocalId, x.Codigo }).IsUnique().HasDatabaseName("IX_cuentas_dinero_local_id_codigo");
        builder.HasOne<Local>().WithMany().HasForeignKey(x => x.LocalId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CuentaMetodoDePagoConfiguration : IEntityTypeConfiguration<CuentaMetodoDePago>
{
    public void Configure(EntityTypeBuilder<CuentaMetodoDePago> builder)
    {
        builder.ToTable("cuentas_metodos_pago");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.LocalId).HasColumnName("local_id");
        builder.Property(x => x.MetodoPago).HasColumnName("metodo_pago").HasMaxLength(40).IsRequired();
        builder.Property(x => x.CuentaId).HasColumnName("cuenta_id");
        builder.HasIndex(x => new { x.LocalId, x.MetodoPago }).IsUnique().HasDatabaseName("IX_cuentas_metodos_pago_local_id_metodo");
        builder.HasOne<Local>().WithMany().HasForeignKey(x => x.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CuentaDeDinero>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MovimientoDeDineroConfiguration : IEntityTypeConfiguration<MovimientoDeDinero>
{
    public const string IndiceUnicoOrigen = "IX_movimientos_dinero_origen_unico";

    public void Configure(EntityTypeBuilder<MovimientoDeDinero> builder)
    {
        builder.ToTable("movimientos_dinero", t =>
        {
            t.HasCheckConstraint("CK_movimientos_dinero_monto", "monto > 0");
            t.HasCheckConstraint("CK_movimientos_dinero_tipo", "tipo IN ('ingreso','egreso','transferencia','ajuste_cierre')");
            t.HasCheckConstraint(
                "CK_movimientos_dinero_origen",
                "origen IN ('reparacion','sena','venta_celular','mostrador','pedido_web','compra','gasto','retiro','transferencia','cierre')");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.LocalId).HasColumnName("local_id");
        builder.Property(x => x.CuentaId).HasColumnName("cuenta_id");
        builder.Property(x => x.Fecha).HasColumnName("fecha");
        builder.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(30).IsRequired();
        builder.Property(x => x.Categoria).HasColumnName("categoria").HasMaxLength(60).IsRequired();
        builder.Property(x => x.Monto).HasColumnName("monto").HasPrecision(18, 2);
        builder.Property(x => x.Origen).HasColumnName("origen").HasMaxLength(30).IsRequired();
        builder.Property(x => x.OrigenId).HasColumnName("origen_id");
        builder.Property(x => x.Descripcion).HasColumnName("descripcion").HasMaxLength(300);
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en");
        builder.Property(x => x.CajaId).HasColumnName("caja_id");
        builder.Ignore(x => x.EfectoSobreSaldo);

        // Libro único: el mismo cobro (origen, id del origen, tipo) nunca se registra dos veces. Sin local_id: los ids de
        // origen son únicos en toda la base, y así la carga histórica de la migración puede usar ON CONFLICT sobre él.
        builder.HasIndex(x => new { x.Origen, x.OrigenId, x.Tipo })
            .IsUnique()
            .HasDatabaseName(IndiceUnicoOrigen);
        builder.HasIndex(x => new { x.LocalId, x.Fecha });
        builder.HasIndex(x => new { x.LocalId, x.CuentaId, x.Fecha });
        builder.HasIndex(x => x.CajaId);

        builder.HasOne<Local>().WithMany().HasForeignKey(x => x.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CuentaDeDinero>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CajaDiaria>().WithMany().HasForeignKey(x => x.CajaId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CajaDiariaConfiguration : IEntityTypeConfiguration<CajaDiaria>
{
    /// <summary>Una sola caja abierta por local: su violación es 409 <c>caja_ya_abierta</c>.</summary>
    public const string IndiceUnaAbiertaPorLocal = "IX_cajas_diarias_una_abierta_por_local";

    public void Configure(EntityTypeBuilder<CajaDiaria> builder)
    {
        builder.ToTable("cajas_diarias", t =>
        {
            t.HasCheckConstraint("CK_cajas_diarias_estado", "estado IN ('abierta','cerrada')");
            t.HasCheckConstraint("CK_cajas_diarias_efectivo_inicial", "efectivo_inicial >= 0");
            t.HasCheckConstraint("CK_cajas_diarias_efectivo_contado", "efectivo_contado IS NULL OR efectivo_contado >= 0");
            t.HasCheckConstraint(
                "CK_cajas_diarias_cierre",
                "(estado = 'abierta' AND cerrada_en IS NULL AND efectivo_contado IS NULL AND esperado IS NULL AND diferencia IS NULL)"
                + " OR (estado = 'cerrada' AND cerrada_en IS NOT NULL AND efectivo_contado IS NOT NULL AND esperado IS NOT NULL"
                + " AND diferencia IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.LocalId).HasColumnName("local_id");
        builder.Property(x => x.CuentaId).HasColumnName("cuenta_id");
        builder.Property(x => x.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        builder.Property(x => x.AbiertaEn).HasColumnName("abierta_en");
        builder.Property(x => x.AbiertaPorUsuarioId).HasColumnName("abierta_por");
        builder.Property(x => x.EfectivoInicial).HasColumnName("efectivo_inicial").HasPrecision(18, 2);
        builder.Property(x => x.CerradaEn).HasColumnName("cerrada_en");
        builder.Property(x => x.CerradaPorUsuarioId).HasColumnName("cerrada_por");
        builder.Property(x => x.EfectivoContado).HasColumnName("efectivo_contado").HasPrecision(18, 2);
        builder.Property(x => x.Esperado).HasColumnName("esperado").HasPrecision(18, 2);
        builder.Property(x => x.Diferencia).HasColumnName("diferencia").HasPrecision(18, 2);
        builder.Property(x => x.NotaCierre).HasColumnName("nota_cierre").HasMaxLength(300);
        builder.Ignore(x => x.EstaAbierta);

        builder.HasIndex(x => x.LocalId)
            .IsUnique()
            .HasFilter("estado = 'abierta'")
            .HasDatabaseName(IndiceUnaAbiertaPorLocal);
        builder.HasIndex(x => new { x.LocalId, x.AbiertaEn });
        builder.HasIndex(x => new { x.LocalId, x.CerradaEn });

        builder.HasOne<Local>().WithMany().HasForeignKey(x => x.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CuentaDeDinero>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
    }
}
