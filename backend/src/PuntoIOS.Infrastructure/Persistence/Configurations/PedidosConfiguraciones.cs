using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Pedidos de la tienda (S23.10), por local, con filtro global. Los ítems son una copia que no cambia: se guardan como
/// JSON en la misma fila (como los ítems del presupuesto), igual que los comprobantes de pago, en el orden en que se subieron.
/// Los celulares van en su propia columna JSON, aparte de los ítems; una fila en null se lee como lista vacía.
/// </summary>
internal sealed class PedidoDeTiendaConfiguration : IEntityTypeConfiguration<PedidoDeTienda>
{
    /// <summary>Secuencia de los números de pedido (<c>PED-000001</c>, …).</summary>
    public const string SecuenciaNumero = "pedidos_numero_seq";

    /// <summary>Índice único del número por local.</summary>
    public const string IndiceNumero = "IX_pedidos_tienda_local_id_numero";

    public void Configure(EntityTypeBuilder<PedidoDeTienda> builder)
    {
        builder.ToTable("pedidos_tienda", t =>
        {
            t.HasCheckConstraint("CK_pedidos_tienda_total", "total >= 0");
            t.HasCheckConstraint(
                "CK_pedidos_tienda_estado", "estado IN ('pendiente', 'preparado', 'entregado', 'cancelado')");
            t.HasCheckConstraint("CK_pedidos_tienda_entrega", "entrega IN ('retiro', 'envio')");
            t.HasCheckConstraint("CK_pedidos_tienda_forma_de_pago", "forma_de_pago IN ('whatsapp', 'transferencia')");
            t.HasCheckConstraint(
                "CK_pedidos_tienda_estado_de_pago",
                "estado_de_pago IN ('sin_pagar', 'informado', 'pagado', 'rechazado', 'a_devolver', 'devuelto')");
            t.HasCheckConstraint(
                "CK_pedidos_tienda_medio_de_pago", "medio_de_pago IN ('transferencia', 'efectivo', 'otro')");
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(p => p.LocalId).HasColumnName("local_id");
        builder.Property(p => p.Numero).HasColumnName("numero").HasMaxLength(PedidoDeTienda.LargoMaximoNumero).IsRequired();
        builder.Property(p => p.CuentaClienteId).HasColumnName("cuenta_cliente_id");
        builder.Property(p => p.ClienteId).HasColumnName("cliente_id");
        builder.Property(p => p.NombreCliente).HasColumnName("nombre_cliente")
            .HasMaxLength(PedidoDeTienda.LargoMaximoNombreCliente).IsRequired();
        builder.Property(p => p.TelefonoCliente).HasColumnName("telefono_cliente")
            .HasMaxLength(CuentaCliente.LargoMaximoTelefono).IsRequired();
        builder.Property(p => p.LocalidadCliente).HasColumnName("localidad_cliente")
            .HasMaxLength(CuentaCliente.LargoMaximoLocalidad);
        builder.Property(p => p.ProvinciaCliente).HasColumnName("provincia_cliente").HasMaxLength(Provincias.LargoMaximoCodigo);
        builder.Property(p => p.Entrega).HasColumnName("entrega").HasMaxLength(20).IsRequired();
        builder.Property(p => p.Direccion).HasColumnName("direccion").HasMaxLength(PedidoDeTienda.LargoMaximoDireccion);
        builder.Property(p => p.Nota).HasColumnName("nota").HasMaxLength(PedidoDeTienda.LargoMaximoNota);
        builder.Property(p => p.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();

        // Pesos con 2 decimales, como el resto de los montos.
        builder.Property(p => p.Total).HasColumnName("total").HasPrecision(12, 2);
        builder.Property(p => p.TextoBusqueda).HasColumnName("texto_busqueda")
            .HasMaxLength(PedidoDeTienda.LargoMaximoTextoBusqueda).IsRequired();
        builder.Property(p => p.CreadoEn).HasColumnName("creado_en");
        builder.Property(p => p.VenceEn).HasColumnName("vence_en");
        builder.Property(p => p.PreparadoEn).HasColumnName("preparado_en");
        builder.Property(p => p.PreparadoPorUsuarioId).HasColumnName("preparado_por_usuario_id");
        builder.Property(p => p.EntregadoEn).HasColumnName("entregado_en");
        builder.Property(p => p.CobroId).HasColumnName("cobro_id");
        builder.Ignore(p => p.OrigenDelCobro);
        builder.Property(p => p.EntregadoPorUsuarioId).HasColumnName("entregado_por_usuario_id");
        builder.Property(p => p.CanceladoEn).HasColumnName("cancelado_en");
        builder.Property(p => p.CanceladoPor).HasColumnName("cancelado_por").HasMaxLength(20);
        builder.Property(p => p.CanceladoPorUsuarioId).HasColumnName("cancelado_por_usuario_id");
        builder.Property(p => p.MotivoCancelacion).HasColumnName("motivo_cancelacion")
            .HasMaxLength(PedidoDeTienda.LargoMaximoMotivo);

        // Pago por transferencia. Los valores por defecto completan los pedidos que ya existían.
        builder.Property(p => p.FormaDePago).HasColumnName("forma_de_pago").HasMaxLength(20).IsRequired()
            .HasDefaultValue(FormasDePago.Whatsapp);
        builder.Property(p => p.EstadoDePago).HasColumnName("estado_de_pago").HasMaxLength(20).IsRequired()
            .HasDefaultValue(EstadosDePago.SinPagar);
        builder.Property(p => p.MedioDePago).HasColumnName("medio_de_pago").HasMaxLength(20);
        builder.Property(p => p.PagadoEn).HasColumnName("pagado_en");
        builder.Property(p => p.PagoRegistradoPorUsuarioId).HasColumnName("pago_registrado_por_usuario_id");
        builder.Property(p => p.DevueltoEn).HasColumnName("devuelto_en");
        builder.Property(p => p.DevueltoPorUsuarioId).HasColumnName("devuelto_por_usuario_id");

        // Comprobantes que nadie revisó. En los pedidos que ya existían queda todo vacío: primero reciben el recordatorio.
        builder.Property(p => p.RecordatorioDeComprobanteEn).HasColumnName("recordatorio_de_comprobante_en");
        builder.Property(p => p.CelularesLiberadosEn).HasColumnName("celulares_liberados_en");
        builder.Property(p => p.CelularesSinApartar).HasColumnName("celulares_sin_apartar").IsRequired()
            .HasDefaultValueSql("'{}'::uuid[]");
        builder.Ignore(p => p.LeFaltaApartar);
        builder.Ignore(p => p.PagoEnCurso);
        builder.Ignore(p => p.EstaActivo);
        builder.Ignore(p => p.CantidadDeUnidades);
        builder.OwnsMany(p => p.Items, items => items.ToJson("items"));
        builder.OwnsMany(p => p.Comprobantes, comprobantes => comprobantes.ToJson("comprobantes"));
        builder.OwnsMany(p => p.Celulares, celulares => celulares.ToJson("celulares"));

        builder.HasIndex(p => new { p.LocalId, p.Numero }).IsUnique().HasDatabaseName(IndiceNumero);
        builder.HasIndex(p => new { p.LocalId, p.Estado, p.VenceEn });
        builder.HasIndex(p => new { p.LocalId, p.EstadoDePago });
        builder.HasIndex(p => new { p.CuentaClienteId, p.CreadoEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(p => p.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CuentaCliente>().WithMany().HasForeignKey(p => p.CuentaClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(p => p.ClienteId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>
/// Carrito de las cuentas de cliente (S23.10): una fila por cuenta y variante (índice único), cantidad de 1 a 10. Es de
/// la cuenta (sin local ni filtro global, como la cuenta); las variantes de otro local se ven "no disponibles".
/// </summary>
internal sealed class ItemDeCarritoConfiguration : IEntityTypeConfiguration<ItemDeCarrito>
{
    public const string IndiceCuentaVariante = "IX_items_carrito_cuenta_cliente_id_variante_id";

    public void Configure(EntityTypeBuilder<ItemDeCarrito> builder)
    {
        builder.ToTable("items_carrito", t =>
            t.HasCheckConstraint("CK_items_carrito_cantidad", $"cantidad >= 1 AND cantidad <= {ItemDeCarrito.CantidadMaxima}"));
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(i => i.CuentaClienteId).HasColumnName("cuenta_cliente_id");
        builder.Property(i => i.VarianteId).HasColumnName("variante_id");
        builder.Property(i => i.Cantidad).HasColumnName("cantidad");
        builder.Property(i => i.AgregadoEn).HasColumnName("agregado_en");

        builder.HasIndex(i => new { i.CuentaClienteId, i.VarianteId }).IsUnique().HasDatabaseName(IndiceCuentaVariante);
        builder.HasOne<CuentaCliente>().WithMany().HasForeignKey(i => i.CuentaClienteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<VarianteDeProducto>().WithMany().HasForeignKey(i => i.VarianteId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>
/// Celulares en el carrito de las cuentas de cliente: una fila por cuenta y celular (índice único), sin cantidad. Igual que
/// <see cref="ItemDeCarrito"/>, es de la cuenta (sin local ni filtro global) y no reserva nada.
/// </summary>
internal sealed class CelularDeCarritoConfiguration : IEntityTypeConfiguration<CelularDeCarrito>
{
    public const string IndiceCuentaCelular = "IX_celulares_carrito_cuenta_cliente_id_celular_id";

    public void Configure(EntityTypeBuilder<CelularDeCarrito> builder)
    {
        builder.ToTable("celulares_carrito");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.CuentaClienteId).HasColumnName("cuenta_cliente_id");
        builder.Property(c => c.CelularId).HasColumnName("celular_id");
        builder.Property(c => c.AgregadoEn).HasColumnName("agregado_en");

        builder.HasIndex(c => new { c.CuentaClienteId, c.CelularId }).IsUnique().HasDatabaseName(IndiceCuentaCelular);
        builder.HasOne<CuentaCliente>().WithMany().HasForeignKey(c => c.CuentaClienteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CelularEnVenta>().WithMany().HasForeignKey(c => c.CelularId).OnDelete(DeleteBehavior.Restrict);
    }
}
