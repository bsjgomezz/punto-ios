namespace PuntoIOS.Domain.Canjes;

/// <summary>
/// Estados de una solicitud de canje: nueva → cotizada → aceptada | rechazada → cerrada; también cancelada por el cliente
/// mientras esté nueva o cotizada. Desde rechazada el local puede mandar otra oferta (vuelve a cotizada). Cerrada y
/// cancelada son finales. Una oferta con el plazo finalizado no cambia el estado.
/// </summary>
public static class EstadosDeCanje
{
    public const string Nueva = "nueva";
    public const string Cotizada = "cotizada";
    public const string Aceptada = "aceptada";
    public const string Rechazada = "rechazada";
    public const string Cerrada = "cerrada";
    public const string Cancelada = "cancelada";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Nueva] = "Nueva",
        [Cotizada] = "Cotizada",
        [Aceptada] = "Aceptada",
        [Rechazada] = "Rechazada",
        [Cerrada] = "Cerrada",
        [Cancelada] = "Cancelada",
    };

    /// <summary>Abierta: cuenta para el límite por cuenta (nueva, cotizada o aceptada).</summary>
    public static bool EsAbierta(string estado) => estado is Nueva or Cotizada or Aceptada;

    /// <summary>Final: ya no cambia (cerrada o cancelada).</summary>
    public static bool EsFinal(string estado) => estado is Cerrada or Cancelada;

    public static string Nombre(string estado) => Catalogo.GetValueOrDefault(estado, estado);
}

/// <summary>Por qué el local cerró la solicitud: se concretó el canje o se cayó la negociación.</summary>
public static class MotivosDeCierre
{
    public const string Concretada = "concretada";
    public const string SinAcuerdo = "sin_acuerdo";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Concretada] = "Canje concretado",
        [SinAcuerdo] = "Se cayó la negociación",
    };
}

/// <summary>Lo que respondió el cliente a una oferta.</summary>
public static class RespuestasDeOferta
{
    public const string Aceptada = "aceptada";
    public const string Rechazada = "rechazada";
}

/// <summary>Tipo de imagen de la solicitud: la captura del historial de piezas y servicios o una foto del equipo.</summary>
public static class TiposDeImagenDeCanje
{
    public const string Historial = "historial";
    public const string Foto = "foto";
}
