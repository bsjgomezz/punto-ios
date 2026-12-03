using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.MiCuenta;

/// <summary>
/// Errores y ayudas comunes de <c>/api/v1/mi-cuenta</c> (S23.8). Todos los casos de uso identifican la cuenta por el uid
/// del token; si no hay cuenta de cliente para ese uid (p. ej. alguien del personal que nunca fue cliente) responden 404
/// <see cref="CuentaInexistente"/>.
/// </summary>
public static class CuentaDelCliente
{
    public const string CuentaInexistente = "cuenta_inexistente";

    public const string SinVincular = "sin_vincular";

    /// <summary>Canal de la auditoría de una respuesta al presupuesto dada desde la cuenta (el portal usa "portal").</summary>
    public const string CanalCuenta = "cuenta";

    internal static readonly Error ErrorCuentaInexistente =
        new(TipoError.NoEncontrado, CuentaInexistente, "No encontramos tu cuenta de cliente.");

    internal static readonly Error ErrorSinVincular =
        new(
            TipoError.NoEncontrado,
            SinVincular,
            "Tu cuenta todavía no está vinculada con tus reparaciones. Vinculala con tu código de seguimiento.");

    /// <summary>Perfil con el nombre de pila de la ficha vinculada (una consulta más solo si está vinculada).</summary>
    internal static async Task<PerfilDto> ArmarPerfilAsync(
        CuentaCliente cuenta, IClienteRepositorio clientes, CancellationToken ct)
    {
        string? clienteNombre = null;
        if (cuenta.ClienteId is { } clienteId)
        {
            clienteNombre = (await clientes.ObtenerPorIdAsync(clienteId, ct))?.Nombre;
        }

        return PerfilDto.Desde(cuenta, clienteNombre);
    }
}
