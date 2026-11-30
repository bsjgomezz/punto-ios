using PuntoIOS.Application.Features.Identidad.Puertos;

namespace PuntoIOS.Application.Features.Identidad.ListarRoles;

public sealed class ListarRolesHandler(IRolRepositorio roles)
{
    public async Task<IReadOnlyList<RolDto>> HandleAsync(CancellationToken ct)
    {
        var lista = await roles.ListarAsync(ct);
        var detalles = new List<RolDto>(lista.Count);
        foreach (var rol in lista)
        {
            detalles.Add(RolDto.Desde(rol, await roles.ContarUsuariosAsync(rol.Id, ct)));
        }

        return detalles;
    }
}
