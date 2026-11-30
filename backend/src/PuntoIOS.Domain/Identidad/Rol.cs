using System.Globalization;
using System.Text;

namespace PuntoIOS.Domain.Identidad;

/// <summary>Rol configurable: agrupa permisos. Los roles de sistema no se pueden eliminar.</summary>
public sealed class Rol
{
    public const int NombreMinimo = 2;
    public const int NombreMaximo = 50;
    public const int DescripcionMaxima = 200;

    private readonly List<RolPermiso> _permisos = [];

    private Rol()
    {
    }

    public Rol(Guid id, string nombre, string descripcion, bool esDeSistema)
    {
        Id = id;
        Nombre = nombre.Trim();
        NombreNormalizado = NormalizarNombre(nombre);
        Descripcion = descripcion.Trim();
        EsDeSistema = esDeSistema;
    }

    public Guid Id { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    /// <summary>Nombre sin mayúsculas ni acentos: se usa para el índice único de la base.</summary>
    public string NombreNormalizado { get; private set; } = string.Empty;

    public string Descripcion { get; private set; } = string.Empty;

    public bool EsDeSistema { get; private set; }

    public bool EsAdministrador => Id == RolesDeSistema.AdministradorId;

    /// <summary>Identificador de transacción de PostgreSQL (<c>xmin</c>), usado como control optimista.</summary>
    public uint Version { get; private set; }

    public IReadOnlyCollection<RolPermiso> Permisos => _permisos;

    /// <summary>Cambia el nombre y/o la descripción. El nombre se recorta y se valida sin tildes.</summary>
    public void Renombrar(string nombre, string descripcion)
    {
        var nombreRecortado = nombre?.Trim() ?? string.Empty;
        if (nombreRecortado.Length is < NombreMinimo or > NombreMaximo)
        {
            throw new ArgumentException(
                $"El nombre del rol debe tener entre {NombreMinimo} y {NombreMaximo} caracteres.", nameof(nombre));
        }

        var descripcionRecortada = descripcion?.Trim() ?? string.Empty;
        if (descripcionRecortada.Length > DescripcionMaxima)
        {
            throw new ArgumentException(
                $"La descripción del rol no puede superar los {DescripcionMaxima} caracteres.", nameof(descripcion));
        }

        Nombre = nombreRecortado;
        NombreNormalizado = NormalizarNombre(nombreRecortado);
        Descripcion = descripcionRecortada;
    }

    /// <summary>Reemplaza todos los permisos del rol. Los códigos deben existir y no repetirse.</summary>
    public void ReemplazarPermisos(IEnumerable<string> codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        var lista = codigos.ToList();
        if (lista.Count != lista.Distinct(StringComparer.Ordinal).Count())
        {
            throw new ArgumentException("Los permisos no se pueden repetir.", nameof(codigos));
        }

        if (lista.Any(c => !PuntoIOS.Domain.Identidad.Permisos.Catalogo.ContainsKey(c)))
        {
            throw new ArgumentException("Uno de los permisos no existe en el catálogo.", nameof(codigos));
        }

        _permisos.Clear();
        foreach (var codigo in lista)
        {
            Conceder(codigo);
        }
    }

    public void Conceder(string permiso)
    {
        if (!Concede(permiso))
        {
            _permisos.Add(new RolPermiso(Id, permiso));
        }
    }

    public bool Concede(string permiso) => _permisos.Any(p => p.PermisoCodigo == permiso);

    public IReadOnlyList<string> CodigosDePermisos() =>
        _permisos.Select(p => p.PermisoCodigo).OrderBy(c => c, StringComparer.Ordinal).ToList();

    public static string NormalizarNombre(string nombre)
    {
        var descompuesto = (nombre ?? string.Empty).Trim().Normalize(NormalizationForm.FormD);
        var resultado = new StringBuilder(descompuesto.Length);
        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                resultado.Append(char.ToLowerInvariant(caracter));
            }
        }

        return resultado.ToString().Normalize(NormalizationForm.FormC);
    }
}
