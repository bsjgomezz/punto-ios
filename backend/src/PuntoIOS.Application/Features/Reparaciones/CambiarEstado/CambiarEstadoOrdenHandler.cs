using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Reservas;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Reparaciones.CambiarEstado;

/// <summary>
/// Una acción de estado sin cobro ni presupuesto: recibir, empezar a diagnosticar, no realizar (con
/// <paramref name="Informe"/>), terminar (con <paramref name="ConfirmaTesteo"/>) o cancelar. Enviar y responder el
/// presupuesto y entregar el equipo tienen sus propios casos de uso.
/// </summary>
public sealed record CambiarEstadoOrdenCommand(
    Guid OrdenId, AccionDeEstado Accion, string? Informe = null, bool ConfirmaTesteo = false);

/// <summary>
/// Ejecuta una acción de estado de la orden (SDD §6, flujo simplificado) y deja registrado el cambio (anterior y nuevo,
/// quién y cuándo). Cada acción tiene su endpoint y su permiso (ver el controlador); no hay un cambio de estado genérico.
/// <list type="bullet">
/// <item>Recibir: a la espera de recibir → recibido.</item>
/// <item>Empezar a diagnosticar: recibido → diagnosticando.</item>
/// <item>No realizarlo: diagnosticando → devolución sin reparar, con informe obligatorio (lo ve el cliente).</item>
/// <item>Reparación terminada: aprobado → listo para retirar, confirmando que se volvió a testear.</item>
/// <item>Cancelar: a la espera de recibir o recibido → cancelado.</item>
/// </list>
/// Orden de los controles: la orden existe (404) → la acción se puede hacer en el estado actual (409: <see cref="YaEnEstado"/>
/// si la orden ya está en el destino, p. ej. un doble clic; si no, <see cref="TransicionInvalida"/>) → los datos de la
/// acción (400). Si algo no da, no se modifica nada.
/// <para>
/// Concurrencia: la lectura, las validaciones y la escritura corren con la orden bloqueada
/// (<see cref="IOrdenReparacionRepositorio.EjecutarConOrdenBloqueadaAsync{T}"/>), porque otro usuario del personal (o el
/// cliente desde el portal, o una versión nueva del presupuesto) puede estar moviendo la misma orden a la vez. Así la
/// acción se valida contra el estado ya confirmado: de dos acciones simultáneas gana una y la otra recibe 409, sin
/// registros duplicados.
/// </para>
/// </summary>
public sealed class CambiarEstadoOrdenHandler(
    IOrdenReparacionRepositorio ordenes,
    IClienteRepositorio clientes,
    IDispositivoRepositorio dispositivos,
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    NotificadorDeReparaciones notificador,
    NotificadorDeStockBajo avisosDeStock)
{
    public const string TransicionInvalida = "transicion_invalida";
    public const string YaEnEstado = "ya_en_estado";
    public const string InformeInvalido = "informe_invalido";
    public const string ConfirmacionRequerida = "confirmacion_requerida";
    public const string AccionNoSoportada = "accion_no_soportada";

    /// <summary>Al terminar, el stock físico no alcanza para consumir los repuestos reservados (S30a).</summary>
    public const string RepuestoSinStock = "repuesto_sin_stock";

    /// <summary>Campo de auditoría con el informe de "No realizarlo".</summary>
    public const string CampoInforme = "informe_no_realizado";

    /// <summary>Campo de auditoría que deja constancia de que se confirmó el re-testeo al terminar.</summary>
    public const string CampoTesteo = "testeo_confirmado";

    /// <summary>Lo que hace cada acción, para los mensajes ("No se puede {esto} una orden en estado ...").</summary>
    private static readonly IReadOnlyDictionary<AccionDeEstado, string> Verbos = new Dictionary<AccionDeEstado, string>
    {
        [AccionDeEstado.Recibir] = "marcar como recibida",
        [AccionDeEstado.EmpezarDiagnostico] = "empezar a diagnosticar",
        [AccionDeEstado.NoRealizar] = "marcar como no realizada",
        [AccionDeEstado.Terminar] = "marcar como terminada",
        [AccionDeEstado.Cancelar] = "cancelar",
    };

    public async Task<Resultado<OrdenReparacionDto>> HandleAsync(CambiarEstadoOrdenCommand comando, CancellationToken ct)
    {
        if (!Verbos.ContainsKey(comando.Accion))
        {
            // Enviar o responder el presupuesto y entregar tienen su propio caso de uso (registran más datos).
            return Resultado<OrdenReparacionDto>.Falla(
                TipoError.Validacion, AccionNoSoportada, "Esta acción tiene su propio endpoint.");
        }

        var resultado = await ordenes.EjecutarConOrdenBloqueadaAsync(
            comando.OrdenId, token => CambiarConOrdenBloqueadaAsync(comando, token), ct);
        if (resultado.Error is { } error)
        {
            return Resultado<OrdenReparacionDto>.Falla(error);
        }

        // Ya confirmado, fuera del bloqueo (armar el DTO no necesita retenerlo). La orden es la que leyó y guardó la
        // operación, que sigue seguida por el contexto.
        var armador = new ArmadorDeOrdenes(ordenes, clientes, dispositivos, directorio, usuarioActual);
        return Resultado<OrdenReparacionDto>.Ok((await armador.CompletasAsync([resultado.Valor!], ct))[0]);
    }

    /// <summary>
    /// Error 409 de una acción que no se puede hacer en el estado actual. Lo comparten los casos de uso con acciones
    /// propias (presupuesto, entrega) para que todas respondan igual.
    /// </summary>
    public static Error ErrorDeEstado(OrdenReparacion orden, AccionDeEstado accion, string verbo)
    {
        var destino = MaquinaDeEstados.Destino(accion);
        return orden.Estado == destino
            ? new Error(TipoError.Conflicto, YaEnEstado, $"La orden ya está en \"{EstadosDeReparacion.Nombre(destino)}\".")
            : new Error(
                TipoError.Conflicto,
                TransicionInvalida,
                $"No se puede {verbo} una orden en estado \"{EstadosDeReparacion.Nombre(orden.Estado)}\".");
    }

    /// <summary>
    /// Corre con la orden bloqueada: la orden se lee acá adentro (no antes), así la acción se valida contra el estado ya
    /// confirmado. Valida todo antes de tocar nada; si algo no da, devuelve el error sin haber modificado nada. Si todo da,
    /// devuelve la orden ya guardada.
    /// </summary>
    private async Task<Resultado<OrdenReparacion>> CambiarConOrdenBloqueadaAsync(
        CambiarEstadoOrdenCommand comando, CancellationToken ct)
    {
        var orden = await ordenes.ObtenerPorIdAsync(comando.OrdenId, ct);
        if (orden is null)
        {
            return Resultado<OrdenReparacion>.Falla(TipoError.NoEncontrado, "orden_inexistente", "La orden no existe.");
        }

        if (!MaquinaDeEstados.PuedeEjecutar(comando.Accion, orden.Estado))
        {
            return Resultado<OrdenReparacion>.Falla(ErrorDeEstado(orden, comando.Accion, Verbos[comando.Accion]));
        }

        var informe = comando.Informe?.Trim() ?? string.Empty;
        if (comando.Accion == AccionDeEstado.NoRealizar
            && (informe.Length < OrdenReparacion.LargoMinimoInformeNoRealizado
                || informe.Length > OrdenReparacion.LargoMaximoInformeNoRealizado))
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Validacion,
                InformeInvalido,
                $"El informe es obligatorio y va de {OrdenReparacion.LargoMinimoInformeNoRealizado} a {OrdenReparacion.LargoMaximoInformeNoRealizado} caracteres: el cliente lo va a leer.");
        }

        if (comando.Accion == AccionDeEstado.Terminar && !comando.ConfirmaTesteo)
        {
            return Resultado<OrdenReparacion>.Falla(
                TipoError.Validacion,
                ConfirmacionRequerida,
                "Confirmá que la reparación está terminada y que el equipo se volvió a testear.");
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var estadoAnterior = orden.Estado;
        var cambios = new List<CambioDeCampo>();

        if (comando.Accion == AccionDeEstado.Terminar)
        {
            // S30a: se consumen los repuestos reservados al aprobar. Se valida el stock físico de todos antes de tocar
            // nada; si falta alguno, la orden no avanza (409 repuesto_sin_stock).
            var faltantes = await new ReservasDeRepuestos(ordenes, productos, notificador)
                .ConsumirAsync(orden, avisosDeStock, usuarioId, ahora, ct);
            if (faltantes.Count > 0)
            {
                return Resultado<OrdenReparacion>.Falla(
                    TipoError.Conflicto,
                    RepuestoSinStock,
                    $"No hay stock suficiente para consumir los repuestos reservados: {string.Join("; ", faltantes)}. " +
                    "Cargá la compra o ajustá el stock antes de terminar la reparación.");
            }
        }
        else if (comando.Accion is AccionDeEstado.NoRealizar or AccionDeEstado.Cancelar)
        {
            // S30a: la reparación no se hace o se cancela: los repuestos vuelven al stock disponible.
            await ReservasDeRepuestos.LiberarAsync(ordenes, productos, orden, ahora, ct);
        }

        if (comando.Accion == AccionDeEstado.NoRealizar)
        {
            orden.NoRealizar(informe, ahora);
            cambios.Add(new CambioDeCampo("estado", estadoAnterior, orden.Estado));
            cambios.Add(new CambioDeCampo(CampoInforme, null, orden.InformeNoRealizado));
        }
        else
        {
            orden.Ejecutar(comando.Accion, ahora);
            cambios.Add(new CambioDeCampo("estado", estadoAnterior, orden.Estado));
            if (comando.Accion == AccionDeEstado.Terminar)
            {
                cambios.Add(new CambioDeCampo(CampoTesteo, null, "si"));
            }
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Reparacion,
            orden.Id,
            AccionesAuditadas.EstadoCambiado,
            usuarioId,
            ahora,
            cambios));

        await notificador.EstadoCambiadoAsync(orden, estadoAnterior, usuarioId, ahora, ct);

        // El cambio de estado, su registro de auditoría y los avisos se guardan juntos, dentro de la transacción del
        // bloqueo (se confirman al terminar la operación).
        await ordenes.GuardarCambiosAsync(ct);
        return Resultado<OrdenReparacion>.Ok(orden);
    }
}
