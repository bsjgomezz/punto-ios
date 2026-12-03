using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.MiCuenta;

/// <summary>
/// Perfil de la cuenta de cliente tal como lo ve su dueño en <c>/mi-cuenta</c> (S23.8). <c>FotoVersion</c>: ticks de la
/// última vez que cambió la foto (null sin foto), para que el navegador no muestre una vieja de su caché.
/// <c>ClienteNombre</c>: nombre de pila de la ficha vinculada, para "Vinculada con la ficha de {nombre}". Nunca lleva ids,
/// teléfono, notas ni otros datos de la ficha del taller.
/// </summary>
public sealed record PerfilDto(
    string Email,
    string? Nombre,
    string? Apellido,
    string? Telefono,
    string? Localidad,
    string? Provincia,
    string? ProvinciaNombre,
    bool TieneFoto,
    long? FotoVersion,
    bool Vinculada,
    string? ClienteNombre)
{
    /// <param name="clienteNombre">Nombre de pila de la ficha vinculada (null si no está vinculada).</param>
    public static PerfilDto Desde(CuentaCliente cuenta, string? clienteNombre) =>
        new(
            cuenta.Email,
            cuenta.Nombre,
            cuenta.Apellido,
            cuenta.Telefono,
            cuenta.Localidad,
            cuenta.Provincia,
            Provincias.Nombre(cuenta.Provincia),
            cuenta.TieneFoto,
            cuenta.FotoActualizadaEn?.UtcTicks,
            cuenta.EstaVinculada,
            cuenta.EstaVinculada ? clienteNombre : null);
}

/// <summary>Una provincia del catálogo, para el selector del perfil.</summary>
public sealed record ProvinciaDto(string Codigo, string Nombre);
