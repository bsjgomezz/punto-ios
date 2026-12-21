namespace PuntoIOS.Domain.Canjes;

/// <summary>Un modelo de iPhone que se puede entregar en canje, con las capacidades que existen para él.</summary>
public sealed record ModeloDeIphone(string Codigo, string Nombre, IReadOnlyList<string> Capacidades);

/// <summary>
/// Lista fija de modelos de iPhone que acepta el plan canje (del iPhone 8 en adelante), del más nuevo al más viejo, con
/// sus capacidades de almacenamiento ("64 GB" … "2 TB"). Verificada contra apple.com y macrumors.com el 2026-12-20.
/// </summary>
public static class ModelosDeIphone
{
    private const string G64 = "64 GB";
    private const string G128 = "128 GB";
    private const string G256 = "256 GB";
    private const string G512 = "512 GB";
    private const string T1 = "1 TB";
    private const string T2 = "2 TB";

    public static readonly IReadOnlyList<ModeloDeIphone> Todos =
    [
        new("iphone_duo", "iPhone Duo", [G256, G512, T1, T2]),
        new("iphone_18_pro_max", "iPhone 18 Pro Max", [G256, G512, T1, T2]),
        new("iphone_18_pro", "iPhone 18 Pro", [G256, G512, T1, T2]),
        new("iphone_17e", "iPhone 17e", [G256, G512]),
        new("iphone_17_pro_max", "iPhone 17 Pro Max", [G256, G512, T1, T2]),
        new("iphone_17_pro", "iPhone 17 Pro", [G256, G512, T1]),
        new("iphone_air", "iPhone Air", [G256, G512, T1]),
        new("iphone_17", "iPhone 17", [G256, G512]),
        new("iphone_16e", "iPhone 16e", [G128, G256, G512]),
        new("iphone_16_pro_max", "iPhone 16 Pro Max", [G256, G512, T1]),
        new("iphone_16_pro", "iPhone 16 Pro", [G128, G256, G512, T1]),
        new("iphone_16_plus", "iPhone 16 Plus", [G128, G256, G512]),
        new("iphone_16", "iPhone 16", [G128, G256, G512]),
        new("iphone_15_pro_max", "iPhone 15 Pro Max", [G256, G512, T1]),
        new("iphone_15_pro", "iPhone 15 Pro", [G128, G256, G512, T1]),
        new("iphone_15_plus", "iPhone 15 Plus", [G128, G256, G512]),
        new("iphone_15", "iPhone 15", [G128, G256, G512]),
        new("iphone_14_pro_max", "iPhone 14 Pro Max", [G128, G256, G512, T1]),
        new("iphone_14_pro", "iPhone 14 Pro", [G128, G256, G512, T1]),
        new("iphone_14_plus", "iPhone 14 Plus", [G128, G256, G512]),
        new("iphone_14", "iPhone 14", [G128, G256, G512]),
        new("iphone_se_3", "iPhone SE (3.ª generación)", [G64, G128, G256]),
        new("iphone_13_pro_max", "iPhone 13 Pro Max", [G128, G256, G512, T1]),
        new("iphone_13_pro", "iPhone 13 Pro", [G128, G256, G512, T1]),
        new("iphone_13", "iPhone 13", [G128, G256, G512]),
        new("iphone_13_mini", "iPhone 13 mini", [G128, G256, G512]),
        new("iphone_12_pro_max", "iPhone 12 Pro Max", [G128, G256, G512]),
        new("iphone_12_pro", "iPhone 12 Pro", [G128, G256, G512]),
        new("iphone_12", "iPhone 12", [G64, G128, G256]),
        new("iphone_12_mini", "iPhone 12 mini", [G64, G128, G256]),
        new("iphone_se_2", "iPhone SE (2.ª generación)", [G64, G128, G256]),
        new("iphone_11_pro_max", "iPhone 11 Pro Max", [G64, G256, G512]),
        new("iphone_11_pro", "iPhone 11 Pro", [G64, G256, G512]),
        new("iphone_11", "iPhone 11", [G64, G128, G256]),
        new("iphone_xs_max", "iPhone XS Max", [G64, G256, G512]),
        new("iphone_xs", "iPhone XS", [G64, G256, G512]),
        new("iphone_xr", "iPhone XR", [G64, G128, G256]),
        new("iphone_x", "iPhone X", [G64, G256]),
        new("iphone_8_plus", "iPhone 8 Plus", [G64, G128, G256]),
        new("iphone_8", "iPhone 8", [G64, G128, G256]),
    ];

    private static readonly IReadOnlyDictionary<string, ModeloDeIphone> PorCodigo =
        Todos.ToDictionary(m => m.Codigo, StringComparer.Ordinal);

    /// <summary>El modelo con ese código, o null si no está en la lista.</summary>
    public static ModeloDeIphone? Buscar(string? codigo) =>
        codigo is not null && PorCodigo.TryGetValue(codigo, out var modelo) ? modelo : null;

    /// <summary>La capacidad existe para ese modelo (texto exacto, p. ej. "128 GB").</summary>
    public static bool CapacidadValida(string? codigo, string? capacidad) =>
        capacidad is not null && Buscar(codigo) is { } modelo && modelo.Capacidades.Contains(capacidad, StringComparer.Ordinal);
}
