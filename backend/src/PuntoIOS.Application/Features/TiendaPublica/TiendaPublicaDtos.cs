using PuntoIOS.Application.Features.TiendaPublica.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.TiendaPublica;

/// <summary>Foto pública de un accesorio (solo el id; el archivo se pide aparte).</summary>
public sealed record FotoPublicaDto(Guid Id);

/// <summary>
/// Variante tal como la ve cualquiera: nombre, precio y disponibilidad (nunca SKU, costo, stock ni mínimo). La
/// disponibilidad mira lo que se puede vender (stock menos lo reservado en pedidos, S23.10). <c>CantidadMaxima</c>:
/// <c>min(disponible, 10)</c> (0 sin stock), el tope del selector de cantidad sin revelar el stock por encima de 10.
/// </summary>
public sealed record VariantePublicaDto(Guid Id, string Nombre, decimal Precio, string Disponibilidad, int CantidadMaxima)
{
    public static VariantePublicaDto Desde(VarianteDeProducto v) =>
        new(
            v.Id,
            v.Nombre,
            v.Precio,
            DisponibilidadDeAccesorio.Calcular(v.Disponible),
            Math.Clamp(v.Disponible, 0, ItemDeCarrito.CantidadMaxima));
}

/// <summary>
/// Accesorio en el listado de la tienda pública (S23.9). DTO propio a propósito: nunca lleva SKU, costos, stock exacto,
/// mínimos, movimientos, fechas ni datos de usuarios. <c>Disponibilidad</c>: <c>disponible</c>, <c>ultimas_unidades</c>
/// (1 a 3) o <c>sin_stock</c>, sumando lo disponible (stock menos reservado) de las variantes activas. Precios en pesos, de las variantes activas.
/// </summary>
public sealed record ProductoPublicoResumenDto(
    Guid Id,
    string Tipo,
    string TipoNombre,
    string Nombre,
    string? Marca,
    IReadOnlyList<string> ModelosCompatibles,
    IReadOnlyList<FotoPublicaDto> Fotos,
    decimal PrecioDesde,
    decimal PrecioHasta,
    string Disponibilidad)
{
    public static ProductoPublicoResumenDto Desde(ProductoEnTienda enTienda)
    {
        var p = enTienda.Producto;
        var variantes = enTienda.VariantesActivas;
        return new ProductoPublicoResumenDto(
            p.Id,
            p.Tipo,
            TiposDeAccesorio.Nombre(p.Tipo),
            p.Nombre,
            p.Marca,
            p.ModelosCompatibles.ToList(),
            enTienda.FotoIds.Select(id => new FotoPublicaDto(id)).ToList(),
            variantes.Count == 0 ? 0 : variantes.Min(v => v.Precio),
            variantes.Count == 0 ? 0 : variantes.Max(v => v.Precio),
            DisponibilidadDeAccesorio.Calcular(variantes.Sum(v => v.Disponible)));
    }
}

/// <summary>Ficha pública de un accesorio: lo mismo que el listado, más la descripción y las variantes activas.</summary>
public sealed record ProductoPublicoDto(
    Guid Id,
    string Tipo,
    string TipoNombre,
    string Nombre,
    string? Marca,
    IReadOnlyList<string> ModelosCompatibles,
    IReadOnlyList<FotoPublicaDto> Fotos,
    decimal PrecioDesde,
    decimal PrecioHasta,
    string Disponibilidad,
    string? Descripcion,
    IReadOnlyList<VariantePublicaDto> Variantes)
{
    public static ProductoPublicoDto Desde(ProductoEnTienda enTienda)
    {
        var resumen = ProductoPublicoResumenDto.Desde(enTienda);
        return new ProductoPublicoDto(
            resumen.Id,
            resumen.Tipo,
            resumen.TipoNombre,
            resumen.Nombre,
            resumen.Marca,
            resumen.ModelosCompatibles,
            resumen.Fotos,
            resumen.PrecioDesde,
            resumen.PrecioHasta,
            resumen.Disponibilidad,
            enTienda.Producto.Descripcion,
            enTienda.VariantesActivas
                .Select(VariantePublicaDto.Desde)
                .ToList());
    }
}
