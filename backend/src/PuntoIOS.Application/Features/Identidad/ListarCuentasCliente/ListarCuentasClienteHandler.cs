using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.Identidad.ListarCuentasCliente;

/// <summary>DTO propio del listado de cuentas de cliente: nunca se exponen datos de Firebase ni del personal.</summary>
public sealed record CuentaClienteDto(
    Guid Id,
    string Email,
    string? Nombre,
    bool EmailVerificado,
    DateTimeOffset CreadaEn,
    DateTimeOffset UltimoIngresoEn)
{
    public static CuentaClienteDto Desde(CuentaCliente cuenta) =>
        new(cuenta.Id, cuenta.Email, cuenta.Nombre, cuenta.EmailVerificado, cuenta.CreadaEn, cuenta.UltimoIngresoEn);
}

public sealed class ListarCuentasClienteHandler(ICuentaClienteRepositorio cuentas)
{
    public async Task<PagedResult<CuentaClienteDto>> HandleAsync(
        string buscar,
        PageRequest pagina,
        OrdenCuentasCliente.OpcionesOrden orden,
        CancellationToken ct)
    {
        var resultado = await cuentas.ListarAsync(buscar, pagina, orden, ct);
        return new PagedResult<CuentaClienteDto>(
            resultado.Items.Select(CuentaClienteDto.Desde).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount);
    }
}
