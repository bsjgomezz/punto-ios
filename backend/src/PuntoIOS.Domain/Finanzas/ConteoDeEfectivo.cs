using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Finanzas;

/// <summary>
/// Una vez que se contó la plata del cajón: cuánto tenía que haber (el saldo de la cuenta de efectivo en el libro), cuánto
/// había y la diferencia. No se edita ni se borra: si estuvo mal, se cuenta otra vez. El primero de la cuenta
/// (<see cref="EsInicial"/>) es el punto de partida: su diferencia no es algo que sobró o faltó.
/// </summary>
public sealed class ConteoDeEfectivo
{
    public const decimal MontoMaximo = ItemDePresupuesto.MontoMaximo;
    public const int LargoMaximoNota = 300;

    private ConteoDeEfectivo()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>La cuenta de efectivo del local.</summary>
    public Guid CuentaId { get; private set; }

    /// <summary>
    /// Lugar en el libro, de la misma secuencia que <see cref="MovimientoDeDinero.Orden"/>: los movimientos con un orden mayor
    /// son posteriores al conteo. Lo pone la base.
    /// </summary>
    public long Orden { get; private set; }

    /// <summary>El saldo del libro al contar (puede ser negativo).</summary>
    public decimal Esperado { get; private set; }

    public decimal Contado { get; private set; }

    /// <summary>Contado − esperado: positivo sobró, negativo faltó.</summary>
    public decimal Diferencia { get; private set; }

    public bool EsInicial { get; private set; }

    public string? Nota { get; private set; }

    public Guid? UsuarioId { get; private set; }

    public DateTimeOffset Fecha { get; private set; }

    /// <summary>Cero o más, hasta 2 decimales y sin superar 99.999.999,99.</summary>
    public static bool ContadoEsValido(decimal contado) =>
        contado >= 0 && contado <= MontoMaximo && decimal.Round(contado, 2) == contado;

    public static bool NotaEsValida(string? nota) => (nota?.Trim().Length ?? 0) <= LargoMaximoNota;

    /// <summary>La nota como se guarda: recortada, y vacía es null.</summary>
    public static string? LimpiarNota(string? nota) => string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();

    public static ConteoDeEfectivo Contar(
        Guid localId, Guid cuentaId, decimal esperado, decimal contado, bool esInicial, string? nota, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (cuentaId == Guid.Empty)
            throw new ArgumentException("La cuenta de efectivo es obligatoria.", nameof(cuentaId));
        if (!ContadoEsValido(contado))
            throw new ArgumentException("El efectivo contado no es válido.", nameof(contado));
        if (!NotaEsValida(nota))
            throw new ArgumentException("La nota no es válida.", nameof(nota));

        return new ConteoDeEfectivo
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            CuentaId = cuentaId,
            Esperado = esperado,
            Contado = contado,
            Diferencia = contado - esperado,
            EsInicial = esInicial,
            Nota = LimpiarNota(nota),
            UsuarioId = usuarioId,
            Fecha = ahora,
        };
    }

    /// <summary>
    /// El movimiento que deja el saldo igual a lo contado: ingreso si había de más, egreso si había de menos y null si estaba
    /// justo. Su id de origen es el del conteo.
    /// </summary>
    public MovimientoDeDinero? Ajuste() => Diferencia == 0
        ? null
        : MovimientoDeDinero.Crear(
            LocalId,
            CuentaId,
            Fecha,
            Diferencia > 0 ? TiposDeMovimientoDeDinero.Ingreso : TiposDeMovimientoDeDinero.Egreso,
            EsInicial ? CategoriasDeMovimientoDeDinero.EfectivoInicial : CategoriasDeMovimientoDeDinero.AjusteDeCaja,
            Math.Abs(Diferencia),
            EsInicial ? OrigenesDeMovimientoDeDinero.EfectivoInicial : OrigenesDeMovimientoDeDinero.Cierre,
            Id,
            Nota,
            UsuarioId,
            Fecha);
}
