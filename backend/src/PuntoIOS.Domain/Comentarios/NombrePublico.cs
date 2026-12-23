using System.Globalization;
using System.Text;

namespace PuntoIOS.Domain.Comentarios;

/// <summary>
/// Cómo aparece una persona en la web: su primer nombre y la inicial del apellido ("Ana P."). Nunca el apellido completo,
/// un email ni un teléfono, aunque los hayan escrito en el nombre: la cuenta de Google suele traer "Ana Pérez" en un solo
/// campo. Sin nombre usable, <see cref="SinNombre"/>.
/// </summary>
public static class NombrePublico
{
    public const string SinNombre = "Cliente";

    /// <summary>Largo máximo del primer nombre; con la inicial y sus signos entra en la columna.</summary>
    private const int LargoMaximoDelNombre = 30;

    public const int LargoMaximo = 40;

    public static string Desde(string? nombre, string? apellido) => Armar(nombre, apellido) ?? SinNombre;

    /// <summary>El primero que tenga un nombre usable (el de la cuenta y, si no, el de la ficha).</summary>
    public static string PrimeroUsable(params (string? Nombre, string? Apellido)[] candidatos)
    {
        ArgumentNullException.ThrowIfNull(candidatos);
        return candidatos.Select(c => Armar(c.Nombre, c.Apellido)).FirstOrDefault(n => n is not null) ?? SinNombre;
    }

    private static string? Armar(string? nombre, string? apellido)
    {
        var nombres = Palabras(nombre);
        var apellidos = Palabras(apellido);
        if (nombres.Count == 0)
        {
            return null;
        }

        // Quien escribió el apellido también en el nombre ("Pérez Ana") no lo tiene que ver publicado.
        var primero = nombres.FirstOrDefault(n => !apellidos.Any(a => SonIguales(a, n))) ?? nombres[0];
        var delApellido = apellidos.Count > 0 ? apellidos[0] : nombres.Count > 1 ? nombres[^1] : null;

        var publico = EnMayuscula(primero);
        return delApellido is null || ReferenceEquals(delApellido, primero) ? publico : $"{publico} {EnMayuscula(delApellido).EnumerateRunes().First()}.";
    }

    /// <summary>Las palabras que son un nombre: el tramo de letras de cada una. Las que parecen un email o un enlace, no.</summary>
    private static List<string> Palabras(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return [];
        }

        // Por runas y sin invisibles: Normalize falla con UTF-16 roto.
        var visible = string.Concat(texto.EnumerateRunes()
            .Where(r => Rune.IsWhiteSpace(r) || !TextoDeComentario.EsInvisible(r))
            .Select(r => r.ToString()));
        return visible.Normalize(NormalizationForm.FormC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.Contains('@') && !TextoDeComentario.TieneEnlace(p))
            .Select(TramoDeLetras)
            .Where(p => p.Length > 0)
            .ToList();
    }

    private static string TramoDeLetras(string palabra)
    {
        var tramo = new StringBuilder();
        var largo = 0;
        foreach (var runa in palabra.EnumerateRunes().SkipWhile(r => !Rune.IsLetter(r)))
        {
            var sigue = Rune.IsLetter(runa) || runa.Value is '\'' or '’' or '-';
            if (!sigue || largo == LargoMaximoDelNombre)
            {
                break;
            }

            tramo.Append(runa.ToString());
            largo += runa.Utf16SequenceLength;
        }

        return tramo.ToString().TrimEnd('\'', '’', '-');
    }

    private static string EnMayuscula(string palabra)
    {
        var primera = palabra.EnumerateRunes().First();
        return Rune.ToUpperInvariant(primera) + palabra[primera.Utf16SequenceLength..];
    }

    private static bool SonIguales(string a, string b) =>
        string.Compare(a, b, CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0;
}
