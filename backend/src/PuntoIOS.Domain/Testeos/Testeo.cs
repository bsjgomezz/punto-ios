namespace PuntoIOS.Domain.Testeos;

/// <summary>Cómo dio una prueba: códigos de <see cref="PruebasDeTesteo"/> y de <see cref="ResultadosDePrueba"/>.</summary>
public sealed record ResultadoDePrueba(string Codigo, string Resultado);

/// <summary>
/// Testeo de un iPhone, por local: el personal lo inicia desde la ficha de una orden, un canje o un celular en venta, y se
/// completa una sola vez desde el propio equipo con el código del QR, sin ingresar. El código no se guarda: queda su huella.
/// <c>Equipo</c> es el modelo copiado al iniciar, lo único que ve quien abre el testeo.
/// </summary>
public sealed class Testeo
{
    public const int LargoMaximoEquipo = 200;
    public const int LargoMaximoNotas = 500;
    public static readonly TimeSpan Vigencia = TimeSpan.FromHours(2);

    private Testeo()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public string Origen { get; private set; } = string.Empty;

    public Guid OrigenId { get; private set; }

    public string Equipo { get; private set; } = string.Empty;

    public string Huella { get; private set; } = string.Empty;

    public Guid? IniciadoPorUsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    public DateTimeOffset VenceEn { get; private set; }

    public DateTimeOffset? CompletadoEn { get; private set; }

    /// <summary>Todas las pruebas del catálogo, en su orden. Vacío hasta que se completa.</summary>
    public List<ResultadoDePrueba> Resultados { get; private set; } = [];

    public string? Notas { get; private set; }

    public static Testeo Iniciar(
        Guid localId, string origen, Guid origenId, string equipo, string huella, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (!OrigenesDeTesteo.Existe(origen))
        {
            throw new ArgumentException($"No existe el origen \"{origen}\".", nameof(origen));
        }

        return new Testeo
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Origen = origen,
            OrigenId = origenId,
            Equipo = equipo.Length > LargoMaximoEquipo ? equipo[..LargoMaximoEquipo] : equipo,
            Huella = huella,
            IniciadoPorUsuarioId = usuarioId,
            CreadoEn = ahora,
            VenceEn = ahora + Vigencia,
        };
    }

    public bool Vencido(DateTimeOffset ahora) => ahora >= VenceEn;

    /// <summary>Guarda el resultado. Las pruebas del catálogo que no vienen quedan "sin probar".</summary>
    public void Completar(IReadOnlyCollection<ResultadoDePrueba> resultados, string? notas, DateTimeOffset ahora)
    {
        if (CompletadoEn is not null)
        {
            throw new InvalidOperationException("El testeo ya tiene resultado.");
        }

        Resultados = PruebasDeTesteo.Catalogo
            .Select(p => resultados.FirstOrDefault(r => r.Codigo == p.Codigo)
                ?? new ResultadoDePrueba(p.Codigo, ResultadosDePrueba.SinProbar))
            .ToList();
        Notas = notas;
        CompletadoEn = ahora;
    }
}
