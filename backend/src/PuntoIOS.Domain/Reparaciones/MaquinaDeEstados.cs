using static PuntoIOS.Domain.Reparaciones.EstadosDeReparacion;

namespace PuntoIOS.Domain.Reparaciones;

/// <summary>
/// Transiciones permitidas entre estados de una orden (SDD §6, flujo simplificado). Todo lo que no figura acá se rechaza,
/// incluido quedarse en el mismo estado. "Entregado" y "Cancelado" son terminales.
/// <para>
/// Cada transición tiene su propia acción (y su propio permiso) en la API: recibir, empezar a diagnosticar, enviar el
/// presupuesto, no realizar, responder el presupuesto, terminar, entregar y cancelar. No hay un cambio de estado genérico.
/// Enviar una versión nueva del presupuesto con la orden ya "esperando aprobación" no es una transición: la orden queda
/// como está. Con la orden "aprobado", una versión nueva enviada vuelve a pedir aprobación (todo cambio exige aprobar de
/// nuevo).
/// </para>
/// </summary>
public static class MaquinaDeEstados
{
    public static readonly IReadOnlyDictionary<string, string[]> Transiciones = new Dictionary<string, string[]>
    {
        [EsperandoRecepcion] = [Recibido, Cancelado],
        [Recibido] = [Diagnosticando, Cancelado],
        [Diagnosticando] = [EsperandoAprobacion, DevolucionSinReparar],
        [EsperandoAprobacion] = [Aprobado, DevolucionSinReparar],
        [Aprobado] = [ListoParaRetirar, EsperandoAprobacion],
        [ListoParaRetirar] = [Entregado],
        [DevolucionSinReparar] = [Entregado],
        [Entregado] = [],
        [Cancelado] = [],
    };

    public static bool PuedeTransicionar(string desde, string hacia) =>
        Transiciones.TryGetValue(desde, out var permitidos) && permitidos.Contains(hacia);

    /// <summary>Estados a los que se puede pasar desde <paramref name="desde"/> (vacío si es terminal o no existe).</summary>
    public static IReadOnlyList<string> SiguientesEstados(string desde) =>
        Transiciones.TryGetValue(desde, out var permitidos) ? permitidos : [];

    /// <summary>
    /// Cada acción de la orden: desde qué estados se puede hacer y a qué estado lleva. Toda transición de
    /// <see cref="Transiciones"/> sale de exactamente una de estas acciones (lo verifican las pruebas). Enviar el
    /// presupuesto con la orden "esperando aprobación" no figura: no cambia el estado.
    /// </summary>
    public static readonly IReadOnlyDictionary<AccionDeEstado, (string[] Desde, string Hacia)> Acciones =
        new Dictionary<AccionDeEstado, (string[] Desde, string Hacia)>
        {
            [AccionDeEstado.Recibir] = (new[] { EsperandoRecepcion }, Recibido),
            [AccionDeEstado.EmpezarDiagnostico] = (new[] { Recibido }, Diagnosticando),
            [AccionDeEstado.EnviarPresupuesto] = (new[] { Diagnosticando, Aprobado }, EsperandoAprobacion),
            [AccionDeEstado.NoRealizar] = (new[] { Diagnosticando }, DevolucionSinReparar),
            [AccionDeEstado.AprobarPresupuesto] = (new[] { EsperandoAprobacion }, Aprobado),
            [AccionDeEstado.RechazarPresupuesto] = (new[] { EsperandoAprobacion }, DevolucionSinReparar),
            [AccionDeEstado.Terminar] = (new[] { Aprobado }, ListoParaRetirar),
            [AccionDeEstado.Entregar] = (new[] { ListoParaRetirar, DevolucionSinReparar }, Entregado),
            [AccionDeEstado.Cancelar] = (new[] { EsperandoRecepcion, Recibido }, Cancelado),
        };

    /// <summary>Si la acción se puede hacer con la orden en <paramref name="estado"/>.</summary>
    public static bool PuedeEjecutar(AccionDeEstado accion, string estado) => Acciones[accion].Desde.Contains(estado);

    /// <summary>Estado al que lleva la acción.</summary>
    public static string Destino(AccionDeEstado accion) => Acciones[accion].Hacia;
}

/// <summary>Acciones que cambian el estado de una orden (SDD §6). Cada una tiene su endpoint y su permiso.</summary>
public enum AccionDeEstado
{
    /// <summary>Recepción: "Dispositivo recibido".</summary>
    Recibir,

    /// <summary>Técnico: "Empezar a diagnosticar".</summary>
    EmpezarDiagnostico,

    /// <summary>Técnico: "Guardar y enviar" / "Enviar presupuesto".</summary>
    EnviarPresupuesto,

    /// <summary>Técnico: "No realizarlo", con informe obligatorio.</summary>
    NoRealizar,

    /// <summary>Cliente desde el portal (o el personal en su nombre): "Aceptar reparación".</summary>
    AprobarPresupuesto,

    /// <summary>Cliente desde el portal (o el personal en su nombre): "Rechazar".</summary>
    RechazarPresupuesto,

    /// <summary>Técnico: "Reparación terminada", confirmando que se volvió a testear.</summary>
    Terminar,

    /// <summary>Recepción: "Dispositivo entregado" (con cobro y garantía si fue reparado).</summary>
    Entregar,

    /// <summary>Administración: cancelar un pedido o una orden recibida.</summary>
    Cancelar,
}
