using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Comentarios;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Infrastructure.Persistence.Configurations;

/// <summary>
/// Comentarios de clientes, por local con filtro global. La compra es una referencia por tipo e id, sin clave foránea: puede
/// ser una orden, un pedido, una venta de mostrador o una de celular, y ninguna se borra.
/// </summary>
internal sealed class ComentarioDeClienteConfiguration : IEntityTypeConfiguration<ComentarioDeCliente>
{
    /// <summary>
    /// Un comentario por compra, venga de la cuenta o del código, sin contar los que borró el cliente. Los que quitó el local
    /// sí cuentan: por esa compra no se escribe otro.
    /// </summary>
    public const string IndiceUnoPorCompra = "IX_comentarios_cliente_uno_por_compra";

    public void Configure(EntityTypeBuilder<ComentarioDeCliente> builder)
    {
        builder.ToTable("comentarios_cliente", t =>
        {
            t.HasCheckConstraint("CK_comentarios_cliente_tipo", "tipo IN ('reparacion', 'pedido', 'venta', 'celular')");
            t.HasCheckConstraint("CK_comentarios_cliente_estrellas", "estrellas BETWEEN 1 AND 5");
            t.HasCheckConstraint("CK_comentarios_cliente_equipo", "equipo IS NULL OR tipo = 'reparacion'");

            // Lo borra el cliente o lo quita el local, nunca los dos.
            t.HasCheckConstraint(
                "CK_comentarios_cliente_una_baja", "borrado_por_el_cliente_en IS NULL OR quitado_en IS NULL");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(c => c.LocalId).HasColumnName("local_id");
        builder.Property(c => c.Tipo).HasColumnName("tipo").HasMaxLength(20).IsRequired();
        builder.Property(c => c.ReferenciaId).HasColumnName("referencia_id");
        builder.Property(c => c.Numero).HasColumnName("numero").HasMaxLength(ComentarioDeCliente.LargoMaximoNumero);
        builder.Property(c => c.Titulo).HasColumnName("titulo").HasMaxLength(ComentarioDeCliente.LargoMaximoTitulo).IsRequired();
        builder.Property(c => c.Equipo).HasColumnName("equipo").HasMaxLength(ComentarioDeCliente.LargoMaximoEquipo);
        builder.Property(c => c.CuentaClienteId).HasColumnName("cuenta_cliente_id");
        builder.Property(c => c.ClienteId).HasColumnName("cliente_id");
        builder.Property(c => c.Nombre).HasColumnName("nombre").HasMaxLength(NombrePublico.LargoMaximo).IsRequired();
        builder.Property(c => c.Estrellas).HasColumnName("estrellas");
        builder.Property(c => c.Texto).HasColumnName("texto").HasMaxLength(TextoDeComentario.LargoMaximoGuardado).IsRequired();
        builder.Property(c => c.TextoBusqueda).HasColumnName("texto_busqueda").IsRequired();
        builder.Property(c => c.CreadoEn).HasColumnName("creado_en");
        builder.Property(c => c.BorradoPorElClienteEn).HasColumnName("borrado_por_el_cliente_en");
        builder.Property(c => c.QuitadoEn).HasColumnName("quitado_en");
        builder.Property(c => c.QuitadoPorUsuarioId).HasColumnName("quitado_por_usuario_id");
        builder.Ignore(c => c.FueQuitado);
        builder.Ignore(c => c.EstaVisible);
        builder.Ignore(c => c.Motivo);
        builder.Ignore(c => c.NumeroDeOrden);
        builder.Ignore(c => c.Mes);

        builder.HasIndex(c => new { c.LocalId, c.Tipo, c.ReferenciaId })
            .IsUnique()
            .HasFilter("borrado_por_el_cliente_en IS NULL")
            .HasDatabaseName(IndiceUnoPorCompra);
        builder.HasIndex(c => new { c.LocalId, c.CreadoEn });
        builder.HasIndex(c => new { c.CuentaClienteId, c.CreadoEn });
        builder.HasIndex(c => new { c.ClienteId, c.CreadoEn });
        builder.HasOne<Local>().WithMany().HasForeignKey(c => c.LocalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CuentaCliente>().WithMany().HasForeignKey(c => c.CuentaClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.ClienteId).OnDelete(DeleteBehavior.Restrict);
    }
}
