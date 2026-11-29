namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Foto de un celular en venta. El archivo vive en el almacén de archivos (el mismo que las fotos de las órdenes); acá
/// solo su referencia. Se muestran por <see cref="Orden"/> (y, a igual orden, por fecha de carga): la primera foto sin
/// quitar es la foto principal (la portada). Quitar una foto no borra nada: queda marcada (quién y cuándo) y deja de
/// mostrarse.
/// </summary>
public sealed class FotoCelular
{
    /// <summary>Mismo límite que las fotos de las órdenes.</summary>
    public const long TamanoMaximoBytes = 10 * 1024 * 1024;

    private FotoCelular()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid CelularId { get; private set; }

    /// <summary>Ruta relativa dentro del almacén. La genera el sistema, nunca viene del nombre que subió el usuario.</summary>
    public string Ruta { get; private set; } = string.Empty;

    public string TipoContenido { get; private set; } = string.Empty;

    public long Tamano { get; private set; }

    public Guid? CreadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    /// <summary>
    /// Posición de la foto en la ficha (0 = foto principal). Una foto nueva va al final; el usuario las reordena con
    /// <see cref="CambiarOrden"/>. Las fotos cargadas antes de existir el orden quedan todas en 0 y se desempatan por fecha.
    /// </summary>
    public int Orden { get; private set; }

    public DateTimeOffset? EliminadaEn { get; private set; }

    public Guid? EliminadaPorUsuarioId { get; private set; }

    public bool EstaEliminada => EliminadaEn is not null;

    public static FotoCelular Registrar(
        Guid localId,
        Guid celularId,
        string extension,
        string tipoContenido,
        long tamano,
        Guid? creadoPorUsuarioId,
        DateTimeOffset ahora,
        int orden)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(orden);

        var id = Guid.CreateVersion7();
        return new FotoCelular
        {
            Id = id,
            LocalId = localId,
            CelularId = celularId,
            Ruta = $"celulares/{celularId}/{id}.{extension}",
            TipoContenido = tipoContenido,
            Tamano = tamano,
            CreadoPorUsuarioId = creadoPorUsuarioId,
            CreadoEn = ahora,
            Orden = orden,
        };
    }

    /// <summary>Orden que le toca a una foto nueva: después de la última sin quitar (0 si no hay ninguna).</summary>
    public static int SiguienteOrden(IEnumerable<FotoCelular> fotosSinQuitar)
    {
        var ordenes = fotosSinQuitar.Select(f => f.Orden).ToList();
        return ordenes.Count == 0 ? 0 : ordenes.Max() + 1;
    }

    /// <summary>
    /// Un orden pedido es válido si nombra exactamente las fotos sin quitar del celular: ni una de menos, ni una de más,
    /// ni repetidas.
    /// </summary>
    public static bool EsOrdenValido(IReadOnlyCollection<Guid> fotosSinQuitar, IReadOnlyCollection<Guid>? ordenPedido)
    {
        if (ordenPedido is null || ordenPedido.Count != fotosSinQuitar.Count)
        {
            return false;
        }

        var pedidos = ordenPedido.ToHashSet();
        return pedidos.Count == ordenPedido.Count && pedidos.SetEquals(fotosSinQuitar);
    }

    /// <summary>La pone en la posición indicada (0 = foto principal).</summary>
    public void CambiarOrden(int orden)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(orden);
        Orden = orden;
    }

    /// <summary>La saca de la ficha (borrado lógico). Quitarla dos veces no cambia nada.</summary>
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
