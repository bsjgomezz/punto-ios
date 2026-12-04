using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.Clientes;

/// <summary>
/// Ficha de cliente. <c>CuentaWeb</c>: la cuenta web vinculada (S23.8b), o null. <c>Anulada</c>: datos de la anulación si
/// la ficha está anulada, o null.
/// </summary>
public sealed record ClienteDto(
    Guid Id,
    string Nombre,
    string Apellido,
    string Telefono,
    string? Email,
    string? Direccion,
    string? Observaciones,
    DateTimeOffset CreadoEn,
    DateTimeOffset? CodigoSeguimientoGeneradoEn = null,
    CuentaWebVinculadaDto? CuentaWeb = null,
    FichaAnuladaDto? Anulada = null)
{
    /// <remarks>El código de seguimiento nunca viaja en este DTO: se pide aparte y queda registrado.</remarks>
    public static ClienteDto Desde(Cliente c) => Desde(c, null, null);

    /// <summary>
    /// Con la cuenta web vinculada (si hay) y, si la ficha está anulada, la ficha que la reemplazó (para mostrar su nombre).
    /// </summary>
    public static ClienteDto Desde(Cliente c, CuentaCliente? cuentaWeb, Cliente? reemplazo) =>
        new(
            c.Id,
            c.Nombre,
            c.Apellido,
            c.Telefono,
            c.Email,
            c.Direccion,
            c.Observaciones,
            c.CreadoEn,
            c.CodigoSeguimientoGeneradoEn,
            CuentaWebVinculadaDto.Desde(cuentaWeb),
            FichaAnuladaDto.Desde(c, reemplazo));
}

/// <summary>Datos mínimos para reconocer a un cliente existente (p. ej. al avisar de un teléfono repetido).</summary>
public sealed record ClienteResumenDto(
    Guid Id,
    string Nombre,
    string Apellido,
    string Telefono,
    CuentaWebVinculadaDto? CuentaWeb = null,
    FichaAnuladaDto? Anulada = null)
{
    public static ClienteResumenDto Desde(Cliente c) => Desde(c, null, null);

    public static ClienteResumenDto Desde(Cliente c, CuentaCliente? cuentaWeb, Cliente? reemplazo) =>
        new(c.Id, c.Nombre, c.Apellido, c.Telefono, CuentaWebVinculadaDto.Desde(cuentaWeb), FichaAnuladaDto.Desde(c, reemplazo));
}

/// <summary>Cuenta web vinculada con la ficha (S23.8b): solo el id y el email, nunca datos de Firebase.</summary>
public sealed record CuentaWebVinculadaDto(Guid Id, string Email)
{
    public static CuentaWebVinculadaDto? Desde(CuentaCliente? cuenta) => cuenta is null ? null : new(cuenta.Id, cuenta.Email);
}

/// <summary>
/// Anulación de una ficha (S23.8b): cuándo y qué ficha la reemplazó. <c>ReemplazadaPorNombre</c> es "Apellido, Nombre" de
/// esa ficha (null si no se pudo leer).
/// </summary>
public sealed record FichaAnuladaDto(DateTimeOffset En, Guid? ReemplazadaPorId, string? ReemplazadaPorNombre)
{
    public static FichaAnuladaDto? Desde(Cliente c, Cliente? reemplazo) =>
        c.AnuladaEn is not { } en
            ? null
            : new(
                en,
                c.ReemplazadaPorClienteId,
                reemplazo is not null && reemplazo.Id == c.ReemplazadaPorClienteId
                    ? $"{reemplazo.Apellido}, {reemplazo.Nombre}"
                    : null);
}
