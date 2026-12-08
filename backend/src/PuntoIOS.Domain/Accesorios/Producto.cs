using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Domain.Accesorios;

/// <summary>
/// Datos editables de un producto. <c>ModelosCompatibles</c>: etiquetas libres ("iPhone 13", "iPhone 13 Pro"); vacía =
/// universal (sirve para cualquier modelo).
/// </summary>
public sealed record DatosDeProducto(
    string Tipo,
    string Nombre,
    string? Marca,
    string? Descripcion,
    IReadOnlyCollection<string>? ModelosCompatibles);

/// <summary>
/// Producto de la tienda de accesorios (S23.9), por local. Lo que se ve en la tienda; el precio y el stock son de cada
/// <see cref="VarianteDeProducto"/>. Nace en borrador; publicarlo exige al menos una foto (salvo un repuesto) y una variante activa (con
/// precio, que toda variante tiene). <see cref="TextoBusqueda"/> guarda nombre, marca y modelos en minúsculas y sin tildes
/// para la búsqueda del panel.
/// </summary>
public sealed class Producto
{
    public const int LargoMinimoNombre = 2;
    public const int LargoMaximoNombre = 80;
    public const int LargoMaximoMarca = 40;
    public const int LargoMaximoDescripcion = 1000;
    public const int MaximoModelos = 30;
    public const int LargoMinimoModelo = 2;
    public const int LargoMaximoModelo = 40;

    /// <summary>Largo de la columna de búsqueda: alcanza para nombre, marca y los 30 modelos con sus separadores.</summary>
    public const int LargoMaximoTextoBusqueda = 2000;

    /// <summary>Fotos por producto como máximo (mismo límite que los celulares). La primera según su orden es la portada.</summary>
    public const int MaximoFotos = 6;

    /// <summary>Variantes por producto como máximo.</summary>
    public const int MaximoVariantes = 50;

    private Producto()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>Código de <see cref="TiposDeAccesorio"/>.</summary>
    public string Tipo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public string? Marca { get; private set; }

    public string? Descripcion { get; private set; }

    /// <summary>Modelos compatibles sin repetidos (sin distinguir mayúsculas), en el orden en que se cargaron. Vacía = universal.</summary>
    public List<string> ModelosCompatibles { get; private set; } = [];

    /// <summary>Nombre, marca y modelos en minúsculas y sin tildes, separados por espacios (solo para buscar).</summary>
    public string TextoBusqueda { get; private set; } = string.Empty;

    /// <summary>Código de <see cref="EstadosDeProducto"/>.</summary>
    public string Estado { get; private set; } = EstadosDeProducto.Borrador;

    public Guid? CreadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    public bool EsEditable => EstadosDeProducto.EsEditable(Estado);

    public bool EsUniversal => ModelosCompatibles.Count == 0;

    public static Producto Registrar(Guid localId, DatosDeProducto datos, Guid? creadoPorUsuarioId, DateTimeOffset ahora)
    {
        var modelos = Validar(datos);
        var producto = new Producto
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Tipo = datos.Tipo,
            Nombre = Limpiar(datos.Nombre),
            Marca = VacioANulo(datos.Marca),
            Descripcion = VacioANulo(datos.Descripcion),
            ModelosCompatibles = modelos,
            Estado = EstadosDeProducto.Borrador,
            CreadoPorUsuarioId = creadoPorUsuarioId,
            CreadoEn = ahora,
        };
        producto.TextoBusqueda = ArmarTextoBusqueda(producto.Nombre, producto.Marca, producto.ModelosCompatibles);
        return producto;
    }

    /// <summary>Reemplaza los datos y devuelve los campos que cambiaron. No se puede con el producto archivado.</summary>
    public IReadOnlyList<CambioDeCampo> Actualizar(DatosDeProducto datos)
    {
        if (!EsEditable)
        {
            throw new InvalidOperationException($"Un producto en estado \"{Estado}\" no se puede editar.");
        }

        var modelos = Validar(datos);
        var cambios = new List<CambioDeCampo>();

        void Aplicar(string campo, string? anterior, string? nuevo, Action<string?> asignar)
        {
            if (anterior == nuevo)
            {
                return;
            }

            cambios.Add(new CambioDeCampo(campo, anterior, nuevo));
            asignar(nuevo);
        }

        Aplicar("tipo", Tipo, datos.Tipo, v => Tipo = v!);
        Aplicar("nombre", Nombre, Limpiar(datos.Nombre), v => Nombre = v!);
        Aplicar("marca", Marca, VacioANulo(datos.Marca), v => Marca = v);
        Aplicar("descripcion", Descripcion, VacioANulo(datos.Descripcion), v => Descripcion = v);
        Aplicar("modelos_compatibles", UnirModelos(ModelosCompatibles), UnirModelos(modelos), _ => ModelosCompatibles = modelos);

        TextoBusqueda = ArmarTextoBusqueda(Nombre, Marca, ModelosCompatibles);
        return cambios;
    }

    /// <summary>
    /// Pasa a otro estado si la transición está permitida (<see cref="MaquinaDeEstadosDeProducto"/>). Publicar exige al
    /// menos una foto (salvo los repuestos, S29a) y al menos una variante activa.
    /// </summary>
    public void CambiarEstado(string nuevoEstado, int cantidadDeFotos, int variantesActivas)
    {
        if (nuevoEstado is null || !EstadosDeProducto.Catalogo.ContainsKey(nuevoEstado))
        {
            throw new ArgumentException("El estado no existe.", nameof(nuevoEstado));
        }

        if (!MaquinaDeEstadosDeProducto.PuedeTransicionar(Estado, nuevoEstado))
        {
            throw new ArgumentException($"No se puede pasar de \"{Estado}\" a \"{nuevoEstado}\".", nameof(nuevoEstado));
        }

        if (nuevoEstado == EstadosDeProducto.Publicado && cantidadDeFotos < 1 && TiposDeAccesorio.ExigeFotoParaPublicar(Tipo))
        {
            throw new InvalidOperationException("Para publicar el producto hace falta al menos una foto.");
        }

        if (nuevoEstado == EstadosDeProducto.Publicado && variantesActivas < 1)
        {
            throw new InvalidOperationException("Para publicar el producto hace falta al menos una variante activa.");
        }

        Estado = nuevoEstado;
    }

    /// <summary>Se puede agregar una foto más: el producto es editable y no llegó al máximo.</summary>
    public bool PuedeAgregarFoto(int cantidadActual) => EsEditable && cantidadActual < MaximoFotos;

    /// <summary>
    /// Se puede quitar una foto: el producto es editable y, si está publicado, no se queda sin fotos (salvo un repuesto,
    /// que no las exige).
    /// </summary>
    public bool PuedeQuitarFoto(int cantidadActual) =>
        EsEditable
        && !(Estado == EstadosDeProducto.Publicado && cantidadActual <= 1 && TiposDeAccesorio.ExigeFotoParaPublicar(Tipo));

    /// <summary>
    /// Se puede dejar sin variantes activas (desactivar la última): solo si no está publicado. Un producto publicado
    /// tiene que seguir teniendo al menos una.
    /// </summary>
    public bool PuedeQuedarSinVariantesActivas => Estado != EstadosDeProducto.Publicado;

    /// <summary>
    /// Modelos normalizados: sin espacios de más y sin repetidos (sin distinguir mayúsculas; queda la primera forma
    /// escrita), en el orden en que llegaron. Lanza si son más de 30 o alguno no tiene entre 2 y 40 caracteres.
    /// </summary>
    public static List<string> NormalizarModelos(IEnumerable<string?>? modelos)
    {
        var resultado = new List<string>();
        foreach (var modelo in modelos ?? [])
        {
            var limpio = Limpiar(modelo);
            if (limpio.Length is < LargoMinimoModelo or > LargoMaximoModelo)
            {
                throw new ArgumentException(
                    $"Cada modelo compatible tiene que tener entre {LargoMinimoModelo} y {LargoMaximoModelo} caracteres.",
                    nameof(modelos));
            }

            if (!resultado.Contains(limpio, StringComparer.OrdinalIgnoreCase))
            {
                resultado.Add(limpio);
            }
        }

        if (resultado.Count > MaximoModelos)
        {
            throw new ArgumentException($"Se admiten hasta {MaximoModelos} modelos compatibles.", nameof(modelos));
        }

        return resultado;
    }

    /// <summary>Forma para buscar: minúsculas, sin tildes y sin espacios de más ("Batería  MagSafe" → "bateria magsafe").</summary>
    public static string NormalizarParaBusqueda(string? texto) => Proveedor.NormalizarNombre(texto);

    /// <summary>Sin espacios al principio ni al final, y los de adentro reducidos a uno solo.</summary>
    public static string Limpiar(string? texto) => Proveedor.LimpiarNombre(texto);

    private static string ArmarTextoBusqueda(string nombre, string? marca, IEnumerable<string> modelos)
    {
        var texto = NormalizarParaBusqueda(string.Join(' ', new[] { nombre, marca ?? string.Empty }.Concat(modelos)));
        return texto.Length <= LargoMaximoTextoBusqueda ? texto : texto[..LargoMaximoTextoBusqueda];
    }

    private static List<string> Validar(DatosDeProducto datos)
    {
        if (datos.Tipo is null || !TiposDeAccesorio.Catalogo.ContainsKey(datos.Tipo))
        {
            throw new ArgumentException("El tipo de accesorio no existe.", nameof(datos));
        }

        var nombre = Limpiar(datos.Nombre);
        if (nombre.Length is < LargoMinimoNombre or > LargoMaximoNombre)
        {
            throw new ArgumentException(
                $"El nombre tiene que tener entre {LargoMinimoNombre} y {LargoMaximoNombre} caracteres.", nameof(datos));
        }

        if ((VacioANulo(datos.Marca)?.Length ?? 0) > LargoMaximoMarca)
        {
            throw new ArgumentException($"La marca admite hasta {LargoMaximoMarca} caracteres.", nameof(datos));
        }

        if ((VacioANulo(datos.Descripcion)?.Length ?? 0) > LargoMaximoDescripcion)
        {
            throw new ArgumentException($"La descripción admite hasta {LargoMaximoDescripcion} caracteres.", nameof(datos));
        }

        return NormalizarModelos(datos.ModelosCompatibles);
    }

    private static string? UnirModelos(IReadOnlyCollection<string> modelos) =>
        modelos.Count == 0 ? null : string.Join(", ", modelos);

    /// <summary>Recorta los extremos (la descripción conserva sus renglones); vacío pasa a null.</summary>
    private static string? VacioANulo(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
