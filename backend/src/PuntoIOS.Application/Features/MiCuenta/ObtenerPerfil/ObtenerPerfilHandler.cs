using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;

namespace PuntoIOS.Application.Features.MiCuenta.ObtenerPerfil;

/// <summary>Perfil de la cuenta de cliente del uid del token (<c>GET /mi-cuenta/perfil</c>).</summary>
public sealed class ObtenerPerfilHandler(ICuentaClienteRepositorio cuentas, IClienteRepositorio clientes)
{
    public async Task<Resultado<PerfilDto>> HandleAsync(string uid, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PerfilDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        return Resultado<PerfilDto>.Ok(await CuentaDelCliente.ArmarPerfilAsync(cuenta, clientes, ct));
    }
}
