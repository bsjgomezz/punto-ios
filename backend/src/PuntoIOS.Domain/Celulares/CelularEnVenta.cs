using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Datos editables de la ficha (todo menos el IMEI, que se maneja aparte porque la pantalla no lo conoce completo).
/// <c>Accesorios</c>: códigos de <see cref="AccesoriosDeCelular"/>.
/// </summary>
public sealed record DatosDeCelular(
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    string EstadoFisico,
    int? SaludBateria,
    string? Defectos,
    IReadOnlyCollection<string> Accesorios,
    string? OtrosAccesorios);

/// <summary>
/// Ficha de un celular en venta: una unidad física por registro (SDD §5, S21). El IMEI es obligatorio y sensible: se
/// guarda normalizado con las mismas reglas que el de los equipos de clientes (<see cref="Dispositivo.NormalizarImei"/>,
/// <see cref="Dispositivo.ImeiEsValido"/>) y fuera de la consulta con permiso se muestra enmascarado. Costos, precio y
/// reacondicionamiento llegan en S22.
/// </summary>
public sealed class CelularEnVenta
{
    public const int LargoMaximoMarca = Dispositivo.LargoMaximoMarca;
    public const int LargoMaximoModelo = Dispositivo.LargoMaximoModelo;
    public const int LargoMaximoAlmacenamiento = Dispositivo.LargoMaximoAlmacenamiento;
    public const int LargoMaximoColor = Dispositivo.LargoMaximoColor;
    public const int LargoMaximoImei = Dispositivo.MaximoCaracteresImei;
    public const int LargoMaximoDefectos = 1000;
    public const int LargoMaximoOtrosAccesorios = 200;
    public const int SaludBateriaMinima = 0;
    public const int SaludBateriaMaxima = 100;

    /// <summary>Fotos por celular como máximo. La primera (la más vieja) es la portada.</summary>
    public const int MaximoFotos = 6;

    private CelularEnVenta()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public string Marca { get; private set; } = string.Empty;

    public string Modelo { get; private set; } = string.Empty;

    public string Almacenamiento { get; private set; } = string.Empty;

    public string? Color { get; private set; }

    /// <summary>Código de <see cref="EstadosFisicos"/>.</summary>
    public string EstadoFisico { get; private set; } = string.Empty;

    /// <summary>Salud de la batería en % (0 a 100), si se pudo ver.</summary>
    public int? SaludBateria { get; private set; }

    /// <summary>IMEI o número de serie normalizado. Nunca se devuelve completo salvo con el permiso celulares.ver_imei.</summary>
    public string Imei { get; private set; } = string.Empty;

    public string? Defectos { get; private set; }

    /// <summary>Códigos de <see cref="AccesoriosDeCelular"/>, sin repetidos y en el orden del catálogo.</summary>
    public List<string> Accesorios { get; private set; } = [];

    public string? OtrosAccesorios { get; private set; }

    /// <summary>Código de <see cref="EstadosDeCelular"/>. Toda ficha nace en borrador.</summary>
    public string Estado { get; private set; } = EstadosDeCelular.Borrador;

    public Guid? CreadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    public string ImeiEnmascarado => Dispositivo.Enmascarar(Imei);

    public bool EsEditable => EstadosDeCelular.EsEditable(Estado);

    public static CelularEnVenta Registrar(
        Guid localId, DatosDeCelular datos, string imei, Guid? creadoPorUsuarioId, DateTimeOffset ahora)
    {
        var accesorios = Validar(datos);
        var normalizado = ValidarImei(imei);

        return new CelularEnVenta
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Marca = datos.Marca.Trim(),
            Modelo = datos.Modelo.Trim(),
            Almacenamiento = datos.Almacenamiento.Trim(),
            Color = VacioANulo(datos.Color),
            EstadoFisico = datos.EstadoFisico,
            SaludBateria = datos.SaludBateria,
            Imei = normalizado,
            Defectos = VacioANulo(datos.Defectos),
            Accesorios = accesorios,
            OtrosAccesorios = VacioANulo(datos.OtrosAccesorios),
            Estado = EstadosDeCelular.Borrador,
            CreadoPorUsuarioId = creadoPorUsuarioId,
            CreadoEn = ahora,
        };
    }

    /// <summary>
    /// Reemplaza los datos editables y devuelve los campos que cambiaron. Solo en borrador, disponible u oculto. El IMEI
    /// solo cambia si <paramref name="actualizarImei"/> es verdadero (sigue siendo obligatorio), y en el historial queda
    /// enmascarado.
    /// </summary>
    public IReadOnlyList<CambioDeCampo> Actualizar(DatosDeCelular datos, bool actualizarImei, string? imei)
    {
        if (!EsEditable)
        {
            throw new InvalidOperationException($"Un celular en estado \"{Estado}\" no se puede editar.");
        }

        var accesorios = Validar(datos);
        var imeiNuevo = actualizarImei ? ValidarImei(imei) : Imei;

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

        Aplicar("marca", Marca, datos.Marca.Trim(), v => Marca = v!);
        Aplicar("modelo", Modelo, datos.Modelo.Trim(), v => Modelo = v!);
        Aplicar("almacenamiento", Almacenamiento, datos.Almacenamiento.Trim(), v => Almacenamiento = v!);
        Aplicar("color", Color, VacioANulo(datos.Color), v => Color = v);
        Aplicar("estado_fisico", EstadoFisico, datos.EstadoFisico, v => EstadoFisico = v!);
        Aplicar(
            "salud_bateria",
            SaludBateria?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            datos.SaludBateria?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => SaludBateria = datos.SaludBateria);

        if (imeiNuevo != Imei)
        {
            // En el historial nunca queda el IMEI completo.
            cambios.Add(new CambioDeCampo("imei", Dispositivo.Enmascarar(Imei), Dispositivo.Enmascarar(imeiNuevo)));
            Imei = imeiNuevo;
        }

        Aplicar("defectos", Defectos, VacioANulo(datos.Defectos), v => Defectos = v);
        Aplicar(
            "accesorios",
            UnirAccesorios(Accesorios),
            UnirAccesorios(accesorios),
            _ => Accesorios = accesorios);
        Aplicar("otros_accesorios", OtrosAccesorios, VacioANulo(datos.OtrosAccesorios), v => OtrosAccesorios = v);

        return cambios;
    }

    /// <summary>
    /// Pasa la ficha a otro estado si la transición manual está permitida (<see cref="MaquinaDeEstadosDeCelular"/>). Para
    /// publicarla (pasar a disponible) tiene que tener al menos una foto. Quién y cuándo lo registra la auditoría.
    /// </summary>
    public void CambiarEstado(string nuevoEstado, int cantidadDeFotos)
    {
        if (nuevoEstado is null || !EstadosDeCelular.Catalogo.ContainsKey(nuevoEstado))
        {
            throw new ArgumentException("El estado no existe.", nameof(nuevoEstado));
        }

        if (!MaquinaDeEstadosDeCelular.PuedeTransicionar(Estado, nuevoEstado))
        {
            throw new ArgumentException($"No se puede pasar de \"{Estado}\" a \"{nuevoEstado}\".", nameof(nuevoEstado));
        }

        if (nuevoEstado == EstadosDeCelular.Disponible && cantidadDeFotos < 1)
        {
            throw new InvalidOperationException("Para publicar el celular hace falta al menos una foto.");
        }

        Estado = nuevoEstado;
    }

    /// <summary>Se puede agregar una foto más: la ficha es editable y no llegó al máximo.</summary>
    public bool PuedeAgregarFoto(int cantidadActual) => EsEditable && cantidadActual < MaximoFotos;

    /// <summary>
    /// Se puede quitar una foto: la ficha es editable y, si está publicada (disponible), no se queda sin fotos.
    /// </summary>
    public bool PuedeQuitarFoto(int cantidadActual) =>
        EsEditable && !(Estado == EstadosDeCelular.Disponible && cantidadActual <= 1);

    /// <summary>Accesorios normalizados (sin repetidos, en el orden del catálogo) o excepción si alguno no existe.</summary>
    public static List<string> NormalizarAccesorios(IEnumerable<string>? accesorios)
    {
        var pedidos = (accesorios ?? []).ToHashSet(StringComparer.Ordinal);
        if (pedidos.Any(a => !AccesoriosDeCelular.Catalogo.ContainsKey(a)))
        {
            throw new ArgumentException("Hay un accesorio que no existe.", nameof(accesorios));
        }

        return AccesoriosDeCelular.Catalogo.Keys.Where(pedidos.Contains).ToList();
    }

    private static List<string> Validar(DatosDeCelular datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Marca) || datos.Marca.Trim().Length > LargoMaximoMarca)
        {
            throw new ArgumentException("La marca es obligatoria.", nameof(datos));
        }

        if (string.IsNullOrWhiteSpace(datos.Modelo) || datos.Modelo.Trim().Length > LargoMaximoModelo)
        {
            throw new ArgumentException("El modelo es obligatorio.", nameof(datos));
        }

        if (string.IsNullOrWhiteSpace(datos.Almacenamiento) || datos.Almacenamiento.Trim().Length > LargoMaximoAlmacenamiento)
        {
            throw new ArgumentException("El almacenamiento es obligatorio.", nameof(datos));
        }

        if ((datos.Color?.Trim().Length ?? 0) > LargoMaximoColor
            || (datos.Defectos?.Trim().Length ?? 0) > LargoMaximoDefectos
            || (datos.OtrosAccesorios?.Trim().Length ?? 0) > LargoMaximoOtrosAccesorios)
        {
            throw new ArgumentException("Algún dato supera el largo permitido.", nameof(datos));
        }

        if (datos.EstadoFisico is null || !EstadosFisicos.Catalogo.ContainsKey(datos.EstadoFisico))
        {
            throw new ArgumentException("El estado físico no existe.", nameof(datos));
        }

        if (datos.SaludBateria is < SaludBateriaMinima or > SaludBateriaMaxima)
        {
            throw new ArgumentException("La salud de la batería va de 0 a 100.", nameof(datos));
        }

        return NormalizarAccesorios(datos.Accesorios);
    }

    private static string ValidarImei(string? imei)
    {
        var normalizado = Dispositivo.NormalizarImei(imei);
        if (normalizado is null)
        {
            throw new ArgumentException("El IMEI es obligatorio.", nameof(imei));
        }

        if (!Dispositivo.ImeiEsValido(normalizado))
        {
            throw new ArgumentException("El IMEI o número de serie no es válido.", nameof(imei));
        }

        return normalizado;
    }

    private static string? UnirAccesorios(IReadOnlyCollection<string> accesorios) =>
        accesorios.Count == 0 ? null : string.Join(", ", accesorios);

    private static string? VacioANulo(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
