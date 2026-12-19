using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Finanzas;

/// <summary>Estados de la caja diaria: se abre una vez y se cierra una vez (una caja cerrada no se reabre).</summary>
public static class EstadosDeCajaDiaria
{
    public const string Abierta = "abierta";
    public const string Cerrada = "cerrada";
}

/// <summary>
/// Ajuste que deja el cierre cuando lo contado no coincide con lo esperado: un sobrante entra a la cuenta (ingreso) y un
/// faltante sale (egreso), por el valor absoluto de la diferencia.
/// </summary>
public sealed record AjusteDeCierre(string Tipo, decimal Monto);

/// <summary>
/// Caja diaria del efectivo (F11). Se abre con el efectivo inicial y se cierra contando: el esperado es
/// inicial + ingresos − egresos de los movimientos en efectivo hechos con la caja abierta, y la diferencia es
/// contado − esperado. Una sola caja abierta por local (índice único parcial en la base). Una caja cerrada no se reabre.
/// </summary>
public sealed class CajaDiaria
{
    public const decimal MontoMaximo = ItemDePresupuesto.MontoMaximo;
    public const int LargoMinimoNota = 3;
    public const int LargoMaximoNota = 300;

    private CajaDiaria()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>La cuenta de efectivo del local (la que cuenta esta caja).</summary>
    public Guid CuentaId { get; private set; }

    public string Estado { get; private set; } = EstadosDeCajaDiaria.Abierta;

    public DateTimeOffset AbiertaEn { get; private set; }

    public Guid? AbiertaPorUsuarioId { get; private set; }

    public decimal EfectivoInicial { get; private set; }

    public DateTimeOffset? CerradaEn { get; private set; }

    public Guid? CerradaPorUsuarioId { get; private set; }

    public decimal? EfectivoContado { get; private set; }

    /// <summary>Inicial + ingresos − egresos al momento del cierre (queda fijo).</summary>
    public decimal? Esperado { get; private set; }

    /// <summary>Contado − esperado: positivo = sobrante, negativo = faltante.</summary>
    public decimal? Diferencia { get; private set; }

    public string? NotaCierre { get; private set; }

    public bool EstaAbierta => Estado == EstadosDeCajaDiaria.Abierta;

    /// <summary>Monto de caja válido: cero o más, hasta 2 decimales y sin superar 99.999.999,99.</summary>
    public static bool MontoEsValido(decimal monto) => monto >= 0 && monto <= MontoMaximo && decimal.Round(monto, 2) == monto;

    /// <summary>Nota de cierre (recortada): vacía, o de 3 a 300 caracteres.</summary>
    public static bool NotaEsValida(string? nota)
    {
        var largo = nota?.Trim().Length ?? 0;
        return largo == 0 || largo is >= LargoMinimoNota and <= LargoMaximoNota;
    }

    public static decimal CalcularEsperado(decimal efectivoInicial, decimal ingresos, decimal egresos) =>
        efectivoInicial + ingresos - egresos;

    /// <summary>Ajuste que corresponde a la diferencia: null si es cero; ingreso si sobra; egreso si falta.</summary>
    public static AjusteDeCierre? AjusteParaDiferencia(decimal diferencia) => diferencia switch
    {
        > 0 => new AjusteDeCierre(TiposDeMovimientoDeDinero.Ingreso, diferencia),
        < 0 => new AjusteDeCierre(TiposDeMovimientoDeDinero.Egreso, -diferencia),
        _ => null,
    };

    public static CajaDiaria Abrir(Guid localId, Guid cuentaId, decimal efectivoInicial, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (cuentaId == Guid.Empty)
            throw new ArgumentException("La cuenta de efectivo es obligatoria.", nameof(cuentaId));
        if (!MontoEsValido(efectivoInicial))
            throw new ArgumentException("El efectivo inicial no es válido.", nameof(efectivoInicial));

        return new CajaDiaria
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            CuentaId = cuentaId,
            Estado = EstadosDeCajaDiaria.Abierta,
            AbiertaEn = ahora,
            AbiertaPorUsuarioId = usuarioId,
            EfectivoInicial = efectivoInicial,
        };
    }

    /// <summary>
    /// Cierra la caja con lo contado. Calcula y fija el esperado y la diferencia; si la diferencia no es cero la nota es
    /// obligatoria (3 a 300) y devuelve el ajuste a registrar. Lanza <see cref="InvalidOperationException"/> si ya está
    /// cerrada y <see cref="ArgumentException"/> si lo contado o la nota no son válidos.
    /// </summary>
    public AjusteDeCierre? Cerrar(
        decimal efectivoContado, decimal ingresos, decimal egresos, string? nota, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (!EstaAbierta)
            throw new InvalidOperationException("La caja ya está cerrada.");
        if (!MontoEsValido(efectivoContado))
            throw new ArgumentException("El efectivo contado no es válido.", nameof(efectivoContado));
        if (!NotaEsValida(nota))
            throw new ArgumentException("La nota no es válida.", nameof(nota));

        var esperado = CalcularEsperado(EfectivoInicial, ingresos, egresos);
        var diferencia = efectivoContado - esperado;
        var notaLimpia = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
        if (diferencia != 0 && notaLimpia is null)
            throw new ArgumentException("Con diferencia, la nota es obligatoria.", nameof(nota));

        Estado = EstadosDeCajaDiaria.Cerrada;
        CerradaEn = ahora;
        CerradaPorUsuarioId = usuarioId;
        EfectivoContado = efectivoContado;
        Esperado = esperado;
        Diferencia = diferencia;
        NotaCierre = notaLimpia;
        return AjusteParaDiferencia(diferencia);
    }
}
