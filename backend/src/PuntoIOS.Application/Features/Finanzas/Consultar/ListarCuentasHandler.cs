using PuntoIOS.Application.Features.Finanzas.Puertos;

namespace PuntoIOS.Application.Features.Finanzas.Consultar;

/// <param name="Saldo">Ingresos − egresos de la cuenta, según el libro de movimientos (S31).</param>
public sealed record CuentaDeDineroDto(Guid Id, string Nombre, string Codigo, bool EsEfectivo, bool Activa, decimal Saldo);

/// <summary>Cuentas de dinero del local con su saldo (<c>GET /finanzas/cuentas</c>): Efectivo primero, después por nombre.</summary>
public sealed class ListarCuentasHandler(IFinanzasRepositorio finanzas)
{
    public async Task<IReadOnlyList<CuentaDeDineroDto>> HandleAsync(CancellationToken ct)
    {
        var cuentas = await finanzas.ListarCuentasAsync(ct);
        var saldos = await finanzas.SaldosPorCuentaAsync(ct);
        return cuentas
            .Select(c => new CuentaDeDineroDto(c.Id, c.Nombre, c.Codigo, c.EsEfectivo, c.Activa, saldos.GetValueOrDefault(c.Id)))
            .ToList();
    }
}
