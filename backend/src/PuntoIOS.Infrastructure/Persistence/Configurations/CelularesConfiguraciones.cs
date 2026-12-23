using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>Catálogo de celulares (módulo propio): fichas de celulares en venta, sus fotos y sus gastos de reacondicionamiento.</summary>
internal sealed class CelularEnVentaConfiguration : IEntityTypeConfiguration<CelularEnVenta>
{
    public const string IndiceImei = "IX_celulares_en_venta_local_id_imei";

    public void Configure(EntityTypeBuilder<CelularEnVenta> builder)
    {
        // Solo un celular reservado puede estar a nombre de un pedido de la tienda.
        builder.ToTable("celulares_en_venta", t =>
        {
            t.HasCheckConstraint(
                "CK_celulares_en_venta_reservado_por_pedido", "reservado_por_pedido_id IS NULL OR estado = 'reservado'");

            // Sin costo no hay pago, y nunca se puso más plata que lo que costó.
            t.HasCheckConstraint(
                "CK_celulares_en_venta_pago_compra",
                "pago_compra_forma IS NULL OR (pago_compra_forma IN ('efectivo', 'transferencia', 'pendiente', 'sin_plata') "
                + "AND costo_compra IS NOT NULL AND pago_compra_monto IS NOT NULL AND pago_compra_monto BETWEEN 0 AND costo_compra)");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.LocalId).HasColumnName("local_id");
        builder.Property(c => c.Marca).HasColumnName("marca").HasMaxLength(CelularEnVenta.LargoMaximoMarca).IsRequired();
        builder.Property(c => c.Modelo).HasColumnName("modelo").HasMaxLength(CelularEnVenta.LargoMaximoModelo).IsRequired();
        builder.Property(c => c.Almacenamiento).HasColumnName("almacenamiento")
            .HasMaxLength(CelularEnVenta.LargoMaximoAlmacenamiento).IsRequired();
        builder.Property(c => c.Color).HasColumnName("color").HasMaxLength(CelularEnVenta.LargoMaximoColor);
        builder.Property(c => c.EstadoFisico).HasColumnName("estado_fisico").HasMaxLength(20).IsRequired();
        builder.Property(c => c.SaludBateria).HasColumnName("salud_bateria");
        builder.Property(c => c.Imei).HasColumnName("imei").HasMaxLength(CelularEnVenta.LargoMaximoImei).IsRequired();
        builder.Property(c => c.Defectos).HasColumnName("defectos").HasMaxLength(CelularEnVenta.LargoMaximoDefectos);
        builder.Property(c => c.Accesorios).HasColumnName("accesorios").IsRequired();
        builder.Property(c => c.OtrosAccesorios).HasColumnName("otros_accesorios").HasMaxLength(CelularEnVenta.LargoMaximoOtrosAccesorios);

        // Pesos con 2 decimales, igual que los montos del presupuesto.
        builder.Property(c => c.PrecioVenta).HasColumnName("precio_venta").HasPrecision(12, 2);
        builder.Property(c => c.CostoCompra).HasColumnName("costo_compra").HasPrecision(12, 2);
        builder.Property(c => c.PagoCompraForma).HasColumnName("pago_compra_forma").HasMaxLength(20);
        builder.Property(c => c.PagoCompraMonto).HasColumnName("pago_compra_monto").HasPrecision(12, 2);
        builder.Property(c => c.PagoCompraMovimientoId).HasColumnName("pago_compra_movimiento_id");
        builder.Property(c => c.PagoCompraEn).HasColumnName("pago_compra_en");
        builder.Ignore(c => c.PagoCompra);
        builder.Property(c => c.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        builder.Property(c => c.ReservadoPorPedidoId).HasColumnName("reservado_por_pedido_id");
        builder.Property(c => c.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(c => c.CreadoEn).HasColumnName("creado_en");
        builder.Ignore(c => c.ImeiEnmascarado);
        builder.Ignore(c => c.NombreComercial);
        builder.Ignore(c => c.EsEditable);
        builder.Ignore(c => c.AdmiteCambiosDeCostos);

        // Un IMEI no puede repetirse en el local entre los celulares en stock: la base lo garantiza aunque dos personas carguen
        // a la vez. Un archivado y un vendido liberan su IMEI (al restaurarlo o anular su venta se vuelve a controlar).
        builder.HasIndex(c => new { c.LocalId, c.Imei })
            .IsUnique()
            .HasFilter("estado NOT IN ('archivado', 'vendido')")
            .HasDatabaseName(IndiceImei);
        builder.HasIndex(c => new { c.LocalId, c.Estado, c.CreadoEn });
        builder.HasIndex(c => c.ReservadoPorPedidoId);

        builder.HasOne<Local>().WithMany().HasForeignKey(c => c.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PedidoDeTienda>().WithMany().HasForeignKey(c => c.ReservadoPorPedidoId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FotoCelularConfiguration : IEntityTypeConfiguration<FotoCelular>
{
    public void Configure(EntityTypeBuilder<FotoCelular> builder)
    {
        builder.ToTable("fotos_celular");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(f => f.LocalId).HasColumnName("local_id");
        builder.Property(f => f.CelularId).HasColumnName("celular_id");
        builder.Property(f => f.Ruta).HasColumnName("ruta").HasMaxLength(300).IsRequired();
        builder.Property(f => f.TipoContenido).HasColumnName("tipo_contenido").HasMaxLength(50).IsRequired();
        builder.Property(f => f.Tamano).HasColumnName("tamano");
        builder.Property(f => f.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(f => f.CreadoEn).HasColumnName("creado_en");
        builder.Property(f => f.Orden).HasColumnName("orden");
        builder.Property(f => f.EliminadaEn).HasColumnName("eliminada_en");
        builder.Property(f => f.EliminadaPorUsuarioId).HasColumnName("eliminada_por_usuario_id");
        builder.Ignore(f => f.EstaEliminada);

        builder.HasIndex(f => new { f.LocalId, f.CelularId, f.CreadoEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(f => f.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CelularEnVenta>().WithMany().HasForeignKey(f => f.CelularId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Gastos de reacondicionamiento: solo se agregan o se borran (la auditoría del celular guarda los dos).</summary>
internal sealed class GastoReacondicionamientoConfiguration : IEntityTypeConfiguration<GastoReacondicionamiento>
{
    public void Configure(EntityTypeBuilder<GastoReacondicionamiento> builder)
    {
        builder.ToTable("gastos_reacondicionamiento", t => t.HasCheckConstraint(
            "CK_gastos_reacondicionamiento_pago",
            "pago_forma IS NULL OR (pago_forma IN ('efectivo', 'transferencia', 'pendiente', 'sin_plata') "
            + "AND pago_monto IS NOT NULL AND pago_monto BETWEEN 0 AND monto)"));
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(g => g.LocalId).HasColumnName("local_id");
        builder.Property(g => g.CelularId).HasColumnName("celular_id");
        builder.Property(g => g.Concepto).HasColumnName("concepto")
            .HasMaxLength(GastoReacondicionamiento.LargoMaximoConcepto).IsRequired();
        builder.Property(g => g.Monto).HasColumnName("monto").HasPrecision(12, 2);
        builder.Property(g => g.CreadoEn).HasColumnName("creado_en");
        builder.Property(g => g.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(g => g.PagoForma).HasColumnName("pago_forma").HasMaxLength(20);
        builder.Property(g => g.PagoMonto).HasColumnName("pago_monto").HasPrecision(12, 2);
        builder.Property(g => g.PagoMovimientoId).HasColumnName("pago_movimiento_id");
        builder.Property(g => g.PagoEn).HasColumnName("pago_en");
        builder.Ignore(g => g.Pago);

        builder.HasIndex(g => new { g.LocalId, g.CelularId });
        builder.HasOne<Local>().WithMany().HasForeignKey(g => g.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CelularEnVenta>().WithMany().HasForeignKey(g => g.CelularId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>
/// Reservas de celulares (Fase 9), por local con filtro global. Una sola reserva activa por celular: lo garantiza el índice
/// único filtrado <see cref="IndiceReservaActiva"/> aunque dos personas reserven a la vez.
/// </summary>
internal sealed class ReservaDeCelularConfiguration : IEntityTypeConfiguration<ReservaDeCelular>
{
    public const string IndiceReservaActiva = "IX_reservas_celular_celular_id_activa";

    public void Configure(EntityTypeBuilder<ReservaDeCelular> builder)
    {
        builder.ToTable("reservas_celular", t =>
        {
            t.HasCheckConstraint("CK_reservas_celular_monto_sena", "monto_sena > 0 AND monto_sena <= precio_acordado");
            t.HasCheckConstraint(
                "CK_reservas_celular_estado", "estado IN ('activa', 'convertida', 'vencida', 'cancelada')");
            t.HasCheckConstraint(
                "CK_reservas_celular_destino_sena",
                "destino_sena IN ('pendiente', 'por_decidir', 'devuelta', 'retenida', 'aplicada')");
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(r => r.LocalId).HasColumnName("local_id");
        builder.Property(r => r.CelularId).HasColumnName("celular_id");
        builder.Property(r => r.ClienteId).HasColumnName("cliente_id");

        // Pesos con 2 decimales, como el resto de los montos.
        builder.Property(r => r.PrecioAcordado).HasColumnName("precio_acordado").HasPrecision(12, 2);
        builder.Property(r => r.MontoSena).HasColumnName("monto_sena").HasPrecision(12, 2);
        builder.Property(r => r.MetodoPagoSena).HasColumnName("metodo_pago_sena").HasMaxLength(30).IsRequired();
        builder.Property(r => r.CreadaEn).HasColumnName("creada_en");
        builder.Property(r => r.CreadaPorUsuarioId).HasColumnName("creada_por_usuario_id");
        builder.Property(r => r.VenceEn).HasColumnName("vence_en");
        builder.Property(r => r.Nota).HasColumnName("nota").HasMaxLength(ReservaDeCelular.LargoMaximoNota);
        builder.Property(r => r.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        builder.Property(r => r.DestinoSena).HasColumnName("destino_sena").HasMaxLength(20).IsRequired();
        builder.Property(r => r.CanceladaEn).HasColumnName("cancelada_en");
        builder.Property(r => r.CanceladaPorUsuarioId).HasColumnName("cancelada_por_usuario_id");
        builder.Property(r => r.MotivoCancelacion).HasColumnName("motivo_cancelacion")
            .HasMaxLength(ReservaDeCelular.LargoMaximoMotivo);
        builder.Property(r => r.VencidaEn).HasColumnName("vencida_en");
        builder.Property(r => r.ConvertidaEn).HasColumnName("convertida_en");
        builder.Property(r => r.DecididaEn).HasColumnName("decidida_en");
        builder.Property(r => r.DecididaPorUsuarioId).HasColumnName("decidida_por_usuario_id");
        builder.Ignore(r => r.EstaActiva);

        builder.HasIndex(r => r.CelularId)
            .IsUnique()
            .HasFilter("estado = 'activa'")
            .HasDatabaseName(IndiceReservaActiva);
        builder.HasIndex(r => new { r.LocalId, r.Estado, r.VenceEn });
        builder.HasIndex(r => new { r.LocalId, r.DestinoSena });
        builder.HasIndex(r => new { r.CelularId, r.CreadaEn });
        builder.HasIndex(r => r.ClienteId);

        builder.HasOne<Local>().WithMany().HasForeignKey(r => r.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CelularEnVenta>().WithMany().HasForeignKey(r => r.CelularId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(r => r.ClienteId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>
/// Ventas de celulares (Fase 9), por local con filtro global. Una sin anular por celular (índice único parcial). La Fase 11 (finanzas) va a
/// leer esta tabla: la seña aplicada no es ingreso nuevo, el saldo sí.
/// </summary>
internal sealed class VentaDeCelularConfiguration : IEntityTypeConfiguration<VentaDeCelular>
{
    public void Configure(EntityTypeBuilder<VentaDeCelular> builder)
    {
        builder.ToTable("ventas_celular", t =>
        {
            t.HasCheckConstraint("CK_ventas_celular_precio_final", "precio_final > 0");
            t.HasCheckConstraint("CK_ventas_celular_saldo", "saldo >= 0 AND saldo = precio_final - sena_aplicada");
            t.HasCheckConstraint("CK_ventas_celular_sena_aplicada", "sena_aplicada >= 0");

            // Una venta sale de una reserva con seña, de un pedido de la tienda o de una venta de mostrador: de una sola.
            t.HasCheckConstraint("CK_ventas_celular_un_origen", "num_nonnulls(reserva_id, pedido_id, venta_mostrador_id) <= 1");
        });
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(v => v.LocalId).HasColumnName("local_id");
        builder.Property(v => v.CelularId).HasColumnName("celular_id");
        builder.Property(v => v.ClienteId).HasColumnName("cliente_id");
        builder.Property(v => v.ReservaId).HasColumnName("reserva_id");
        builder.Property(v => v.PedidoId).HasColumnName("pedido_id");
        builder.Property(v => v.VentaMostradorId).HasColumnName("venta_mostrador_id");
        builder.Property(v => v.PrecioFinal).HasColumnName("precio_final").HasPrecision(12, 2);
        builder.Property(v => v.SenaAplicada).HasColumnName("sena_aplicada").HasPrecision(12, 2);
        builder.Property(v => v.Saldo).HasColumnName("saldo").HasPrecision(12, 2);
        builder.Property(v => v.MetodoPagoSaldo).HasColumnName("metodo_pago_saldo").HasMaxLength(30);
        builder.Property(v => v.Garantia).HasColumnName("garantia").HasMaxLength(20).IsRequired();
        builder.Property(v => v.GarantiaDias).HasColumnName("garantia_dias");
        builder.Property(v => v.GarantiaVenceEn).HasColumnName("garantia_vence_en");

        // El costo y la ganancia pueden ser grandes o negativos: numeric(14,2) para no desbordar con los gastos.
        builder.Property(v => v.CostoTotalSnapshot).HasColumnName("costo_total_snapshot").HasPrecision(14, 2);
        builder.Property(v => v.GananciaSnapshot).HasColumnName("ganancia_snapshot").HasPrecision(14, 2);
        builder.Property(v => v.VendidaEn).HasColumnName("vendida_en");
        builder.Property(v => v.VendidaPorUsuarioId).HasColumnName("vendida_por_usuario_id");

        builder.Property(v => v.AnuladaEn).HasColumnName("anulada_en");
        builder.Ignore(v => v.EstaAnulada);

        builder.HasIndex(v => v.CelularId).IsUnique().HasFilter("anulada_en IS NULL");
        builder.HasIndex(v => new { v.LocalId, v.VendidaEn });

        // Una sola venta vigente por reserva: al deshacerla, la reserva se puede vender de nuevo.
        builder.HasIndex(v => v.ReservaId).IsUnique().HasFilter("reserva_id IS NOT NULL AND anulada_en IS NULL");
        builder.HasIndex(v => v.ClienteId);
        builder.HasIndex(v => v.PedidoId);
        builder.HasIndex(v => v.VentaMostradorId);

        builder.HasOne<Local>().WithMany().HasForeignKey(v => v.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CelularEnVenta>().WithMany().HasForeignKey(v => v.CelularId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(v => v.ClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReservaDeCelular>().WithMany().HasForeignKey(v => v.ReservaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PedidoDeTienda>().WithMany().HasForeignKey(v => v.PedidoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VentaDeMostrador>().WithMany().HasForeignKey(v => v.VentaMostradorId).OnDelete(DeleteBehavior.Restrict);
    }
}
