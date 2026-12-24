using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.AjustesDelPresupuesto;

/// <summary>
/// Ajustes de precio del presupuesto del local (S30a-bis). <c>PuedeCambiar</c> y <c>PuedeBloquear</c> le dicen al
/// frontend qué puede hacer el usuario con los ajustes: cambiar los valores, o además bloquear/desbloquear la regulación.
/// <c>PuedeCambiarManoDeObra</c>: si escribe libre la mano de obra de cada presupuesto (con <c>PuedeCambiar</c>, también la base).
/// <c>MultiplicadorRepuesto</c>: null sin <c>repuestos.ver_costos</c> (con el precio a la vista, deja calcular el costo).
/// </summary>
public sealed record AjustesDePresupuestoDto(
    decimal? MultiplicadorRepuesto,
    decimal ManoDeObraBase,
    bool Bloqueado,
    string? ActualizadoPor,
    DateTimeOffset? ActualizadoEn,
    bool PuedeCambiar,
    bool PuedeBloquear,
    bool PuedeCambiarManoDeObra);

/// <summary>Valores nuevos de los ajustes. <c>MultiplicadorRepuesto</c> null = dejar el que está. El bloqueo se cambia solo con <c>presupuestos.ajustes_bloquear</c>.</summary>
public sealed record ActualizarAjustesDePresupuestoCommand(
    decimal? MultiplicadorRepuesto, decimal ManoDeObraBase, bool? Bloqueado);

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
            Tiene(usuarioActual, Permisos.RepuestosVerCostos) ? ajustes.MultiplicadorRepuesto : null,
            ajustes.ManoDeObraBase,
            ajustes.Bloqueado,
            nombre,
            ajustes.ActualizadoEn,
            puedeBloquear || (Tiene(usuarioActual, Permisos.PresupuestosAjustes) && !ajustes.Bloqueado),
            puedeBloquear,
            Tiene(usuarioActual, Permisos.PresupuestosManoDeObra));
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
/// <c>ajustes_bloqueados</c>. El multiplicador lo cambia solo quien lo ve (<c>repuestos.ver_costos</c>; si no, 403
/// <c>sin_permiso_costos</c>). La mano de obra base la cambia quien puede bloquear, o quien tiene <c>presupuestos.ajustes</c> y
/// <c>presupuestos.mano_de_obra</c> (si no, 403 <c>sin_permiso_mano_de_obra</c>); reenviar la que está no es cambiarla. Lo que cambió queda en la auditoría del local, con el valor de antes.
/// </summary>
public sealed class ActualizarAjustesDePresupuestoHandler(
    IOrdenReparacionRepositorio ordenes,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public const string AjustesInvalidos = "ajustes_invalidos";
    public const string AjustesBloqueados = "ajustes_bloqueados";
    public const string SinPermisoBloqueo = "sin_permiso_bloqueo";
    public const string SinPermiso = "sin_permiso_ajustes";
    public const string SinPermisoCostos = "sin_permiso_costos";
    public const string SinPermisoManoDeObra = "sin_permiso_mano_de_obra";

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

        // Se rechaza cualquier valor, también el que ya está: si no, probando de a uno se lo podría averiguar.
        if (comando.MultiplicadorRepuesto is not null && !ArmadorDeAjustes.Tiene(usuarioActual, Permisos.RepuestosVerCostos))
        {
            return Resultado<AjustesDePresupuestoDto>.Falla(
                TipoError.Prohibido, SinPermisoCostos, "No tenés permiso para cambiar el multiplicador de los repuestos.");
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

            if (comando.ManoDeObraBase != ajustes.ManoDeObraBase
                && !ArmadorDeAjustes.Tiene(usuarioActual, Permisos.PresupuestosManoDeObra))
            {
                return Resultado<AjustesDePresupuestoDto>.Falla(
                    TipoError.Prohibido,
                    SinPermisoManoDeObra,
                    "La mano de obra base la fija el Administrador. Actualizá la página para ver la que vale ahora.");
            }
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var antes = (ajustes.MultiplicadorRepuesto, ajustes.ManoDeObraBase, ajustes.Bloqueado);
        try
        {
            ajustes.Actualizar(
                comando.MultiplicadorRepuesto ?? ajustes.MultiplicadorRepuesto,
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
        var cambios = new[]
        {
            new CambioDeCampo("multiplicador_repuesto", Numero(antes.MultiplicadorRepuesto), Numero(ajustes.MultiplicadorRepuesto)),
            new CambioDeCampo("mano_de_obra_base", Numero(antes.ManoDeObraBase), Numero(ajustes.ManoDeObraBase)),
            new CambioDeCampo("bloqueado", SiONo(antes.Bloqueado), SiONo(ajustes.Bloqueado)),
        }.Where(c => c.Anterior != c.Nuevo).ToList();
        if (cambios.Count > 0)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId, EntidadesAuditadas.Local, local.LocalId, AccionesAuditadas.Editado, usuarioId, ahora, cambios));
        }

        await ordenes.GuardarCambiosAsync(ct);

        return Resultado<AjustesDePresupuestoDto>.Ok(
            await ArmadorDeAjustes.ArmarAsync(ajustes, directorio, usuarioActual, ct));
    }

    private static string Numero(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

    private static string SiONo(bool valor) => valor ? "si" : "no";

    private static string MensajeSinParametro(ArgumentException ex)
    {
        var sufijo = $" (Parameter '{ex.ParamName}')";
        return ex.ParamName is not null && ex.Message.EndsWith(sufijo, StringComparison.Ordinal)
            ? ex.Message[..^sufijo.Length]
            : ex.Message;
    }
}
