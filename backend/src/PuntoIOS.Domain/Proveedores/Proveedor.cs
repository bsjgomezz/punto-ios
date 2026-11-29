using System.Globalization;
using System.Text;

namespace PuntoIOS.Domain.Proveedores;

/// <summary>
/// Proveedor de repuestos del local. <c>Nombre</c> es como se muestra (sin espacios de más); <c>NombreNormalizado</c>
/// sirve para buscar y para que el mismo proveedor no se cargue dos veces escrito distinto: "Repuestos  Ñandú " y
/// "repuestos nandu" son el mismo proveedor. Por ahora solo se registra; editarlo o darlo de baja llega con la gestión
/// de proveedores (Fase 10, S29).
/// </summary>
public sealed class Proveedor
{
    public const int LargoMaximoNombre = 100;

    private Proveedor()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>Nombre para mostrar: sin espacios al principio ni al final y los de adentro reducidos a uno.</summary>
    public string Nombre { get; private set; } = string.Empty;

    /// <summary>Ver <see cref="NormalizarNombre"/>. Único por local.</summary>
    public string NombreNormalizado { get; private set; } = string.Empty;

    public Guid? CreadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    public static Proveedor Registrar(Guid localId, string nombre, Guid? creadoPorUsuarioId, DateTimeOffset ahora)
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

        return new Proveedor
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Nombre = limpio,
            NombreNormalizado = NormalizarNombre(limpio),
            CreadoPorUsuarioId = creadoPorUsuarioId,
            CreadoEn = ahora,
        };
    }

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
}
