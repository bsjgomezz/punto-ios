using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Domain.Testeos;

/// <summary>De qué ficha es el equipo que se prueba. Son los mismos códigos que <see cref="EntidadesAuditadas"/>.</summary>
public static class OrigenesDeTesteo
{
    public const string Reparacion = EntidadesAuditadas.Reparacion;
    public const string Canje = EntidadesAuditadas.Canje;
    public const string Celular = EntidadesAuditadas.Celular;

    public static bool Existe(string origen) => origen is Reparacion or Canje or Celular;
}

public static class ResultadosDePrueba
{
    public const string Anda = "anda";
    public const string Falla = "falla";

    /// <summary>Se salteó o no se llegó a probar. Nunca se muestra como que anda.</summary>
    public const string SinProbar = "sin_probar";

    public static bool Existe(string? resultado) => resultado is Anda or Falla or SinProbar;
}

public static class PruebasDeTesteo
{
    /// <summary>Código y nombre de cada prueba, en el orden de la pantalla (el mismo que <c>pruebas.ts</c> del frontend).</summary>
    public static readonly IReadOnlyList<(string Codigo, string Nombre)> Catalogo =
    [
        ("tactil", "Táctil"),
        ("pantalla", "Pantalla"),
        ("camara_trasera", "Cámara trasera"),
        ("camara_frontal", "Cámara frontal"),
        ("parlante", "Parlante"),
        ("microfono", "Micrófono"),
        ("movimiento", "Sensor de movimiento"),
        ("wifi", "Wi-Fi"),
        ("auricular", "Auricular (llamadas)"),
        ("face_id", "Face ID / Touch ID"),
        ("botones", "Botones"),
        ("vibracion", "Vibración"),
        ("senal", "Señal"),
        ("carga", "Carga"),
    ];

    public static bool Existe(string? codigo) => Catalogo.Any(p => p.Codigo == codigo);
}
