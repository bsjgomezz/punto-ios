using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.ActualizarDatosTecnicos;

public sealed record ActualizarDatosTecnicosCommand(
    Guid OrdenId,
    string? Pruebas,
    string? Diagnostico,
    string? Mediciones,
    List<string>? ComponentesAfectados,
    string? TrabajoRealizado,
    string? NotasInternas);

/// <summary>
/// Reemplaza los datos técnicos de la orden (pruebas, diagnóstico, mediciones, componentes afectados, trabajo realizado y notas internas)
/// y deja constancia de qué campos cambiaron, quién y cuándo. Si no cambió nada no se registra nada.
/// <para>
/// Concurrencia: la lectura, la comparación y la escritura corren con la orden bloqueada
/// (<see cref="IOrdenReparacionRepositorio.EjecutarConOrdenBloqueadaAsync{T}"/>), porque dos usuarios del personal pueden
/// estar editando la misma orden a la vez. Sin el bloqueo ambos compararían contra los mismos valores viejos y el
/// historial mentiría (dos cambios con el mismo valor "anterior", o uno que no figura). Con el bloqueo el segundo compara
/// contra lo que guardó el primero. Sigue ganando el último (se reemplazan los campos completos), pero queda registrado.
/// </para>
/// </summary>
public sealed class ActualizarDatosTecnicosHandler(
    IOrdenReparacionRepositorio ordenes,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<OrdenReparacionDto>> HandleAsync(ActualizarDatosTecnicosCommand comando, CancellationToken ct)
    {
        var resultado = await ordenes.EjecutarConOrdenBloqueadaAsync(
            comando.OrdenId, token => ActualizarConOrdenBloqueadaAsync(comando, token), ct);
        if (resultado.Error is { } error)
        {
            return Resultado<OrdenReparacionDto>.Falla(error);
        }

        // Ya confirmado, fuera del bloqueo (armar el DTO no necesita retenerlo). La orden es la que leyó (y guardó, si
        // hubo cambios) la operación, que sigue seguida por el contexto.
        var armador = new ArmadorDeOrdenes(ordenes, clientes, dispositivos, directorio, usuarioActual);
        return Resultado<OrdenReparacionDto>.Ok((await armador.CompletasAsync([resultado.Valor!], ct))[0]);
    }

    /// <summary>
    /// Corre con la orden bloqueada: la orden se lee acá adentro (no antes), así los cambios se calculan contra lo último
    /// confirmado. Si algo no es válido, devuelve el error sin haber modificado nada. Si todo da, devuelve la orden (ya
    /// guardada si hubo cambios; si no, sin guardar nada).
    /// </summary>
    private async Task<Resultado<OrdenReparacion>> ActualizarConOrdenBloqueadaAsync(
        ActualizarDatosTecnicosCommand comando, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(comando.OrdenId, ct);
        if (orden is null)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.NoEncontrado, "orden_inexistente", "La orden no existe.");
        }

        IReadOnlyList<CambioDeCampo> cambios;
        try
        {
            // Las reglas (largos, cantidad de componentes) viven en el dominio, que valida todo antes de cambiar
            // algún campo: si tira, la orden queda como estaba.
            cambios = orden.ActualizarDatosTecnicos(
                comando.Pruebas, comando.Diagnostico, comando.Mediciones, comando.ComponentesAfectados,
                comando.TrabajoRealizado, comando.NotasInternas);
        }
        catch (ArgumentException ex)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.Validacion, "datos_tecnicos_invalidos", MensajeSinParametro(ex));
        }

        if (cambios.Count > 0)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Reparacion,
                orden.Id,
                AccionesAuditadas.Editado,
                usuarioActual.GetCurrentUser()?.UsuarioId,
                reloj.GetUtcNow(),
                cambios));

            // Los datos técnicos y su registro de auditoría se guardan juntos, dentro de la transacción del bloqueo (se
            // confirman al terminar la operación).
            await ordenes.GuardarCambiosAsync(ct);
        }

        return Resultado<OrdenReparacion>.Ok(orden);
    }

    /// <summary>
    /// <see cref="ArgumentException.Message"/> le agrega " (Parameter 'x')" al mensaje: se lo saca para mostrarlo
    /// a quien usa la app. Si el runtime lo arma distinto, se deja el mensaje completo.
    /// </summary>
    private static string MensajeSinParametro(ArgumentException ex)
    {
        var sufijo = $" (Parameter '{ex.ParamName}')";
        return ex.ParamName is not null && ex.Message.EndsWith(sufijo, StringComparison.Ordinal)
            ? ex.Message[..^sufijo.Length]
            : ex.Message;
    }
}
