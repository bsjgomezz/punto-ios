namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Gasto de reacondicionamiento de un celular en venta (batería, pantalla, limpieza…), en pesos. Suma al costo total junto
/// con el costo de compra. Solo se agrega o se quita (quitar lo borra; las dos cosas quedan en la auditoría del celular), y
/// es tan sensible como el costo: solo lo ve quien tiene el permiso celulares.ver_costos.
/// </summary>
public sealed class GastoReacondicionamiento
{
    public const int LargoMaximoConcepto = 120;

    private GastoReacondicionamiento()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid CelularId { get; private set; }

    /// <summary>Qué se pagó (sin espacios al principio ni al final, de 1 a 120 caracteres).</summary>
    public string Concepto { get; private set; } = string.Empty;

    /// <summary>Monto en pesos: mayor a cero, hasta 2 decimales y sin superar <see cref="CelularEnVenta.MontoMaximo"/>.</summary>
    public decimal Monto { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    public Guid? CreadoPorUsuarioId { get; private set; }

    /// <summary>Las columnas de <see cref="Pago"/>.</summary>
    public string? PagoForma { get; private set; }

    public decimal? PagoMonto { get; private set; }

    public Guid? PagoMovimientoId { get; private set; }

    public DateTimeOffset? PagoEn { get; private set; }

    /// <summary>Cómo se pagó; null sin dato.</summary>
    public PagoDeCosto? Pago => PagoDeCosto.Desde(PagoForma, PagoMonto, PagoMovimientoId, PagoEn);

    /// <summary>Anota cómo se pagó (null = sin dato). Lanza <see cref="ArgumentException"/> si la plata puesta supera el monto.</summary>
    public void AnotarPago(PagoDeCosto? pago)
    {
        PagoDeCosto.Validar(pago, Monto);
        PagoForma = pago?.FormaDePago;
        PagoMonto = pago?.Monto;
        PagoMovimientoId = pago?.MovimientoId;
        PagoEn = pago?.PagadoEn;
    }

    /// <summary>Usar <see cref="CelularEnVenta.RegistrarGasto"/>, que además controla el estado del celular.</summary>
    internal static GastoReacondicionamiento Registrar(
        Guid localId, Guid celularId, string concepto, decimal monto, Guid? creadoPorUsuarioId, DateTimeOffset ahora)
    {
        var limpio = concepto?.Trim() ?? string.Empty;
        if (limpio.Length == 0)
        {
            throw new ArgumentException("El concepto del gasto es obligatorio.", nameof(concepto));
        }

        if (limpio.Length > LargoMaximoConcepto)
        {
            throw new ArgumentException($"El concepto admite hasta {LargoMaximoConcepto} caracteres.", nameof(concepto));
        }

        if (!MontoEsValido(monto))
        {
            throw new ArgumentException("El monto del gasto tiene que ser mayor a cero y admite hasta 2 decimales.", nameof(monto));
        }

        return new GastoReacondicionamiento
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            CelularId = celularId,
            Concepto = limpio,
            Monto = monto,
            CreadoEn = ahora,
            CreadoPorUsuarioId = creadoPorUsuarioId,
        };
    }

    /// <summary>Monto válido: mayor a cero, hasta 2 decimales y sin superar <see cref="CelularEnVenta.MontoMaximo"/>.</summary>
    public static bool MontoEsValido(decimal monto) => monto > 0 && CelularEnVenta.MontoEnRango(monto);
}

/// <summary>
/// Rentabilidad estimada de un celular, en pesos. <c>CostoTotal</c> = costo de compra (0 si no está cargado) + gastos.
/// <c>GananciaEstimada</c> = precio de venta − costo total; null si falta el precio o el costo de compra (sin el costo de
/// compra la ganancia saldría inflada). <c>MargenSobreCosto</c> = ganancia / costo total × 100, redondeado a 1 decimal; null
/// si no hay ganancia o el costo total es cero.
/// </summary>
public sealed record RentabilidadDeCelular(
    decimal TotalGastos, decimal CostoTotal, decimal? GananciaEstimada, decimal? MargenSobreCosto)
{
    public static RentabilidadDeCelular Calcular(decimal? costoCompra, IEnumerable<decimal> gastos, decimal? precioVenta)
    {
        var totalGastos = gastos.Sum();
        var costoTotal = (costoCompra ?? 0) + totalGastos;
        decimal? ganancia = precioVenta is { } precio && costoCompra is not null ? precio - costoTotal : null;
        decimal? margen = ganancia is { } g && costoTotal != 0
            ? decimal.Round(g / costoTotal * 100, 1, MidpointRounding.AwayFromZero)
            : null;

        return new RentabilidadDeCelular(totalGastos, costoTotal, ganancia, margen);
    }
}
