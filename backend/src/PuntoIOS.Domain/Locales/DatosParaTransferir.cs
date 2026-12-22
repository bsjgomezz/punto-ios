using System.Text.RegularExpressions;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Domain.Locales;

/// <summary>
/// Datos bancarios del local para que el cliente pague un pedido por transferencia. Se arman con
/// <see cref="Normalizar"/>, que limpia cada dato y rechaza los que no valen; el CBU y el CUIT quedan solo con dígitos.
/// </summary>
public sealed record DatosParaTransferir(string Alias, string Cbu, string Titular, string Banco, string? Cuit)
{
    public const int LargoMinimoAlias = 6;
    public const int LargoMaximoAlias = 20;
    public const int LargoCbu = 22;
    public const int LargoMinimoTitular = 3;
    public const int LargoMaximoTitular = 100;
    public const int LargoMinimoBanco = 2;
    public const int LargoMaximoBanco = 60;
    public const int LargoCuit = 11;

    /// <summary>Largo del primer bloque del CBU (banco y sucursal), con su dígito verificador al final.</summary>
    private const int LargoPrimerBloqueCbu = 8;

    private static readonly Regex FormatoAlias =
        new($@"^[A-Za-z0-9.\-]{{{LargoMinimoAlias},{LargoMaximoAlias}}}$", RegexOptions.CultureInvariant);

    private static readonly int[] PesosPrimerBloqueCbu = [7, 1, 3, 9, 7, 1, 3];
    private static readonly int[] PesosSegundoBloqueCbu = [3, 9, 7, 1, 3, 9, 7, 1, 3, 9, 7, 1, 3];
    private static readonly int[] PesosCuit = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];

    /// <summary>Solo los dígitos del texto ("20-12345678-6" → "20123456786"), o null si no tiene ninguno.</summary>
    public static string? NormalizarDigitos(string? texto)
    {
        var digitos = new string((texto ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        return digitos.Length == 0 ? null : digitos;
    }

    public static bool AliasEsValido(string? alias) => FormatoAlias.IsMatch((alias ?? string.Empty).Trim());

    /// <summary>22 dígitos (se ignoran espacios y guiones) y los verificadores de sus dos bloques.</summary>
    public static bool CbuEsValido(string? cbu) =>
        NormalizarDigitos(cbu) is { Length: LargoCbu } digitos
        && BloqueValido(digitos.AsSpan(0, LargoPrimerBloqueCbu), PesosPrimerBloqueCbu)
        && BloqueValido(digitos.AsSpan(LargoPrimerBloqueCbu), PesosSegundoBloqueCbu);

    /// <summary>11 dígitos (se ignoran espacios y guiones) y el verificador. El vacío no es un CUIT válido.</summary>
    public static bool CuitEsValido(string? cuit)
    {
        if (NormalizarDigitos(cuit) is not { Length: LargoCuit } digitos)
        {
            return false;
        }

        // Un verificador 10 no existe: nunca coincide con el último dígito.
        var verificador = (11 - (SumaPonderada(digitos, PesosCuit) % 11)) % 11;
        return verificador == digitos[^1] - '0';
    }

    /// <summary>Códigos de los datos que no valen, siempre en el mismo orden (vacío si está todo bien). El CUIT es opcional.</summary>
    public static IReadOnlyList<string> CamposInvalidos(
        string? alias, string? cbu, string? titular, string? banco, string? cuit)
    {
        var campos = new List<string>();
        if (!AliasEsValido(alias))
        {
            campos.Add("alias");
        }

        if (!CbuEsValido(cbu))
        {
            campos.Add("cbu");
        }

        if (Producto.Limpiar(titular).Length is < LargoMinimoTitular or > LargoMaximoTitular)
        {
            campos.Add("titular");
        }

        if (Producto.Limpiar(banco).Length is < LargoMinimoBanco or > LargoMaximoBanco)
        {
            campos.Add("banco");
        }

        if (!string.IsNullOrWhiteSpace(cuit) && !CuitEsValido(cuit))
        {
            campos.Add("cuit");
        }

        return campos;
    }

    /// <summary>Los datos listos para guardar. Lanza <see cref="ArgumentException"/> si alguno no es válido.</summary>
    public static DatosParaTransferir Normalizar(
        string? alias, string? cbu, string? titular, string? banco, string? cuit)
    {
        var invalidos = CamposInvalidos(alias, cbu, titular, banco, cuit);
        if (invalidos.Count > 0)
        {
            throw new ArgumentException($"Datos para transferir inválidos: {string.Join(", ", invalidos)}.");
        }

        return new DatosParaTransferir(
            alias!.Trim(),
            NormalizarDigitos(cbu)!,
            Producto.Limpiar(titular),
            Producto.Limpiar(banco),
            NormalizarDigitos(cuit));
    }

    /// <summary>El último dígito del bloque verifica a los anteriores.</summary>
    private static bool BloqueValido(ReadOnlySpan<char> bloque, ReadOnlySpan<int> pesos) =>
        (10 - (SumaPonderada(bloque, pesos) % 10)) % 10 == bloque[pesos.Length] - '0';

    private static int SumaPonderada(ReadOnlySpan<char> digitos, ReadOnlySpan<int> pesos)
    {
        var suma = 0;
        for (var i = 0; i < pesos.Length; i++)
        {
            suma += (digitos[i] - '0') * pesos[i];
        }

        return suma;
    }
}
