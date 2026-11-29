using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Proveedores;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Proveedores;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;

/// <summary>
/// Ítem pedido. Mano de obra: solo el monto (la descripción es opcional; sin ella queda "Mano de obra") y nada de marca,
/// calidad ni proveedor. Repuesto: descripción, marca y proveedor obligatorios; calidad opcional.
/// </summary>
public sealed record ItemPresupuestoInput(
    string? Descripcion,
    string? Tipo,
    decimal Monto,
    string? Marca = null,
    string? Calidad = null,
    Guid? ProveedorId = null);

/// <summary>
/// <paramref name="Enviar"/>: false = "Guardar borrador" (no lo ve el cliente ni cambia el estado); true = "Guardar y
/// enviar" (la versión se crea y se envía en el mismo paso).
/// </summary>
public sealed record CrearVersionPresupuestoCommand(Guid OrdenId, List<ItemPresupuestoInput>? Items, bool Enviar = false);

/// <summary>
/// Crea una versión nueva del presupuesto de la orden (nunca se edita una existente) y deja registro de la versión y
/// el total, anteriores y nuevos. Toda versión nace borrador; con <see cref="CrearVersionPresupuestoCommand.Enviar"/> se
/// envía en el mismo paso (ver <see cref="EnviarPresupuesto.EnvioDePresupuesto"/>): diagnosticando o aprobado →
/// esperando aprobación; esperando aprobación → queda igual (el cliente responde la nueva). Un borrador no cambia el
/// estado. Solo se presupuesta con la orden diagnosticando, esperando aprobación o aprobada
/// (<see cref="OrdenReparacion.PresupuestoEditable"/>); si no, 409 <see cref="PresupuestoNoEditable"/>.
/// <para>
/// Cada repuesto necesita marca y proveedor, y el proveedor tiene que existir en el local: su nombre se copia al ítem
/// (la versión no cambia aunque después se edite el proveedor).
/// </para>
/// <para>
/// Concurrencia: la lectura (orden y versión vigente), las validaciones y la escritura corren con la orden bloqueada
/// (<see cref="IOrdenReparacionRepositorio.EjecutarConOrdenBloqueadaAsync{T}"/>). Sin eso, dos versiones creadas a la vez
/// calcularían el mismo número (500 por el índice único), o el cliente podría aprobar desde el portal la versión anterior
/// mientras se crea esta y la orden quedaría "aprobado" con una versión nueva pendiente. Así se atienden de a una.
/// </para>
/// </summary>
public sealed class CrearVersionPresupuestoHandler(
    IOrdenReparacionRepositorio ordenes,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IProveedorRepositorio proveedores,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    NotificadorDeReparaciones notificador)
{
    public const string PresupuestoNoEditable = "presupuesto_no_editable";

    /// <summary>Mensaje del 409 cuando la orden no está en un estado que se pueda presupuestar.</summary>
    public const string MensajeNoEditable =
        "El presupuesto solo se puede armar, enviar o eliminar mientras la orden se diagnostica, espera la aprobación o está aprobada.";

    public async Task<Resultado<OrdenReparacionDto>> HandleAsync(CrearVersionPresupuestoCommand comando, CancellationToken ct)
    {
        var resultado = await ordenes.EjecutarConOrdenBloqueadaAsync(
            comando.OrdenId, token => CrearConOrdenBloqueadaAsync(comando, token), ct);
        if (resultado.Error is { } error)
        {
            return Resultado<OrdenReparacionDto>.Falla(error);
        }

        // Ya confirmado, fuera del bloqueo (armar el DTO no necesita retenerlo). La orden es la que leyó y guardó la
        // operación: sigue seguida por el contexto, y el armador lee la versión vigente ya confirmada (la nueva).
        var armador = new ArmadorDeOrdenes(ordenes, clientes, dispositivos, directorio);
        return Resultado<OrdenReparacionDto>.Ok((await armador.CompletasAsync([resultado.Valor!], ct))[0]);
    }

    /// <summary>
    /// Corre con la orden bloqueada: la orden y la versión vigente se leen acá adentro (no antes), así el número de la
    /// versión nueva sale de lo último confirmado. Valida todo antes de tocar nada; si algo no da, devuelve el error sin
    /// haber agregado ni modificado nada. Si todo da, devuelve la orden ya guardada.
    /// </summary>
    private async Task<Resultado<OrdenReparacion>> CrearConOrdenBloqueadaAsync(
        CrearVersionPresupuestoCommand comando, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(comando.OrdenId, ct);
        if (orden is null)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.NoEncontrado, "orden_inexistente", "La orden no existe.");
        }

        if (!orden.PresupuestoEditable)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.Conflicto, PresupuestoNoEditable, MensajeNoEditable);
        }

        var entradas = comando.Items ?? [];

        // Lo que exige un repuesto nuevo (las versiones viejas pueden no tenerlo, por eso no lo exige el dominio).
        if (entradas.Any(i => i?.Tipo == TiposDeItemPresupuesto.Repuesto && (string.IsNullOrWhiteSpace(i.Marca) || i.ProveedorId is null)))
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Validacion, "presupuesto_invalido", "Cada repuesto necesita la marca y el proveedor.");
        }

        // El proveedor de cada repuesto tiene que existir en el local; su nombre se copia al ítem.
        var idsDeProveedores = entradas
            .Where(i => i?.Tipo == TiposDeItemPresupuesto.Repuesto)
            .Select(i => i!.ProveedorId!.Value)
            .Distinct()
            .ToList();
        var proveedoresPorId = idsDeProveedores.Count == 0
            ? new Dictionary<Guid, Proveedor>()
            : (await proveedores.ObtenerPorIdsAsync(idsDeProveedores, ct)).ToDictionary(p => p.Id);
        if (idsDeProveedores.Any(proveedorId => !proveedoresPorId.ContainsKey(proveedorId)))
        {
            return Resultado<OrdenReparacion>.Falla(ErroresDeProveedores.ProveedorInexistente());
        }

        // Solo los repuestos llevan el nombre copiado: si una mano de obra trae proveedor, el dominio la rechaza.
        var items = entradas
            .Select(i => new ItemDePresupuesto(
                i?.Descripcion ?? string.Empty,
                i?.Tipo ?? string.Empty,
                i?.Monto ?? 0,
                i?.Marca,
                i?.Calidad,
                i?.ProveedorId,
                i?.Tipo == TiposDeItemPresupuesto.Repuesto && i.ProveedorId is { } proveedorId
                    ? proveedoresPorId[proveedorId].Nombre
                    : null))
            .ToList();

        // La anterior es la vigente (sin contar las eliminadas); el número nuevo sigue al más alto CONTANDO las eliminadas,
        // porque un número de versión nunca se reutiliza (además, el índice único lo impide).
        var versiones = await ordenes.ListarVersionesPresupuestoAsync(orden.Id, ct);
        var anterior = VersionDePresupuesto.VigenteEntre(versiones);
        var numero = versiones.Count == 0 ? 1 : versiones.Max(v => v.Numero) + 1;
        var ahora = reloj.GetUtcNow();
        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;

        VersionDePresupuesto version;
        try
        {
            // Las reglas (cantidad de ítems, descripción, tipo, monto, marca, calidad) viven en el dominio. Se valida
            // todo antes de tocar la orden: si algo no es válido no se guarda la versión ni cambia el estado.
            version = VersionDePresupuesto.Crear(local.LocalId, orden.Id, numero, items, usuarioId, ahora);
        }
        catch (ArgumentException ex)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.Validacion, "presupuesto_invalido", MensajeSinParametro(ex));
        }

        ordenes.AgregarVersionPresupuesto(version);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.PresupuestoCreado,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("version_presupuesto", anterior?.Numero.ToString(CultureInfo.InvariantCulture), numero.ToString(CultureInfo.InvariantCulture)),
                new CambioDeCampo("total_presupuesto", anterior is null ? null : Monto(anterior.Total), Monto(version.Total)),
            ]));

        if (comando.Enviar)
        {
            // Mismo envío que "Enviar presupuesto" sobre un borrador: auditoría, cambio de estado y avisos.
            await new EnviarPresupuesto.EnvioDePresupuesto(auditoria, local, notificador)
                .EnviarAsync(orden, version, usuarioId, ahora, ct);
        }

        // La versión, el envío (si lo hubo), sus registros de auditoría y los avisos se guardan juntos, dentro de la
        // transacción del bloqueo (se confirman al terminar la operación).
        await ordenes.GuardarCambiosAsync(ct);
        return Resultado<OrdenReparacion>.Ok(orden);
    }

    /// <summary>Monto para el historial, siempre con punto y dos decimales ("15000.50").</summary>
    private static string Monto(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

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
