namespace PuntoIOS.Domain.Reparaciones;

/// <summary>Tipos de reparación que se pueden marcar al recibir un equipo (uno o varios).</summary>
public static class TiposDeReparacion
{
    public const string Diagnostico = "diagnostico";
    public const string Pantalla = "pantalla";
    public const string Bateria = "bateria";
    public const string ConectorDeCarga = "conector_carga";
    public const string Camara = "camara";
    public const string Audio = "audio";
    public const string Software = "software";
    public const string Microsoldadura = "microsoldadura";
    public const string FaceId = "face_id";
    public const string CambioDeIc = "cambio_ic";
    public const string Placa = "placa";
    public const string RecuperacionDeDatos = "recuperacion_datos";

    /// <summary>Requiere una descripción.</summary>
    public const string Otro = "otro";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Diagnostico] = "Diagnóstico",
        [Pantalla] = "Pantalla",
        [Bateria] = "Batería",
        [ConectorDeCarga] = "Conector de carga",
        [Camara] = "Cámara",
        [Audio] = "Audio",
        [Software] = "Software",
        [Microsoldadura] = "Microsoldadura",
        [FaceId] = "Face ID",
        [CambioDeIc] = "Cambio de IC",
        [Placa] = "Placa",
        [RecuperacionDeDatos] = "Recuperación de datos",
        [Otro] = "Otro",
    };
}

/// <summary>
/// Estados de una orden (SDD §6, flujo simplificado de la Fase 8b). Una orden cargada en el local nace "recibido"; un
/// pedido hecho desde la web (S23.4) nace "esperando_recepcion". Las transiciones permitidas están en
/// <see cref="MaquinaDeEstados"/>.
/// </summary>
public static class EstadosDeReparacion
{
    /// <summary>Pedido hecho desde la web: el equipo todavía no llegó al local.</summary>
    public const string EsperandoRecepcion = "esperando_recepcion";

    public const string Recibido = "recibido";
    public const string Diagnosticando = "diagnosticando";

    /// <summary>Hay un presupuesto enviado al cliente y se espera que lo acepte o lo rechace desde el portal.</summary>
    public const string EsperandoAprobacion = "esperando_aprobacion";

    public const string Aprobado = "aprobado";

    /// <summary>Reparado y re-testeado. Corre el plazo de retiro (<see cref="OrdenReparacion.PlazoRetiroDesde"/>).</summary>
    public const string ListoParaRetirar = "listo_para_retirar";

    /// <summary>
    /// No se repara (el técnico no encontró solución o el cliente rechazó el presupuesto): el equipo se devuelve. Corre el
    /// plazo de retiro (<see cref="OrdenReparacion.PlazoRetiroDesde"/>).
    /// </summary>
    public const string DevolucionSinReparar = "devolucion_sin_reparar";

    /// <summary>Terminal. Al entregar el equipo se borra el código de desbloqueo.</summary>
    public const string Entregado = "entregado";

    /// <summary>Terminal.</summary>
    public const string Cancelado = "cancelado";

    /// <summary>Los nueve estados vigentes, en el orden del ciclo de la orden, con su nombre para mostrar.</summary>
    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [EsperandoRecepcion] = "A la espera de recibir",
        [Recibido] = "Recibido",
        [Diagnosticando] = "Diagnosticando",
        [EsperandoAprobacion] = "Esperando aprobación",
        [Aprobado] = "Aprobado",
        [ListoParaRetirar] = "Listo para retirar",
        [DevolucionSinReparar] = "Devolución sin reparar",
        [Entregado] = "Entregado",
        [Cancelado] = "Cancelado",
    };

    /// <summary>
    /// Estados del flujo anterior (15 estados, reemplazados en la Fase 8b). Ninguna orden queda en ellos (la migración
    /// FlujoSimplificadoDeReparaciones los convierte), pero el historial de auditoría los conserva tal cual: este mapa es
    /// SOLO para mostrarlos con su nombre. No son estados válidos para ninguna transición.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> NombresHeredados = new Dictionary<string, string>
    {
        ["en_pruebas"] = "En pruebas",
        ["en_diagnostico"] = "En diagnóstico",
        ["esperando_presupuesto"] = "Esperando presupuesto",
        ["presupuesto_enviado"] = "Presupuesto enviado",
        ["presupuesto_rechazado"] = "Presupuesto rechazado",
        ["en_reparacion"] = "En reparación",
        ["esperando_repuesto"] = "Esperando repuesto",
        ["reparacion_completada"] = "Reparación completada",
        ["irreparable"] = "Irreparable",
    };

    /// <summary>Estados en los que corre el plazo de retiro de 30 días (SDD §6).</summary>
    public static readonly IReadOnlySet<string> ConPlazoDeRetiro = new HashSet<string> { ListoParaRetirar, DevolucionSinReparar };

    /// <summary>Nombre para mostrar de un estado vigente o heredado; si no se conoce, el código tal cual.</summary>
    public static string Nombre(string estado) =>
        Catalogo.TryGetValue(estado, out var nombre) ? nombre
        : NombresHeredados.TryGetValue(estado, out var heredado) ? heredado
        : estado;

    /// <summary>Activa = todavía no se entregó ni se canceló.</summary>
    public static bool EstaActivo(string estado) => estado is not (Entregado or Cancelado);
}

/// <summary>Cómo se desbloquea el equipo.</summary>
public static class TiposDeDesbloqueo
{
    public const string Pin = "pin";
    public const string Contrasena = "contrasena";

    /// <summary>Puntos de una grilla de 3×3 numerados del 1 al 9, en orden, separados por guiones: "1-5-9-6".</summary>
    public const string Patron = "patron";

    public static readonly IReadOnlySet<string> Todos = new HashSet<string> { Pin, Contrasena, Patron };

    /// <summary>Valida el formato según el tipo. Devuelve el valor normalizado o null si no es válido.</summary>
    public static string? Normalizar(string tipo, string? valor)
    {
        var texto = valor?.Trim() ?? string.Empty;
        switch (tipo)
        {
            case Pin:
                return texto.Length is >= 4 and <= 16 && texto.All(char.IsAsciiDigit) ? texto : null;
            case Contrasena:
                return texto.Length is >= 1 and <= 100 ? texto : null;
            case Patron:
                var puntos = texto.Split('-', StringSplitOptions.TrimEntries);
                var validos = puntos.Length is >= 4 and <= 9
                    && puntos.All(p => p.Length == 1 && p[0] is >= '1' and <= '9')
                    && puntos.Distinct().Count() == puntos.Length;
                return validos ? string.Join('-', puntos) : null;
            default:
                return null;
        }
    }
}
