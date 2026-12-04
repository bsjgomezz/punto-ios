using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.Clientes;

/// <summary>
/// Arma los DTO de fichas con su cuenta web vinculada y, si están anuladas, el nombre de la ficha que las reemplazó
/// (S23.8b). Una consulta por las cuentas de toda la lista y otra por los reemplazos (solo si hay fichas anuladas).
/// </summary>
internal static class FichasDeClientes
{
    public static async Task<IReadOnlyList<ClienteDto>> ArmarAsync(
        IReadOnlyList<Cliente> lista, IClienteRepositorio clientes, ICuentaClienteRepositorio cuentas, CancellationToken ct)
    {
        var (porCliente, reemplazos) = await RelacionadosAsync(lista, clientes, cuentas, ct);
        return lista
            .Select(c => ClienteDto.Desde(c, porCliente.GetValueOrDefault(c.Id), Reemplazo(c, reemplazos)))
            .ToList();
    }

    public static async Task<ClienteDto> ArmarAsync(
        Cliente cliente, IClienteRepositorio clientes, ICuentaClienteRepositorio cuentas, CancellationToken ct) =>
        (await ArmarAsync([cliente], clientes, cuentas, ct))[0];

    public static async Task<IReadOnlyList<ClienteResumenDto>> ResumenesAsync(
        IReadOnlyList<Cliente> lista, IClienteRepositorio clientes, ICuentaClienteRepositorio cuentas, CancellationToken ct)
    {
        var (porCliente, reemplazos) = await RelacionadosAsync(lista, clientes, cuentas, ct);
        return lista
            .Select(c => ClienteResumenDto.Desde(c, porCliente.GetValueOrDefault(c.Id), Reemplazo(c, reemplazos)))
            .ToList();
    }

    private static Cliente? Reemplazo(Cliente c, IReadOnlyDictionary<Guid, Cliente> reemplazos) =>
        c.ReemplazadaPorClienteId is { } id ? reemplazos.GetValueOrDefault(id) : null;

    private static async Task<(IReadOnlyDictionary<Guid, CuentaCliente> PorCliente, IReadOnlyDictionary<Guid, Cliente> Reemplazos)>
        RelacionadosAsync(
            IReadOnlyList<Cliente> lista, IClienteRepositorio clientes, ICuentaClienteRepositorio cuentas, CancellationToken ct)
    {
        if (lista.Count == 0)
        {
            return (new Dictionary<Guid, CuentaCliente>(), new Dictionary<Guid, Cliente>());
        }

        var porCliente = (await cuentas.ListarPorClienteIdsAsync(lista.Select(c => c.Id), ct))
            .Where(c => c.ClienteId is not null)
            .GroupBy(c => c.ClienteId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var idsReemplazo = lista
            .Where(c => c.ReemplazadaPorClienteId is not null)
            .Select(c => c.ReemplazadaPorClienteId!.Value)
            .Distinct()
            .ToList();
        var reemplazos = idsReemplazo.Count == 0
            ? new Dictionary<Guid, Cliente>()
            : (await clientes.ObtenerPorIdsAsync(idsReemplazo, ct)).ToDictionary(c => c.Id);

        return (porCliente, reemplazos);
    }
}
