using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Application.Features.Proveedores;

public sealed record ProveedorDto(Guid Id, string Nombre)
{
    public static ProveedorDto Desde(Proveedor proveedor) => new(proveedor.Id, proveedor.Nombre);
}

/// <summary>Errores de proveedores que también usan otros casos de uso.</summary>
public static class ErroresDeProveedores
{
    /// <summary>Clave de <see cref="Error.Datos"/> con el proveedor que ya existía (<see cref="ProveedorDto"/>).</summary>
    public const string ClaveProveedor = "proveedor";

    /// <summary>
    /// Ya hay un proveedor con el mismo nombre normalizado: se devuelve el existente para que quien llama lo elija en
    /// vez de cargarlo de nuevo.
    /// </summary>
    public static Error ProveedorExistente(Proveedor? existente) =>
        new(
            TipoError.Conflicto,
            "proveedor_existente",
            "Ese proveedor ya está cargado.",
            new Dictionary<string, object?>
            {
                [ClaveProveedor] = existente is null ? null : ProveedorDto.Desde(existente),
            });

    /// <summary>El proveedor elegido para un repuesto no existe en el local.</summary>
    public static Error ProveedorInexistente() =>
        new(TipoError.Validacion, "proveedor_inexistente", "El proveedor elegido no existe. Elegilo de nuevo de la lista.");
}
