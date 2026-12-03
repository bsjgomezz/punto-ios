using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Portal.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.Application.Features.MiCuenta.VincularReparaciones;

/// <summary><c>Ip</c>: como en <see cref="ConsultarPortalCommand"/> (clave del control de intentos del portal).</summary>
public sealed record VincularReparacionesCommand(string Uid, string? Codigo, string Ip);

/// <summary>
/// La persona escribe una vez su código de seguimiento y su cuenta queda vinculada con su ficha de cliente
/// (<c>POST /mi-cuenta/vincular</c>, S23.8).
/// <para>
/// El código pasa por los MISMOS controles que el portal (<see cref="ConsultarPortalHandler"/>), con el mismo control de
/// intentos y la misma bitácora: cupo e IP bloqueada (429 <c>demasiados_intentos</c> con Retry-After) → formato y
/// existencia (404 <c>codigo_invalido</c>, el error uniforme del portal, que suma al bloqueo de la IP) → cupo del código
/// (429). Un código válido no revela nada más que el portal.
/// </para>
/// <para>
/// Después: si la cuenta ya está vinculada con ESA ficha, se devuelve el perfil sin escribir nada (idempotente); con otra
/// ficha, 409 <c>cuenta_ya_vinculada</c> (hay que desvincular primero). Si la ficha ya está vinculada con otra cuenta,
/// 409 <c>cliente_ya_vinculado</c> (también si otra cuenta la vincula al mismo tiempo: lo frena el índice único). Queda
/// auditado como <c>vinculada</c> con el id de la ficha.
/// </para>
/// </summary>
public sealed class VincularReparacionesHandler(
    ICuentaClienteRepositorio cuentas,
    IClienteRepositorio clientes,
    IControlDeIntentosDelPortal control,
    IBitacoraDelPortal bitacora,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    TimeProvider reloj)
{
    public const string ClienteYaVinculado = "cliente_ya_vinculado";
    public const string CuentaYaVinculada = "cuenta_ya_vinculada";

    private static readonly Error ErrorClienteYaVinculado =
        new(TipoError.Conflicto, ClienteYaVinculado, "Ese código ya está vinculado a otra cuenta. Pedí ayuda en el local.");

    private static readonly Error ErrorCuentaYaVinculada =
        new(
            TipoError.Conflicto,
            CuentaYaVinculada,
            "Tu cuenta ya está vinculada con otras reparaciones. Desvinculala primero si querés usar otro código.");

    public async Task<Resultado<PerfilDto>> HandleAsync(VincularReparacionesCommand command, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(command.Uid, ct);
        if (cuenta is null)
        {
            return Resultado<PerfilDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var ip = string.IsNullOrWhiteSpace(command.Ip) ? ConsultarPortalHandler.IpDesconocida : command.Ip;

        // 1. Control de la IP, antes de mirar el código (igual que el portal).
        var admision = control.AdmitirConsulta(ip);
        if (!admision.Permitida)
        {
            return Rechazar(ip, admision);
        }

        // 2. Formato y existencia del código: mismo error uniforme que el portal; suma al bloqueo de la IP.
        var normalizado = command.Codigo is { Length: <= ConsultarPortalHandler.LargoMaximoDelTexto } texto
            ? CodigoSeguimiento.Normalizar(texto)
            : null;
        if (normalizado is null || !CodigoSeguimiento.EsValido(normalizado))
        {
            return Invalido(ip, MotivoDeRechazo.Formato);
        }

        var huella = CodigoSeguimiento.Huella(normalizado);
        var cliente = await clientes.ObtenerPorHuellaDeCodigoAsync(huella, ct);
        if (cliente is null)
        {
            return Invalido(ip, MotivoDeRechazo.Inexistente);
        }

        // 3. Cupo del código.
        var cupoDelCodigo = control.AdmitirConsultaDeCodigo(huella);
        if (!cupoDelCodigo.Permitida)
        {
            return Rechazar(ip, cupoDelCodigo);
        }

        bitacora.ConsultaValida(ip, huella[..ConsultarPortalHandler.CaracteresDeHuellaEnBitacora]);

        // 4. Vínculos actuales de la cuenta y de la ficha.
        if (cuenta.ClienteId is { } actual)
        {
            return actual == cliente.Id
                ? Resultado<PerfilDto>.Ok(PerfilDto.Desde(cuenta, cliente.Nombre))
                : Resultado<PerfilDto>.Falla(ErrorCuentaYaVinculada);
        }

        if (await cuentas.ObtenerPorClienteIdAsync(cliente.Id, ct) is not null)
        {
            return Resultado<PerfilDto>.Falla(ErrorClienteYaVinculado);
        }

        // 5. Vincular y auditar.
        var ahora = reloj.GetUtcNow();
        cuenta.Vincular(cliente.Id, ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.CuentaCliente,
            cuenta.Id,
            AccionesAuditadas.Vinculada,
            null,
            ahora,
            [new CambioDeCampo("cliente", null, cliente.Id.ToString())]));

        try
        {
            await cuentas.GuardarCambiosAsync(ct);
        }
        catch (ConflictoDeClienteVinculadoException)
        {
            // Otra cuenta vinculó la misma ficha entre la verificación y el guardado.
            return Resultado<PerfilDto>.Falla(ErrorClienteYaVinculado);
        }

        return Resultado<PerfilDto>.Ok(PerfilDto.Desde(cuenta, cliente.Nombre));
    }

    private Resultado<PerfilDto> Invalido(string ip, MotivoDeRechazo motivo)
    {
        control.RegistrarCodigoInvalido(ip);
        bitacora.ConsultaRechazada(ip, motivo);
        return Resultado<PerfilDto>.Falla(ConsultarPortalHandler.ErrorCodigoInvalido);
    }

    private Resultado<PerfilDto> Rechazar(string ip, DecisionDelControl decision)
    {
        bitacora.ConsultaRechazada(ip, decision.Motivo ?? MotivoDeRechazo.Cupo);
        return Resultado<PerfilDto>.Falla(ConsultarPortalHandler.ErrorDemasiadosIntentos(decision));
    }
}
