using System.Linq.Expressions;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Domain.Reparaciones;

/// <summary>
/// Una versión del presupuesto de una orden. Nunca se edita: "editar" el presupuesto es crear una versión nueva.
/// La vigente es la de número más alto entre las NO eliminadas (<see cref="VigenteEntre"/>). Eliminar es lógico: la
/// versión queda guardada con quién y cuándo la eliminó, y su número no se reutiliza. El total es la suma de los ítems.
/// <para>
/// Borrador y enviada (Fase 8b): toda versión nace borrador (<see cref="EnviadaEn"/> null) y se envía una sola vez con
/// <see cref="Enviar"/>. Un borrador NUNCA llega al portal del cliente y no se puede aprobar ni rechazar. Lo que el cliente
/// ve y responde es la enviada vigente: la de número más alto entre las no eliminadas y enviadas
/// (<see cref="EnviadaVigenteEntre"/>).
/// </para>
/// </summary>
public sealed class VersionDePresupuesto
{
    public const int MaximoItems = 30;

    private VersionDePresupuesto()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid OrdenId { get; private set; }

    /// <summary>1, 2, 3... por orden. La vigente es la de número más alto entre las no eliminadas.</summary>
    public int Numero { get; private set; }

    public List<ItemDePresupuesto> Items { get; private set; } = [];

    public decimal Total { get; private set; }

    public Guid? CreadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    /// <summary>Respuesta a esta versión: true = aprobada, false = rechazada, null = todavía sin respuesta.</summary>
    public bool? RespuestaAprobada { get; private set; }

    /// <summary>Cuándo se registró la respuesta (hora del servidor).</summary>
    public DateTimeOffset? RespondidoEn { get; private set; }

    /// <summary>Quién del staff registró la respuesta (no quién del cliente respondió: eso no se guarda).</summary>
    public Guid? RespondidoPorUsuarioId { get; private set; }

    /// <summary>Cuándo se eliminó la versión (hora del servidor); null si no está eliminada. Nunca se borra la fila.</summary>
    public DateTimeOffset? EliminadaEn { get; private set; }

    /// <summary>Quién del staff eliminó la versión.</summary>
    public Guid? EliminadaPorUsuarioId { get; private set; }

    public bool EstaEliminada => EliminadaEn is not null;

    /// <summary>Cuándo se envió al cliente (hora del servidor); null si es un borrador.</summary>
    public DateTimeOffset? EnviadaEn { get; private set; }

    /// <summary>Quién del staff la envió.</summary>
    public Guid? EnviadaPorUsuarioId { get; private set; }

    /// <summary>Se envió al cliente: es visible en el portal y se puede responder. Si no, es un borrador.</summary>
    public bool EstaEnviada => EnviadaEn is not null;

    /// <summary>
    /// Condición "no eliminada" en forma de expresión, para que la use tal cual la consulta a la base (EF la traduce a
    /// <c>eliminada_en IS NULL</c>). Es la única definición de qué versiones pueden ser la vigente.
    /// </summary>
    public static readonly Expression<Func<VersionDePresupuesto, bool>> NoEliminada = v => v.EliminadaEn == null;

    private static readonly Func<VersionDePresupuesto, bool> NoEliminadaCompilada = NoEliminada.Compile();

    /// <summary>
    /// Condición "no eliminada y enviada" en forma de expresión, para la consulta a la base (<c>eliminada_en IS NULL AND
    /// enviada_en IS NOT NULL</c>). Es la única definición de qué versiones puede ver y responder el cliente.
    /// </summary>
    public static readonly Expression<Func<VersionDePresupuesto, bool>> NoEliminadaYEnviada =
        v => v.EliminadaEn == null && v.EnviadaEn != null;

    private static readonly Func<VersionDePresupuesto, bool> NoEliminadaYEnviadaCompilada = NoEliminadaYEnviada.Compile();

    /// <summary>
    /// La vigente entre <paramref name="versiones"/> (de una misma orden): la de número más alto que no esté eliminada,
    /// o null si no queda ninguna. Misma regla que aplican las consultas de vigentes del repositorio.
    /// </summary>
    public static VersionDePresupuesto? VigenteEntre(IEnumerable<VersionDePresupuesto> versiones) =>
        versiones.Where(NoEliminadaCompilada).OrderByDescending(v => v.Numero).FirstOrDefault();

    /// <summary>
    /// La enviada vigente entre <paramref name="versiones"/> (de una misma orden): la de número más alto entre las no
    /// eliminadas y enviadas, o null. Es la que ve y responde el cliente; los borradores no cuentan.
    /// </summary>
    public static VersionDePresupuesto? EnviadaVigenteEntre(IEnumerable<VersionDePresupuesto> versiones) =>
        versiones.Where(NoEliminadaYEnviadaCompilada).OrderByDescending(v => v.Numero).FirstOrDefault();

    /// <summary>
    /// Envía el borrador al cliente: desde ahora lo ve en el portal y lo puede responder. No se puede enviar una versión
    /// eliminada ni una ya enviada. Que la orden esté en un estado que permite enviar lo controla el caso de uso.
    /// </summary>
    public void Enviar(Guid? usuarioId, DateTimeOffset ahora)
    {
        if (EstaEliminada)
        {
            throw new InvalidOperationException("No se puede enviar una versión eliminada del presupuesto.");
        }

        if (EstaEnviada)
        {
            throw new InvalidOperationException("Esta versión del presupuesto ya se envió.");
        }

        EnviadaEn = ahora;
        EnviadaPorUsuarioId = usuarioId;
    }

    /// <summary>
    /// Elimina la versión (borrado lógico). No se puede eliminar una versión aprobada (para cambiarla se crea una
    /// versión nueva) ni una ya eliminada. Que sea la vigente y que la orden no esté finalizada lo controla el caso de uso.
    /// </summary>
    public void Eliminar(Guid? usuarioId, DateTimeOffset ahora)
    {
        if (EstaEliminada)
        {
            throw new InvalidOperationException("Esta versión del presupuesto ya está eliminada.");
        }

        if (RespuestaAprobada == true)
        {
            throw new InvalidOperationException("No se puede eliminar una versión aprobada del presupuesto.");
        }

        EliminadaEn = ahora;
        EliminadaPorUsuarioId = usuarioId;
    }

    /// <summary>
    /// Registra la respuesta (aprobado o rechazado) con el timestamp de servidor. Solo una versión enviada (un borrador
    /// no se responde). Una vez respondida, no se puede volver a responder la misma versión.
    /// </summary>
    public void RegistrarRespuesta(bool aprobado, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (!EstaEnviada)
        {
            throw new InvalidOperationException("Un borrador del presupuesto no se puede aprobar ni rechazar.");
        }

        if (RespuestaAprobada is not null)
        {
            throw new InvalidOperationException("Esta versión del presupuesto ya tiene una respuesta registrada.");
        }

        RespuestaAprobada = aprobado;
        RespondidoEn = ahora;
        RespondidoPorUsuarioId = usuarioId;
    }

    /// <summary>
    /// Crea la versión número <paramref name="numero"/> con estos ítems. Valida la cantidad y cada ítem (ver
    /// <see cref="Normalizar"/>): tipo del catálogo, descripción, marca, calidad y proveedor sin pasarse de largo, monto
    /// mayor a cero con hasta 2 decimales. Los textos se guardan sin espacios de más.
    /// </summary>
    public static VersionDePresupuesto Crear(
        Guid localId, Guid ordenId, int numero, List<ItemDePresupuesto> items, Guid? creadoPorUsuarioId, DateTimeOffset ahora)
    {
        if (numero < 1)
        {
            throw new ArgumentException("El número de versión empieza en 1.", nameof(numero));
        }

        if (items.Count == 0)
        {
            throw new ArgumentException("El presupuesto necesita al menos un ítem.", nameof(items));
        }

        if (items.Count > MaximoItems)
        {
            throw new ArgumentException($"El presupuesto admite hasta {MaximoItems} ítems.", nameof(items));
        }

        var normalizados = items.Select(Normalizar).ToList();
        return new VersionDePresupuesto
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            OrdenId = ordenId,
            Numero = numero,
            Items = normalizados,
            Total = normalizados.Sum(i => i.Monto),
            CreadoPorUsuarioId = creadoPorUsuarioId,
            CreadoEn = ahora,
        };
    }

    /// <summary>
    /// Valida un ítem y lo devuelve con los textos sin espacios de más (vacío → null en marca, calidad y proveedor).
    /// <list type="bullet">
    /// <item>Mano de obra: la descripción es opcional (sin descripción queda "Mano de obra") y no lleva marca, calidad
    /// ni proveedor.</item>
    /// <item>Repuesto: la descripción es obligatoria; marca y calidad tienen largo máximo; el proveedor va completo
    /// (id y nombre) o no va. Que un repuesto nuevo tenga marca y proveedor lo exige el caso de uso que crea la versión,
    /// que es quien busca el proveedor.</item>
    /// </list>
    /// </summary>
    private static ItemDePresupuesto Normalizar(ItemDePresupuesto item)
    {
        if (item.Tipo is null || !TiposDeItemPresupuesto.Catalogo.TryGetValue(item.Tipo, out var nombreDelTipo))
        {
            throw new ArgumentException("El tipo de ítem no existe.", "items");
        }

        var descripcion = item.Descripcion?.Trim() ?? string.Empty;
        var esManoDeObra = item.Tipo == TiposDeItemPresupuesto.ManoDeObra;
        if (descripcion.Length == 0)
        {
            if (!esManoDeObra)
            {
                throw new ArgumentException("Cada ítem necesita una descripción.", "items");
            }

            descripcion = nombreDelTipo;
        }

        if (descripcion.Length > ItemDePresupuesto.LargoMaximoDescripcion)
        {
            throw new ArgumentException(
                $"La descripción de un ítem admite hasta {ItemDePresupuesto.LargoMaximoDescripcion} caracteres.", "items");
        }

        if (item.Monto <= 0)
        {
            throw new ArgumentException("El monto de cada ítem tiene que ser mayor a cero.", "items");
        }

        if (item.Monto > ItemDePresupuesto.MontoMaximo || decimal.Round(item.Monto, 2) != item.Monto)
        {
            throw new ArgumentException(
                "El monto de cada ítem admite hasta 2 decimales y no puede superar 99.999.999,99.", "items");
        }

        var marca = VacioANulo(item.Marca);
        var calidad = VacioANulo(item.Calidad);
        var proveedorNombre = VacioANulo(item.ProveedorNombre);
        if (esManoDeObra)
        {
            if (marca is not null || calidad is not null || item.ProveedorId is not null || proveedorNombre is not null)
            {
                throw new ArgumentException("Un ítem de mano de obra no lleva marca, calidad ni proveedor.", "items");
            }

            if (item.VarianteId is not null || item.CostoUnitario is not null || item.Cantidad != 1)
            {
                throw new ArgumentException("Un ítem de mano de obra no lleva stock, costo ni cantidad.", "items");
            }

            return item with { Descripcion = descripcion, Marca = null, Calidad = null, ProveedorId = null, ProveedorNombre = null };
        }

        if (item.Cantidad is < 1 or > ItemDePresupuesto.CantidadMaxima)
        {
            throw new ArgumentException(
                $"La cantidad de un repuesto va de 1 a {ItemDePresupuesto.CantidadMaxima}.", "items");
        }

        if (item.CostoUnitario is { } costo
            && (costo < 0 || costo > ItemDePresupuesto.MontoMaximo || decimal.Round(costo, 2) != costo))
        {
            throw new ArgumentException(
                "El costo del repuesto no puede ser negativo, admite hasta 2 decimales y no puede superar 99.999.999,99.",
                "items");
        }

        if (marca?.Length > ItemDePresupuesto.LargoMaximoMarca)
        {
            throw new ArgumentException($"La marca de un repuesto admite hasta {ItemDePresupuesto.LargoMaximoMarca} caracteres.", "items");
        }

        if (calidad?.Length > ItemDePresupuesto.LargoMaximoCalidad)
        {
            throw new ArgumentException(
                $"La calidad de un repuesto admite hasta {ItemDePresupuesto.LargoMaximoCalidad} caracteres.", "items");
        }

        if ((item.ProveedorId is null) != (proveedorNombre is null))
        {
            throw new ArgumentException("El proveedor de un repuesto va con su id y su nombre.", "items");
        }

        if (proveedorNombre?.Length > Proveedor.LargoMaximoNombre)
        {
            throw new ArgumentException($"El nombre del proveedor admite hasta {Proveedor.LargoMaximoNombre} caracteres.", "items");
        }

        return item with { Descripcion = descripcion, Marca = marca, Calidad = calidad, ProveedorNombre = proveedorNombre };
    }

    private static string? VacioANulo(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
