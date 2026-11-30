using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad.Comun;

/// <summary>Validación compartida por el alta y la edición de roles.</summary>
internal static class ValidadorDeRol
{
    public static Error? Validar(string nombre, string descripcion, IEnumerable<string> permisos)
    {
        var nombreRecortado = nombre?.Trim() ?? string.Empty;
        if (nombreRecortado.Length is < Rol.NombreMinimo or > Rol.NombreMaximo)
        {
            return new Error(
                TipoError.EntidadNoProcesable,
                "rol_invalido",
                $"El nombre del rol debe tener entre {Rol.NombreMinimo} y {Rol.NombreMaximo} caracteres.");
        }

        var descripcionRecortada = descripcion?.Trim() ?? string.Empty;
        if (descripcionRecortada.Length > Rol.DescripcionMaxima)
        {
            return new Error(
                TipoError.EntidadNoProcesable,
                "rol_invalido",
                $"La descripción del rol no puede superar los {Rol.DescripcionMaxima} caracteres.");
        }

        var codigos = permisos?.ToList() ?? [];
        if (codigos.Count != codigos.Distinct(StringComparer.Ordinal).Count())
        {
            return new Error(
                TipoError.EntidadNoProcesable, "rol_invalido", "Los permisos no se pueden repetir.");
        }

        var desconocidos = codigos.Where(c => !Permisos.Catalogo.ContainsKey(c)).Order(StringComparer.Ordinal).ToList();
        if (desconocidos.Count > 0)
        {
            return new Error(
                TipoError.EntidadNoProcesable,
                "permiso_inexistente",
                $"No existe el permiso {desconocidos[0]}.");
        }

        return null;
    }
}
