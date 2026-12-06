using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios.Fotos;
using PuntoIOS.Application.Features.TiendaPublica.Puertos;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Application.Features.TiendaPublica;

/// <summary>
/// Tienda pública de accesorios (S23.9): anónima. El local es el de <see cref="ILocalActual"/>, que se pasa
/// explícitamente al repositorio. Un producto que no existe, es de otro local o no está visible (borrador, oculto,
/// archivado o sin variantes activas) responde siempre el mismo 404.
/// </summary>
public static class TiendaPublicaErrores
{
    public const string ProductoNoDisponible = "producto_no_disponible";

    public const string FotoInexistente = "foto_inexistente";

    internal static readonly Error NoDisponible =
        new(TipoError.NoEncontrado, ProductoNoDisponible, "Este accesorio ya no está disponible.");

    internal static readonly Error SinFoto =
        new(TipoError.NoEncontrado, FotoInexistente, "La foto no existe.");
}

/// <summary>
/// Accesorios visibles: con stock primero, después por nombre, con un tope de <see cref="MaximoProductos"/>.
/// <c>modelo</c>: los compatibles con ese modelo y los universales. Un tipo que no existe da 400 <c>tipo_invalido</c>.
/// </summary>
public sealed class ListarTiendaPublicaHandler(ITiendaPublicaRepositorio tienda, ILocalActual local)
{
    public const int MaximoProductos = 300;

    public async Task<Resultado<IReadOnlyList<ProductoPublicoResumenDto>>> HandleAsync(
        string? tipo, string? modelo, CancellationToken ct)
    {
        var tipoFiltro = string.IsNullOrWhiteSpace(tipo) ? null : tipo.Trim();
        if (tipoFiltro is not null && !TiposDeAccesorio.Catalogo.ContainsKey(tipoFiltro))
        {
            return Resultado<IReadOnlyList<ProductoPublicoResumenDto>>.Falla(
                TipoError.Validacion, "tipo_invalido", "El tipo de accesorio no existe.");
        }

        var modeloFiltro = Producto.Limpiar(modelo);
        var productos = await tienda.ListarAsync(
            local.LocalId, tipoFiltro, modeloFiltro.Length == 0 ? null : modeloFiltro, MaximoProductos, ct);
        return Resultado<IReadOnlyList<ProductoPublicoResumenDto>>.Ok(
            productos.Select(ProductoPublicoResumenDto.Desde).ToList());
    }
}

/// <summary>Ficha pública. 404 <c>producto_no_disponible</c> si no existe, es de otro local o no está visible.</summary>
public sealed class ObtenerProductoPublicoHandler(ITiendaPublicaRepositorio tienda, ILocalActual local)
{
    public async Task<Resultado<ProductoPublicoDto>> HandleAsync(Guid productoId, CancellationToken ct)
    {
        var producto = await tienda.ObtenerAsync(local.LocalId, productoId, ct);
        return producto is null
            ? Resultado<ProductoPublicoDto>.Falla(TiendaPublicaErrores.NoDisponible)
            : Resultado<ProductoPublicoDto>.Ok(ProductoPublicoDto.Desde(producto));
    }
}

/// <summary>Archivo de una foto, solo si es de un producto visible del local y no se quitó (si no, 404 <c>foto_inexistente</c>).</summary>
public sealed class ObtenerFotoProductoPublicaHandler(
    ITiendaPublicaRepositorio tienda, IAlmacenDeArchivos almacen, ILocalActual local)
{
    public async Task<Resultado<ArchivoDeFotoProducto>> HandleAsync(Guid productoId, Guid fotoId, CancellationToken ct)
    {
        var foto = await tienda.ObtenerFotoAsync(local.LocalId, productoId, fotoId, ct);
        var contenido = foto is null ? null : await almacen.AbrirAsync(foto.Ruta, ct);
        return foto is null || contenido is null
            ? Resultado<ArchivoDeFotoProducto>.Falla(TiendaPublicaErrores.SinFoto)
            : Resultado<ArchivoDeFotoProducto>.Ok(new ArchivoDeFotoProducto(contenido, foto.TipoContenido));
    }
}

/// <summary>
/// Modelos compatibles distintos de los productos visibles (para el filtro de la tienda): sin repetidos sin distinguir
/// mayúsculas (queda la primera forma) y en orden natural ("iPhone 8" antes que "iPhone 13").
/// </summary>
public sealed class ListarModelosPublicosHandler(ITiendaPublicaRepositorio tienda, ILocalActual local)
{
    public async Task<IReadOnlyList<string>> HandleAsync(CancellationToken ct)
    {
        var modelos = await tienda.ListarModelosAsync(local.LocalId, ct);
        return modelos
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(OrdenNatural.Instancia)
            .ToList();
    }
}

/// <summary>
/// Compara textos tomando las secuencias de dígitos como números ("iPhone 8" &lt; "iPhone 13") y el resto sin distinguir
/// mayúsculas. A igualdad, desempata ordinalmente para que el orden sea estable.
/// </summary>
public sealed class OrdenNatural : IComparer<string>
{
    public static readonly OrdenNatural Instancia = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                var inicioX = i;
                var inicioY = j;
                while (i < x.Length && char.IsAsciiDigit(x[i]))
                {
                    i++;
                }

                while (j < y.Length && char.IsAsciiDigit(y[j]))
                {
                    j++;
                }

                var numeroX = x[inicioX..i].TrimStart('0');
                var numeroY = y[inicioY..j].TrimStart('0');
                var porLargo = numeroX.Length.CompareTo(numeroY.Length);
                if (porLargo != 0)
                {
                    return porLargo;
                }

                var porDigitos = string.CompareOrdinal(numeroX, numeroY);
                if (porDigitos != 0)
                {
                    return porDigitos;
                }

                continue;
            }

            var porLetra = char.ToLowerInvariant(x[i]).CompareTo(char.ToLowerInvariant(y[j]));
            if (porLetra != 0)
            {
                return porLetra;
            }

            i++;
            j++;
        }

        var porResto = (x.Length - i).CompareTo(y.Length - j);
        return porResto != 0 ? porResto : string.CompareOrdinal(x, y);
    }
}
