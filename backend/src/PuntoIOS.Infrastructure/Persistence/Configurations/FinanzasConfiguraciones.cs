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

    /// <summary>El orden del libro: la comparten los movimientos y los conteos de efectivo.</summary>
    public const string SecuenciaOrden = "movimientos_dinero_orden_seq";

    public void Configure(EntityTypeBuilder<MovimientoDeDinero> builder)
    {
        builder.ToTable("movimientos_dinero", t =>
        {
            t.HasCheckConstraint("CK_movimientos_dinero_monto", "monto > 0");
            t.HasCheckConstraint("CK_movimientos_dinero_tipo", "tipo IN ('ingreso','egreso','transferencia','ajuste_cierre')");
            t.HasCheckConstraint(
                "CK_movimientos_dinero_origen",
                "origen IN ('reparacion','sena','venta_celular','mostrador','pedido_web','compra','gasto','retiro','transferencia','cierre','efectivo_inicial','compra_celular','arreglo_celular')");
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
        builder.Property(x => x.Orden).HasColumnName("orden").HasDefaultValueSql($"nextval('{SecuenciaOrden}')");
        builder.Ignore(x => x.EfectoSobreSaldo);

        // Libro único: el mismo cobro (origen, id del origen, tipo) nunca se registra dos veces. Sin local_id: los ids de
        // origen son únicos en toda la base, y así la carga histórica de la migración puede usar ON CONFLICT sobre él.
        builder.HasIndex(x => new { x.Origen, x.OrigenId, x.Tipo })
            .IsUnique()
            .HasDatabaseName(IndiceUnicoOrigen);
        builder.HasIndex(x => new { x.LocalId, x.Fecha });
        builder.HasIndex(x => new { x.LocalId, x.CuentaId, x.Fecha });
        // Lo que entró y salió de una cuenta desde un conteo.
        builder.HasIndex(x => new { x.CuentaId, x.Orden });

        builder.HasOne<Local>().WithMany().HasForeignKey(x => x.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CuentaDeDinero>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ConteoDeEfectivoConfiguration : IEntityTypeConfiguration<ConteoDeEfectivo>
{
    public void Configure(EntityTypeBuilder<ConteoDeEfectivo> builder)
    {
        builder.ToTable("conteos_de_efectivo", t =>
        {
            t.HasCheckConstraint("CK_conteos_de_efectivo_contado", "contado >= 0");
            t.HasCheckConstraint("CK_conteos_de_efectivo_diferencia", "diferencia = contado - esperado");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.LocalId).HasColumnName("local_id");
        builder.Property(x => x.CuentaId).HasColumnName("cuenta_id");
        builder.Property(x => x.Orden).HasColumnName("orden")
            .HasDefaultValueSql($"nextval('{MovimientoDeDineroConfiguration.SecuenciaOrden}')");
        builder.Property(x => x.Esperado).HasColumnName("esperado").HasPrecision(18, 2);
        builder.Property(x => x.Contado).HasColumnName("contado").HasPrecision(18, 2);
        builder.Property(x => x.Diferencia).HasColumnName("diferencia").HasPrecision(18, 2);
        builder.Property(x => x.EsInicial).HasColumnName("es_inicial");
        builder.Property(x => x.Nota).HasColumnName("nota").HasMaxLength(ConteoDeEfectivo.LargoMaximoNota);
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id");
        builder.Property(x => x.Fecha).HasColumnName("fecha");

        builder.HasIndex(x => new { x.CuentaId, x.Orden });
        builder.HasIndex(x => new { x.LocalId, x.Orden });
        // Un solo punto de partida por cuenta.
        builder.HasIndex(x => x.CuentaId)
            .IsUnique()
            .HasFilter("es_inicial")
            .HasDatabaseName("IX_conteos_de_efectivo_un_inicial_por_cuenta");

        builder.HasOne<Local>().WithMany().HasForeignKey(x => x.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CuentaDeDinero>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.Restrict);
    }
}
