using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.MiCuenta.DesvincularReparaciones;

/// <summary>
/// Quita el vínculo de la cuenta con su ficha de cliente (<c>DELETE /mi-cuenta/vincular</c>). Sin vínculo no hace nada y
/// devuelve el perfil igual (idempotente). Auditado como <c>desvinculada</c> con el id de la ficha anterior.
/// </summary>
public sealed class DesvincularReparacionesHandler(
    ICuentaClienteRepositorio cuentas,
    IClienteRepositorio clientes,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    TimeProvider reloj)
{
    public async Task<Resultado<PerfilDto>> HandleAsync(string uid, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<PerfilDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        if (cuenta.Desvincular() is { } anterior)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.CuentaCliente,
                cuenta.Id,
                AccionesAuditadas.Desvinculada,
                null,
                reloj.GetUtcNow(),
                [new CambioDeCampo("cliente", anterior.ToString(), null)]));
            await cuentas.GuardarCambiosAsync(ct);
        }

        return Resultado<PerfilDto>.Ok(await CuentaDelCliente.ArmarPerfilAsync(cuenta, clientes, ct));
    }
}
