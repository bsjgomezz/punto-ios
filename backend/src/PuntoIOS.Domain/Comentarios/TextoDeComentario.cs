using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PuntoIOS.Domain.Comentarios;

/// <summary>
/// Reglas del texto de un comentario. Se guarda como texto plano, tal como queda después de <see cref="Limpiar"/>, y se
/// mide en caracteres a la vista: un emoji compuesto o una letra con tilde cuentan uno.
/// </summary>
public static partial class TextoDeComentario
{
    public const int LargoMinimo = 10;
    public const int LargoMaximo = 500;

    /// <summary>Tope de lo que se guarda. Un solo carácter a la vista puede ocupar muchas unidades (emojis unidos).</summary>
    public const int LargoMaximoGuardado = 4_000;

    /// <summary>Más que esto ni se procesa: aunque fueran todos espacios, no lo escribió una persona.</summary>
    private const int LargoMaximoEscrito = 20_000;

    /// <summary>Tildes seguidas sobre una misma letra; las demás se descartan (texto que se sale del renglón).</summary>
    private const int MaximoDeMarcasSeguidas = 2;

    private const int SelectorDeEmoji = 0xFE0F;
    private const int UnionDeEmojis = 0x200D;

    /// <summary>
    /// El texto sin espacios en los extremos ni repetidos, con un renglón en blanco como mucho, sin caracteres de control ni
    /// invisibles y con cada tilde unida a su letra. Vacío si no queda nada o si es desmesurado.
    /// </summary>
    public static string Limpiar(string? texto)
    {
        if (string.IsNullOrEmpty(texto) || texto.Length > LargoMaximoEscrito)
        {
            return string.Empty;
        }

        // EnumerateRunes cambia el UTF-16 roto por U+FFFD, que se descarta: Normalize fallaría con él.
        var runas = SinInvisibles(texto).Normalize(NormalizationForm.FormC).EnumerateRunes().ToList();
        var limpio = new StringBuilder(texto.Length);
        var marcas = 0;
        var espacio = false;
        var renglones = 0;
        for (var i = 0; i < runas.Count; i++)
        {
            var runa = runas[i];
            if (runa.Value == '\n')
            {
                renglones++;
                continue;
            }

            if (Rune.IsWhiteSpace(runa))
            {
                espacio = true;
                continue;
            }

            var esMarca = EsMarca(runa);
            marcas = esMarca ? marcas + 1 : 0;
            if (marcas > MaximoDeMarcasSeguidas
                || (runa.Value == UnionDeEmojis && !(i > 0 && i + 1 < runas.Count && EsDeEmoji(runas[i - 1]) && EsDeEmoji(runas[i + 1]))))
            {
                continue;
            }

            if (limpio.Length > 0 && renglones > 0)
            {
                limpio.Append('\n', Math.Min(renglones, 2));
            }
            else if (limpio.Length > 0 && espacio)
            {
                limpio.Append(' ');
            }

            renglones = 0;
            espacio = false;
            limpio.Append(runa.ToString());
        }

        return limpio.ToString();
    }

    /// <summary>Caracteres a la vista.</summary>
    public static int Largo(string texto) => new StringInfo(texto).LengthInTextElements;

    /// <summary>
    /// De un texto ya limpio: de 10 a 500 caracteres, con alguna letra, número o emoji y sin ser siempre el mismo carácter.
    /// </summary>
    public static bool EsValido(string limpio)
    {
        ArgumentNullException.ThrowIfNull(limpio);
        return limpio.Length is > 0 and <= LargoMaximoGuardado
            && Largo(limpio) is >= LargoMinimo and <= LargoMaximo
            && limpio.EnumerateRunes().Any(r => Rune.IsLetterOrDigit(r) || Rune.GetUnicodeCategory(r) == UnicodeCategory.OtherSymbol)
            && limpio.EnumerateRunes().Where(r => !Rune.IsWhiteSpace(r) && !EsMarca(r)).Distinct().Skip(1).Any();
    }

    /// <summary>
    /// Si un texto ya limpio lleva un enlace, con o sin http: "https://…", "www.…" o "dominio.com" (también un email). Un
    /// punto sin espacio después ("iPhone.Excelente", "10.000") no lo es: se mira que siga una terminación de dominio
    /// conocida, y las que además son palabras ("perfecto.es muy…", "genial.Online…") piden algo más para contar.
    /// </summary>
    public static bool TieneEnlace(string limpio)
    {
        ArgumentNullException.ThrowIfNull(limpio);

        // FormKC lleva las letras y los puntos "anchos" a los comunes: "sitio．com" también es un enlace.
        var texto = limpio.Normalize(NormalizationForm.FormKC).Replace('。', '.');
        return Direccion().IsMatch(texto)
            || DominioConocido().IsMatch(texto)
            || DominioEnMinusculas().IsMatch(texto)
            || DominioConRuta().IsMatch(texto);
    }

    [GeneratedRegex(@"://|(?<![\p{L}\p{N}])(?:www\s?\.|(?:wa|t|fb|m)\.me(?![\p{L}\p{N}]))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Direccion();

    [GeneratedRegex(
        @"[\p{L}\p{N}]\.(?:com|net|org|edu|gob|gov|info|biz|ar|br|cl|co|mx|uk|eu|ru|cn|tk|io|ly|gg|gl|gle|cc|xyz|link|site|website|store|shop|app|dev|click)(?![\p{L}\p{N}])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DominioConocido();

    /// <summary>Terminaciones que son también palabras corrientes: con mayúscula empiezan una oración.</summary>
    [GeneratedRegex(@"[\p{L}\p{N}]\.(?:online|web|club|blog|live|page)(?![\p{L}\p{N}])", RegexOptions.CultureInvariant)]
    private static partial Regex DominioEnMinusculas();

    /// <summary>Terminaciones que en castellano arrancan una oración: solo cuentan seguidas de una ruta.</summary>
    [GeneratedRegex(
        @"[\p{L}\p{N}]\.(?:es|me|de|la|si|no|al|su|tv|us|uy|pe|py|bo|ve|ec|be|to|in|is|it|at|so|fm|im|id|ai|ee|vip|top|pro|st|sh|ws)/[\p{L}\p{N}]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DominioConRuta();

    /// <summary>Saca controles e invisibles y deja un solo tipo de salto de renglón. No toca la unión de emojis.</summary>
    private static string SinInvisibles(string texto)
    {
        var visible = new StringBuilder(texto.Length);
        foreach (var runa in texto.Replace("\r\n", "\n", StringComparison.Ordinal).EnumerateRunes())
        {
            if (runa.Value is '\n' or '\r' or 0x2028 or 0x2029)
            {
                visible.Append('\n');
            }
            else if (Rune.IsWhiteSpace(runa))
            {
                visible.Append(' ');
            }
            else if (runa.Value == UnionDeEmojis || !EsInvisible(runa))
            {
                visible.Append(runa.ToString());
            }
        }

        return visible.ToString();
    }

    /// <summary>Controles, marcas de dirección, espacios de ancho cero y rellenos que figuran como letra pero no se ven.</summary>
    internal static bool EsInvisible(Rune runa) =>
        Rune.GetUnicodeCategory(runa) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse
        || runa.Value is 0xFFFD or 0x034F or 0x115F or 0x1160 or 0x17B4 or 0x17B5 or 0x2800 or 0x3164 or 0xFFA0
            or (>= 0x180B and <= 0x180F);

    private static bool EsMarca(Rune runa) =>
        Rune.GetUnicodeCategory(runa) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;

    /// <summary>Lo que puede ir a los lados de una unión de emojis: el emoji, su tono de piel o su selector.</summary>
    private static bool EsDeEmoji(Rune runa) =>
        runa.Value == SelectorDeEmoji
        || Rune.GetUnicodeCategory(runa) is UnicodeCategory.OtherSymbol or UnicodeCategory.ModifierSymbol;
}
