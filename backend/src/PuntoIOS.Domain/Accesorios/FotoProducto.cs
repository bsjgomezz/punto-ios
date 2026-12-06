namespace PuntoIOS.Domain.Accesorios;

/// <summary>
/// Foto de un producto de la tienda (S23.9), con la misma mecánica que las de los celulares: el archivo vive en el
/// almacén de archivos y acá su referencia; se muestran por <see cref="Orden"/> (a igual orden, por fecha de carga) y la
/// primera sin quitar es la portada. Quitarla no borra nada: queda marcada (quién y cuándo).
/// </summary>
public sealed class FotoProducto
{
    /// <summary>Mismo límite que las fotos de las órdenes y de los celulares.</summary>
    public const long TamanoMaximoBytes = 10 * 1024 * 1024;

    private FotoProducto()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid ProductoId { get; private set; }

    /// <summary>Ruta relativa dentro del almacén. La genera el sistema, nunca viene del nombre que subió el usuario.</summary>
    public string Ruta { get; private set; } = string.Empty;

    public string TipoContenido { get; private set; } = string.Empty;

    public long Tamano { get; private set; }

    public Guid? CreadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    /// <summary>Posición de la foto (0 = portada). Una foto nueva va al final.</summary>
    public int Orden { get; private set; }

    public DateTimeOffset? EliminadaEn { get; private set; }

    public Guid? EliminadaPorUsuarioId { get; private set; }

    public bool EstaEliminada => EliminadaEn is not null;

    public static FotoProducto Registrar(
        Guid localId,
        Guid productoId,
        string extension,
        string tipoContenido,
        long tamano,
        Guid? creadoPorUsuarioId,
        DateTimeOffset ahora,
        int orden)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(orden);

        var id = Guid.CreateVersion7();
        return new FotoProducto
        {
            Id = id,
            LocalId = localId,
            ProductoId = productoId,
            Ruta = $"accesorios/{productoId}/{id}.{extension}",
            TipoContenido = tipoContenido,
            Tamano = tamano,
            CreadoPorUsuarioId = creadoPorUsuarioId,
            CreadoEn = ahora,
            Orden = orden,
        };
    }

    /// <summary>Orden que le toca a una foto nueva: después de la última sin quitar (0 si no hay ninguna).</summary>
    public static int SiguienteOrden(IEnumerable<FotoProducto> fotosSinQuitar)
    {
        var ordenes = fotosSinQuitar.Select(f => f.Orden).ToList();
        return ordenes.Count == 0 ? 0 : ordenes.Max() + 1;
    }

    /// <summary>Un orden pedido es válido si nombra exactamente las fotos sin quitar: ni una de menos, ni de más, ni repetidas.</summary>
    public static bool EsOrdenValido(IReadOnlyCollection<Guid> fotosSinQuitar, IReadOnlyCollection<Guid>? ordenPedido)
    {
        if (ordenPedido is null || ordenPedido.Count != fotosSinQuitar.Count)
        {
            return false;
        }

        var pedidos = ordenPedido.ToHashSet();
        return pedidos.Count == ordenPedido.Count && pedidos.SetEquals(fotosSinQuitar);
    }

    public void CambiarOrden(int orden)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(orden);
        Orden = orden;
    }

    /// <summary>La saca del producto (borrado lógico). Quitarla dos veces no cambia nada.</summary>
    public void Eliminar(Guid? usuarioId, DateTimeOffset ahora)
    {
        if (EstaEliminada)
        {
            return;
        }

        EliminadaEn = ahora;
        EliminadaPorUsuarioId = usuarioId;
    }
}
