using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>Tienda de accesorios (S23.9): productos, sus variantes con stock, los movimientos de stock y las fotos.</summary>
internal sealed class ProductoConfiguration : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> builder)
    {
        builder.ToTable("productos");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(p => p.LocalId).HasColumnName("local_id");
        builder.Property(p => p.Tipo).HasColumnName("tipo").HasMaxLength(20).IsRequired();
        builder.Property(p => p.Nombre).HasColumnName("nombre").HasMaxLength(Producto.LargoMaximoNombre).IsRequired();
        builder.Property(p => p.Marca).HasColumnName("marca").HasMaxLength(Producto.LargoMaximoMarca);
        builder.Property(p => p.Descripcion).HasColumnName("descripcion").HasMaxLength(Producto.LargoMaximoDescripcion);

        // text[]: la tienda filtra por modelo con "= ANY" y "cardinality(...) = 0" (universales).
        builder.Property(p => p.ModelosCompatibles).HasColumnName("modelos_compatibles").IsRequired();
        builder.Property(p => p.TextoBusqueda).HasColumnName("texto_busqueda")
            .HasMaxLength(Producto.LargoMaximoTextoBusqueda).IsRequired();
        builder.Property(p => p.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        builder.Property(p => p.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(p => p.CreadoEn).HasColumnName("creado_en");
        builder.Ignore(p => p.EsEditable);
        builder.Ignore(p => p.EsUniversal);
        builder.Ignore(p => p.PuedeQuedarSinVariantesActivas);

        builder.HasIndex(p => new { p.LocalId, p.Estado, p.CreadoEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(p => p.LocalId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class VarianteDeProductoConfiguration : IEntityTypeConfiguration<VarianteDeProducto>
{
    /// <summary>Secuencia de los SKU generados (<c>ACC-000001</c>, …).</summary>
    public const string SecuenciaSku = "variantes_producto_sku_seq";

    /// <summary>Índice único del SKU por local: su violación se traduce a <c>ConflictoDeSkuException</c>.</summary>
    public const string IndiceSku = "IX_variantes_producto_local_id_sku";

    public void Configure(EntityTypeBuilder<VarianteDeProducto> builder)
    {
        // El stock nunca queda negativo y lo reservado en pedidos (S23.10) nunca pasa del stock: además del control del
        // caso de uso (con la fila bloqueada), lo garantiza la base.
        builder.ToTable("variantes_producto", t =>
        {
            t.HasCheckConstraint("CK_variantes_producto_stock_actual", "stock_actual >= 0");
            t.HasCheckConstraint(
                "CK_variantes_producto_stock_reservado", "stock_reservado >= 0 AND stock_reservado <= stock_actual");
        });
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(v => v.LocalId).HasColumnName("local_id");
        builder.Property(v => v.ProductoId).HasColumnName("producto_id");
        builder.Property(v => v.Nombre).HasColumnName("nombre").HasMaxLength(VarianteDeProducto.LargoMaximoNombre).IsRequired();
        builder.Property(v => v.Sku).HasColumnName("sku").HasMaxLength(VarianteDeProducto.LargoMaximoSku).IsRequired();

        // Pesos con 2 decimales, igual que los montos del presupuesto y de los celulares.
        builder.Property(v => v.Precio).HasColumnName("precio").HasPrecision(12, 2);
        builder.Property(v => v.Costo).HasColumnName("costo").HasPrecision(12, 2);
        builder.Property(v => v.StockActual).HasColumnName("stock_actual");
        builder.Property(v => v.StockReservado).HasColumnName("stock_reservado");
        builder.Property(v => v.StockMinimo).HasColumnName("stock_minimo");
        builder.Property(v => v.Activa).HasColumnName("activa");
        builder.Property(v => v.AvisoStockBajoEn).HasColumnName("aviso_stock_bajo_en");
        builder.Property(v => v.CreadoEn).HasColumnName("creado_en");
        builder.Ignore(v => v.StockBajo);
        builder.Ignore(v => v.Disponible);

        builder.HasIndex(v => new { v.LocalId, v.Sku }).IsUnique().HasDatabaseName(IndiceSku);
        builder.HasIndex(v => new { v.LocalId, v.ProductoId });
        builder.HasOne<Local>().WithMany().HasForeignKey(v => v.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Producto>().WithMany().HasForeignKey(v => v.ProductoId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Movimientos de stock: solo se agregan (son el historial del stock de cada variante).</summary>
internal sealed class MovimientoDeStockConfiguration : IEntityTypeConfiguration<MovimientoDeStock>
{
    public void Configure(EntityTypeBuilder<MovimientoDeStock> builder)
    {
        builder.ToTable("movimientos_stock", t =>
        {
            t.HasCheckConstraint("CK_movimientos_stock_cantidad", "cantidad > 0");
            t.HasCheckConstraint("CK_movimientos_stock_stock_resultante", "stock_resultante >= 0");
        });
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(m => m.LocalId).HasColumnName("local_id");
        builder.Property(m => m.ProductoId).HasColumnName("producto_id");
        builder.Property(m => m.VarianteId).HasColumnName("variante_id");
        builder.Property(m => m.Tipo).HasColumnName("tipo").HasMaxLength(20).IsRequired();
        builder.Property(m => m.Cantidad).HasColumnName("cantidad");
        builder.Property(m => m.StockResultante).HasColumnName("stock_resultante");
        builder.Property(m => m.Motivo).HasColumnName("motivo").HasMaxLength(MovimientoDeStock.LargoMaximoMotivo);
        builder.Property(m => m.CostoUnitario).HasColumnName("costo_unitario").HasPrecision(12, 2);
        builder.Property(m => m.UsuarioId).HasColumnName("usuario_id");
        builder.Property(m => m.Fecha).HasColumnName("fecha");

        builder.HasIndex(m => new { m.LocalId, m.VarianteId, m.Fecha });
        builder.HasOne<Local>().WithMany().HasForeignKey(m => m.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Producto>().WithMany().HasForeignKey(m => m.ProductoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VarianteDeProducto>().WithMany().HasForeignKey(m => m.VarianteId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FotoProductoConfiguration : IEntityTypeConfiguration<FotoProducto>
{
    public void Configure(EntityTypeBuilder<FotoProducto> builder)
    {
        builder.ToTable("fotos_producto");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(f => f.LocalId).HasColumnName("local_id");
        builder.Property(f => f.ProductoId).HasColumnName("producto_id");
        builder.Property(f => f.Ruta).HasColumnName("ruta").HasMaxLength(300).IsRequired();
        builder.Property(f => f.TipoContenido).HasColumnName("tipo_contenido").HasMaxLength(50).IsRequired();
        builder.Property(f => f.Tamano).HasColumnName("tamano");
        builder.Property(f => f.CreadoPorUsuarioId).HasColumnName("creado_por_usuario_id");
        builder.Property(f => f.CreadoEn).HasColumnName("creado_en");
        builder.Property(f => f.Orden).HasColumnName("orden");
        builder.Property(f => f.EliminadaEn).HasColumnName("eliminada_en");
        builder.Property(f => f.EliminadaPorUsuarioId).HasColumnName("eliminada_por_usuario_id");
        builder.Ignore(f => f.EstaEliminada);

        builder.HasIndex(f => new { f.LocalId, f.ProductoId, f.CreadoEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(f => f.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Producto>().WithMany().HasForeignKey(f => f.ProductoId).OnDelete(DeleteBehavior.Restrict);
    }
}
