namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Foto de un celular en venta. El archivo vive en el almacén de archivos (el mismo que las fotos de las órdenes); acá
/// solo su referencia. El orden de carga es el orden de muestra: la primera foto sin quitar es la portada. Quitar una
/// foto no borra nada: queda marcada (quién y cuándo) y deja de mostrarse.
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

    public DateTimeOffset? EliminadaEn { get; private set; }

    public Guid? EliminadaPorUsuarioId { get; private set; }

    public bool EstaEliminada => EliminadaEn is not null;

    public static FotoCelular Registrar(
        Guid localId, Guid celularId, string extension, string tipoContenido, long tamano, Guid? creadoPorUsuarioId, DateTimeOffset ahora)
    {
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
        };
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
