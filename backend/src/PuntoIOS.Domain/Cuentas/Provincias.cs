namespace PuntoIOS.Domain.Cuentas;

/// <summary>Provincia del catálogo: código estable (snake_case sin tildes) y nombre para mostrar.</summary>
public sealed record ProvinciaDelCatalogo(string Codigo, string Nombre);

/// <summary>
/// Catálogo de provincias del perfil del cliente (S23.8): las 23 provincias y la Ciudad Autónoma de Buenos Aires, en el
/// orden en que se muestran. La cuenta guarda solo el código.
/// </summary>
public static class Provincias
{
    /// <summary>Largo de la columna: el código más largo ("santiago_del_estero") tiene 19 caracteres.</summary>
    public const int LargoMaximoCodigo = 30;

    private static readonly ProvinciaDelCatalogo[] Lista =
    [
        new("buenos_aires", "Buenos Aires"),
        new("caba", "Ciudad Autónoma de Buenos Aires"),
        new("catamarca", "Catamarca"),
        new("chaco", "Chaco"),
        new("chubut", "Chubut"),
        new("cordoba", "Córdoba"),
        new("corrientes", "Corrientes"),
        new("entre_rios", "Entre Ríos"),
        new("formosa", "Formosa"),
        new("jujuy", "Jujuy"),
        new("la_pampa", "La Pampa"),
        new("la_rioja", "La Rioja"),
        new("mendoza", "Mendoza"),
        new("misiones", "Misiones"),
        new("neuquen", "Neuquén"),
        new("rio_negro", "Río Negro"),
        new("salta", "Salta"),
        new("san_juan", "San Juan"),
        new("san_luis", "San Luis"),
        new("santa_cruz", "Santa Cruz"),
        new("santa_fe", "Santa Fe"),
        new("santiago_del_estero", "Santiago del Estero"),
        new("tierra_del_fuego", "Tierra del Fuego"),
        new("tucuman", "Tucumán"),
    ];

    private static readonly Dictionary<string, string> NombresPorCodigo =
        Lista.ToDictionary(p => p.Codigo, p => p.Nombre, StringComparer.Ordinal);

    /// <summary>Todas las provincias, en el orden en que se muestran.</summary>
    public static IReadOnlyList<ProvinciaDelCatalogo> Catalogo => Lista;

    public static bool Existe(string? codigo) => codigo is not null && NombresPorCodigo.ContainsKey(codigo);

    /// <summary>Nombre para mostrar del código, o null si el código es null o no está en el catálogo.</summary>
    public static string? Nombre(string? codigo) =>
        codigo is not null && NombresPorCodigo.TryGetValue(codigo, out var nombre) ? nombre : null;
}
