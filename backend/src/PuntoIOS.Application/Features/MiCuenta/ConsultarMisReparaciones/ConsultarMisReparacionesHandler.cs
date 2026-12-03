using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Reparaciones.Puertos;

namespace PuntoIOS.Application.Features.MiCuenta.ConsultarMisReparaciones;

/// <summary>
/// Equipos y reparaciones de la ficha vinculada a la cuenta (<c>GET /mi-cuenta/reparaciones</c>): exactamente el mismo
/// <see cref="PortalDto"/> que devuelve el portal con el código (mismo armador, mismos datos expuestos), sin volver a
/// escribir el código. 404 <c>sin_vincular</c> si la cuenta no está vinculada.
/// </summary>
public sealed class ConsultarMisReparacionesHandler(
    ICuentaClienteRepositorio cuentas,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IOrdenReparacionRepositorio ordenes,
    TimeProvider reloj)
{
    public async Task<Resultado<PortalDto>> HandleAsync(string uid, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PortalDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var cliente = cuenta.ClienteId is { } clienteId ? await clientes.ObtenerPorIdAsync(clienteId, ct) : null;
        if (cliente is null)
        {
            return Resultado<PortalDto>.Falla(CuentaDelCliente.ErrorSinVincular);
        }

        return Resultado<PortalDto>.Ok(await new ArmadorDelPortal(dispositivos, ordenes, reloj).ArmarAsync(cliente, ct));
    }
}
