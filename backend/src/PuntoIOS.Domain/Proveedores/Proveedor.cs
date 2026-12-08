using System.Globalization;
using System.Text;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Domain.Proveedores;

/// <summary>
/// Proveedor de repuestos del local. <c>Nombre</c> es como se muestra (sin espacios de más); <c>NombreNormalizado</c>
/// sirve para buscar y para que el mismo proveedor no se cargue dos veces escrito distinto: "Repuestos  Ñandú " y
/// "repuestos nandu" son el mismo proveedor. Gestión de proveedores (S29b): teléfono y nota opcionales, edición y baja
/// lógica (<see cref="Activo"/>): uno dado de baja no sale en la búsqueda del presupuesto ni se le puede comprar, pero
/// conserva su nombre en lo ya cargado y se puede volver a dar de alta.
/// </summary>
public sealed class Proveedor
{
    public const int LargoMaximoNombre = 100;
    public const int LargoMaximoTelefono = 30;
    public const int LargoMaximoNota = 500;

    private Proveedor()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>Nombre para mostrar: sin espacios al principio ni al final y los de adentro reducidos a uno.</summary>
    public string Nombre { get; private set; } = string.Empty;

    /// <summary>Ver <see cref="NormalizarNombre"/>. Único por local.</summary>
    public string NombreNormalizado { get; private set; } = string.Empty;

    /// <summary>Teléfono de contacto, sin espacios de más (hasta 30); null si no se cargó.</summary>
    public string? Telefono { get; private set; }

    /// <summary>Nota interna (hasta 500, conserva los renglones); null si no se cargó.</summary>
    public string? Nota { get; private set; }

    /// <summary>Falso = dado de baja (baja lógica). Todo proveedor nace activo.</summary>
    public bool Activo { get; private set; } = true;

    public Guid? CreadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    public static Proveedor Registrar(Guid localId, string nombre, Guid? creadoPorUsuarioId, DateTimeOffset ahora) =>
        Registrar(localId, nombre, null, null, creadoPorUsuarioId, ahora);

    public static Proveedor Registrar(
        Guid localId, string nombre, string? telefono, string? nota, Guid? creadoPorUsuarioId, DateTimeOffset ahora)
    {
        var limpio = ValidarNombre(nombre);
        return new Proveedor
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Nombre = limpio,
            NombreNormalizado = NormalizarNombre(limpio),
            Telefono = ValidarTelefono(telefono),
            Nota = ValidarNota(nota),
            Activo = true,
            CreadoPorUsuarioId = creadoPorUsuarioId,
            CreadoEn = ahora,
        };
    }

    /// <summary>Reemplaza nombre, teléfono y nota y devuelve los campos que cambiaron (vacía si no cambió nada).</summary>
    public IReadOnlyList<CambioDeCampo> Actualizar(string nombre, string? telefono, string? nota)
    {
        var limpio = ValidarNombre(nombre);
        var telefonoLimpio = ValidarTelefono(telefono);
        var notaLimpia = ValidarNota(nota);

        var cambios = new List<CambioDeCampo>();
        void Registrar(string campo, string? anterior, string? nuevo)
        {
            if (anterior != nuevo)
            {
                cambios.Add(new CambioDeCampo(campo, anterior, nuevo));
            }
        }

        Registrar("nombre", Nombre, limpio);
        Registrar("telefono", Telefono, telefonoLimpio);
        Registrar("nota", Nota, notaLimpia);

        Nombre = limpio;
        NombreNormalizado = NormalizarNombre(limpio);
        Telefono = telefonoLimpio;
        Nota = notaLimpia;
        return cambios;
    }

    /// <summary>Baja lógica. Lanza <see cref="InvalidOperationException"/> si ya estaba dado de baja.</summary>
    public void DarDeBaja()
    {
        if (!Activo)
        {
            throw new InvalidOperationException("El proveedor ya está dado de baja.");
        }

        Activo = false;
    }

    /// <summary>Lo vuelve a dar de alta. Lanza <see cref="InvalidOperationException"/> si ya estaba activo.</summary>
    public void DarDeAlta()
    {
        if (Activo)
        {
            throw new InvalidOperationException("El proveedor ya está activo.");
        }

        Activo = true;
    }

    /// <summary>El teléfono, sin espacios de más, no supera los 30 caracteres (vacío es válido: no se carga).</summary>
    public static bool TelefonoEsValido(string? telefono) => LimpiarNombre(telefono).Length <= LargoMaximoTelefono;

    /// <summary>La nota (recortada en los extremos) no supera los 500 caracteres.</summary>
    public static bool NotaEsValida(string? nota) => (nota?.Trim().Length ?? 0) <= LargoMaximoNota;

    /// <summary>Sin espacios al principio ni al final, y los de adentro reducidos a uno solo.</summary>
    public static string LimpiarNombre(string? nombre) =>
        string.Join(' ', (nombre ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Forma para comparar y buscar: el nombre limpio (<see cref="LimpiarNombre"/>) en minúsculas y sin tildes ni
    /// diéresis ("ñ" pasa a "n"). "Repuestos  Ñandú " → "repuestos nandu".
    /// </summary>
    public static string NormalizarNombre(string? nombre)
    {
        var descompuesto = LimpiarNombre(nombre).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sinMarcas = new StringBuilder(descompuesto.Length);
        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                sinMarcas.Append(caracter);
            }
        }

        return sinMarcas.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string ValidarNombre(string? nombre)
    {
        var limpio = LimpiarNombre(nombre);
        if (limpio.Length == 0)
        {
            throw new ArgumentException("El nombre del proveedor es obligatorio.", nameof(nombre));
        }

        if (limpio.Length > LargoMaximoNombre)
        {
            throw new ArgumentException($"El nombre del proveedor admite hasta {LargoMaximoNombre} caracteres.", nameof(nombre));
        }

        return limpio;
    }

    private static string? ValidarTelefono(string? telefono)
    {
        if (!TelefonoEsValido(telefono))
        {
            throw new ArgumentException($"El teléfono admite hasta {LargoMaximoTelefono} caracteres.", nameof(telefono));
        }

        var limpio = LimpiarNombre(telefono);
        return limpio.Length == 0 ? null : limpio;
    }

    private static string? ValidarNota(string? nota)
    {
        if (!NotaEsValida(nota))
        {
            throw new ArgumentException($"La nota admite hasta {LargoMaximoNota} caracteres.", nameof(nota));
        }

        return string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
    }
}
