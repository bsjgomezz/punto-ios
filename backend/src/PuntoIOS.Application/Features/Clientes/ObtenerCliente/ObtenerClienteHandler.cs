using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;

namespace PuntoIOS.Application.Features.Clientes.ObtenerCliente;

/// <summary>
/// Ficha de un cliente, con su cuenta web. A diferencia del listado, también devuelve una ficha anulada (S23.8b), con
/// los datos de la anulación, para mostrar el aviso y el enlace a la ficha que la reemplazó.
/// </summary>
public sealed class ObtenerClienteHandler(IClienteRepositorio clientes, ICuentaClienteRepositorio cuentas)
{
    public async Task<Resultado<ClienteDto>> HandleAsync(Guid id, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(id, ct);
        return cliente is null
            ? Resultado<ClienteDto>.Falla(ClienteValidacion.ClienteInexistente)
            : Resultado<ClienteDto>.Ok(await FichasDeClientes.ArmarAsync(cliente, clientes, cuentas, ct));
    }
}
