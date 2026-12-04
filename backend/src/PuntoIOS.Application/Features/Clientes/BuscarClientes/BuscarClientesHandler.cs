using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;

namespace PuntoIOS.Application.Features.Clientes.BuscarClientes;

/// <summary>Listado y búsqueda de fichas (sin las anuladas), cada una con su cuenta web si tiene (S23.8b).</summary>
public sealed class BuscarClientesHandler(IClienteRepositorio clientes, ICuentaClienteRepositorio cuentas)
{
    public async Task<PagedResult<ClienteDto>> HandleAsync(string? texto, PageRequest pagina, CancellationToken ct)
    {
        var resultado = await clientes.BuscarAsync(texto?.Trim(), pagina, ct);
        return new PagedResult<ClienteDto>(
            await FichasDeClientes.ArmarAsync(resultado.Items, clientes, cuentas, ct),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount);
    }
}
