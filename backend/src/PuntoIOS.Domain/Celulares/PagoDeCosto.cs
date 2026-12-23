namespace PuntoIOS.Domain.Celulares;

/// <summary>Cómo se pagó un celular en venta o uno de sus arreglos.</summary>
public static class FormasDePagoDelCosto
{
    public const string Efectivo = "efectivo";
    public const string Transferencia = "transferencia";

    /// <summary>"Todavía no": se debe.</summary>
    public const string Pendiente = "pendiente";

    /// <summary>"No puse plata": entró entero por un canje.</summary>
    public const string SinPlata = "sin_plata";

    public static readonly IReadOnlySet<string> Todas =
        new HashSet<string>(StringComparer.Ordinal) { Efectivo, Transferencia, Pendiente, SinPlata };

    /// <summary>Con esta forma sale plata del local.</summary>
    public static bool MuevePlata(string forma) => forma is Efectivo or Transferencia;
}

/// <summary>
/// Cómo se pagó un costo. <paramref name="Monto"/>: la plata que se puso, que puede ser menos que el costo (un canje con
/// diferencia); con <see cref="FormasDePagoDelCosto.Pendiente"/>, la que se va a poner. <paramref name="MovimientoId"/> y
/// <paramref name="PagadoEn"/>: el movimiento del libro y cuándo salió la plata, o null si no salió. Un costo cargado antes de
/// que esto existiera no tiene pago ("sin dato").
/// </summary>
public sealed record PagoDeCosto(string FormaDePago, decimal Monto, Guid? MovimientoId, DateTimeOffset? PagadoEn)
{
    public bool MuevePlata => FormasDePagoDelCosto.MuevePlata(FormaDePago);

    /// <summary>
    /// La plata puesta es válida: hasta 2 decimales, sin superar el costo y mayor a cero, salvo sin plata, que es cero.
    /// </summary>
    public static bool MontoEsValido(string formaDePago, decimal monto, decimal costo) =>
        decimal.Round(monto, 2) == monto
        && monto <= costo
        && (formaDePago == FormasDePagoDelCosto.SinPlata ? monto == 0 : monto > 0);

    /// <summary>El pago guardado en columnas sueltas; null si no hay dato.</summary>
    internal static PagoDeCosto? Desde(string? formaDePago, decimal? monto, Guid? movimientoId, DateTimeOffset? pagadoEn) =>
        formaDePago is null ? null : new(formaDePago, monto ?? 0m, movimientoId, pagadoEn);

    internal static void Validar(PagoDeCosto? pago, decimal? costo)
    {
        if (pago is null)
        {
            return;
        }

        if (costo is not { } valor
            || !FormasDePagoDelCosto.Todas.Contains(pago.FormaDePago)
            || !MontoEsValido(pago.FormaDePago, pago.Monto, valor)
            || pago.MuevePlata != (pago.MovimientoId is not null && pago.PagadoEn is not null))
        {
            throw new ArgumentException("El pago del costo no es válido.", nameof(pago));
        }
    }
}
