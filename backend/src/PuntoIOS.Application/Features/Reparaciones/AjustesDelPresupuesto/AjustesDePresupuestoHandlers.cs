using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.AjustesDelPresupuesto;

/// <summary>
/// Ajustes de precio del presupuesto del local (S30a-bis). <c>PuedeCambiar</c> y <c>PuedeBloquear</c> le dicen al
/// frontend qué puede hacer el usuario: cambiar los valores, o además bloquear/desbloquear la regulación.
/// </summary>
public sealed record AjustesDePresupuestoDto(
    decimal MultiplicadorRepuesto,
    decimal ManoDeObraBase,
    bool Bloqueado,
    string? ActualizadoPor,
    DateTimeOffset? ActualizadoEn,
    bool PuedeCambiar,
    bool PuedeBloquear);

/// <summary>Valores nuevos de los ajustes. El bloqueo se cambia solo con <c>presupuestos.ajustes_bloquear</c>.</summary>
public sealed record ActualizarAjustesDePresupuestoCommand(
    decimal MultiplicadorRepuesto, decimal ManoDeObraBase, bool? Bloqueado);

/// <summary>Armado común de los ajustes, con los nombres y los permisos del usuario actual.</summary>
internal static class ArmadorDeAjustes
{
    public static async Task<AjustesDePresupuestoDto> ArmarAsync(
        AjustesDePresupuesto ajustes,
        IDirectorioDeUsuarios directorio,
        ICurrentUserAccessor usuarioActual,
        CancellationToken ct)
    {
        string? nombre = null;
        if (ajustes.ActualizadoPorUsuarioId is { } usuarioId)
        {
            nombre = (await directorio.ObtenerNombresAsync([usuarioId], ct)).GetValueOrDefault(usuarioId);
        }

        var puedeBloquear = Tiene(usuarioActual, Permisos.PresupuestosAjustesBloquear);
        return new AjustesDePresupuestoDto(
            ajustes.MultiplicadorRepuesto,
            ajustes.ManoDeObraBase,
            ajustes.Bloqueado,
            nombre,
            ajustes.ActualizadoEn,
            puedeBloquear || (Tiene(usuarioActual, Permisos.PresupuestosAjustes) && !ajustes.Bloqueado),
            puedeBloquear);
    }

    public static bool Tiene(ICurrentUserAccessor usuarioActual, string permiso) =>
        usuarioActual.GetCurrentUser()?.Permisos?.Contains(permiso) == true;
}

/// <summary>Lee los ajustes del local; si nunca se guardaron, los valores por defecto (2.00 y $20.000, sin bloquear).</summary>
public sealed class ObtenerAjustesDePresupuestoHandler(
    IOrdenReparacionRepositorio ordenes,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual)
{
    public async Task<AjustesDePresupuestoDto> HandleAsync(CancellationToken ct)
    {
        var ajustes = await ordenes.ObtenerAjustesPresupuestoAsync(ct)
            ?? AjustesDePresupuesto.PorDefecto(local.LocalId);
        return await ArmadorDeAjustes.ArmarAsync(ajustes, directorio, usuarioActual, ct);
    }
}

/// <summary>
/// Cambia los ajustes del local (S30a-bis). <c>presupuestos.ajustes_bloquear</c> cambia siempre, incluso bloqueado, y
/// prende o apaga el bloqueo. <c>presupuestos.ajustes</c> cambia los valores solo si no está bloqueado y no puede tocar
/// el bloqueo (403 <c>sin_permiso_bloqueo</c> si lo intenta); con los ajustes bloqueados, 409
/// <c>ajustes_bloqueados</c>.
/// </summary>
public sealed class ActualizarAjustesDePresupuestoHandler(
    IOrdenReparacionRepositorio ordenes,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public const string AjustesInvalidos = "ajustes_invalidos";
    public const string AjustesBloqueados = "ajustes_bloqueados";
    public const string SinPermisoBloqueo = "sin_permiso_bloqueo";
    public const string SinPermiso = "sin_permiso_ajustes";

    public async Task<Resultado<AjustesDePresupuestoDto>> HandleAsync(
        ActualizarAjustesDePresupuestoCommand comando, CancellationToken ct)
    {
        var puedeBloquear = ArmadorDeAjustes.Tiene(usuarioActual, Permisos.PresupuestosAjustesBloquear);
        var puedeCambiar = puedeBloquear || ArmadorDeAjustes.Tiene(usuarioActual, Permisos.PresupuestosAjustes);
        if (!puedeCambiar)
        {
            return Resultado<AjustesDePresupuestoDto>.Falla(
                TipoError.Prohibido, SinPermiso, "No tenés permiso para cambiar los ajustes del presupuesto.");
        }

        var ajustes = await ordenes.ObtenerAjustesPresupuestoAsync(ct)
            ?? AjustesDePresupuesto.PorDefecto(local.LocalId);

        if (!puedeBloquear)
        {
            if (comando.Bloqueado is not null && comando.Bloqueado != ajustes.Bloqueado)
            {
                return Resultado<AjustesDePresupuestoDto>.Falla(
                    TipoError.Prohibido,
                    SinPermisoBloqueo,
                    "Solo quien puede bloquear los montos puede prender o apagar la regulación.");
            }

            if (ajustes.Bloqueado)
            {
                return Resultado<AjustesDePresupuestoDto>.Falla(
                    TipoError.Conflicto,
                    AjustesBloqueados,
                    "Los montos del presupuesto están bloqueados: solo quien puede bloquearlos puede cambiarlos.");
            }
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        try
        {
            ajustes.Actualizar(
                comando.MultiplicadorRepuesto,
                comando.ManoDeObraBase,
                comando.Bloqueado ?? ajustes.Bloqueado,
                usuarioId,
                ahora);
        }
        catch (ArgumentException ex)
        {
            return Resultado<AjustesDePresupuestoDto>.Falla(
                TipoError.Validacion, AjustesInvalidos, MensajeSinParametro(ex));
        }

        ordenes.GuardarAjustesPresupuesto(ajustes);
        await ordenes.GuardarCambiosAsync(ct);

        return Resultado<AjustesDePresupuestoDto>.Ok(
            await ArmadorDeAjustes.ArmarAsync(ajustes, directorio, usuarioActual, ct));
    }

    private static string MensajeSinParametro(ArgumentException ex)
    {
        var sufijo = $" (Parameter '{ex.ParamName}')";
        return ex.ParamName is not null && ex.Message.EndsWith(sufijo, StringComparison.Ordinal)
            ? ex.Message[..^sufijo.Length]
            : ex.Message;
    }
}
