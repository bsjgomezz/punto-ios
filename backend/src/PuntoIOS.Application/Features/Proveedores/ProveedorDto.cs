using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Application.Features.Proveedores;

/// <summary>
/// Proveedor para el personal. <c>Telefono</c> y <c>Nota</c>: null si no se cargaron. <c>Activo</c>: falso si está dado de
/// baja (S29b).
/// </summary>
public sealed record ProveedorDto(Guid Id, string Nombre, string? Telefono = null, string? Nota = null, bool Activo = true)
{
    public static ProveedorDto Desde(Proveedor proveedor) =>
        new(proveedor.Id, proveedor.Nombre, proveedor.Telefono, proveedor.Nota, proveedor.Activo);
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

    /// <summary>El proveedor pedido por id (ficha, edición, baja o alta) no existe en el local.</summary>
    public static Error NoEncontrado() =>
        new(TipoError.NoEncontrado, "proveedor_inexistente", "El proveedor no existe.");

    /// <summary>Al proveedor dado de baja no se le pueden registrar compras (S29b).</summary>
    public static Error ProveedorInactivo() =>
        new(TipoError.Conflicto, "proveedor_inactivo", "El proveedor está dado de baja: volvé a darlo de alta para comprarle.");

    public static Error YaInactivo() =>
        new(TipoError.Conflicto, "proveedor_ya_inactivo", "El proveedor ya está dado de baja.");

    public static Error YaActivo() =>
        new(TipoError.Conflicto, "proveedor_ya_activo", "El proveedor ya está activo.");

    /// <summary>Valida nombre, teléfono y nota tal como llegan; null si están bien.</summary>
    public static Error? Validar(string? nombre, string? telefono, string? nota)
    {
        var limpio = Proveedor.LimpiarNombre(nombre);
        if (limpio.Length == 0)
        {
            return new Error(TipoError.Validacion, "proveedor_invalido", "Escribí el nombre del proveedor.");
        }

        if (limpio.Length > Proveedor.LargoMaximoNombre)
        {
            return new Error(
                TipoError.Validacion,
                "proveedor_invalido",
                $"El nombre del proveedor admite hasta {Proveedor.LargoMaximoNombre} caracteres.");
        }

        if (!Proveedor.TelefonoEsValido(telefono))
        {
            return new Error(
                TipoError.Validacion, "telefono_invalido", $"El teléfono admite hasta {Proveedor.LargoMaximoTelefono} caracteres.");
        }

        if (!Proveedor.NotaEsValida(nota))
        {
            return new Error(TipoError.Validacion, "nota_invalida", $"La nota admite hasta {Proveedor.LargoMaximoNota} caracteres.");
        }

        return null;
    }
}
