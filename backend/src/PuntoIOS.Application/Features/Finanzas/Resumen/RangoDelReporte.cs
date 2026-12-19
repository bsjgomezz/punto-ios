using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Finanzas.Consultar;

namespace PuntoIOS.Application.Features.Finanzas.Resumen;

/// <summary>
/// Rango de días de Argentina (UTC−03:00, ambos incluidos) del resumen y de la exportación (S33/S34): los dos días son
/// obligatorios, "desde" no puede ser posterior a "hasta" y el rango tiene a lo sumo <see cref="MaximoDeDias"/> días.
/// </summary>
public static class RangoDelReporte
{
    public const int MaximoDeDias = 366;

    /// <summary>
    /// 400 <c>rango_obligatorio</c> (falta un día), <c>rango_invalido</c> (desde posterior a hasta) o
    /// <c>rango_demasiado_largo</c> (más de 366 días); null si el rango sirve.
    /// </summary>
    public static Error? Validar(DateOnly? desde, DateOnly? hasta)
    {
        if (desde is null || hasta is null)
        {
            return new Error(TipoError.Validacion, "rango_obligatorio", "Indicá los días \"desde\" y \"hasta\".");
        }

        if (desde > hasta || hasta == DateOnly.MaxValue)
        {
            return new Error(TipoError.Validacion, "rango_invalido", "La fecha \"desde\" no puede ser posterior a \"hasta\".");
        }

        if (hasta.Value.DayNumber - desde.Value.DayNumber + 1 > MaximoDeDias)
        {
            return new Error(
                TipoError.Validacion, "rango_demasiado_largo", $"El rango puede tener hasta {MaximoDeDias} días.");
        }

        return null;
    }

    /// <summary>Comienzo de <paramref name="desde"/> y comienzo del día siguiente a <paramref name="hasta"/>, en UTC.</summary>
    public static (DateTimeOffset Desde, DateTimeOffset Hasta) Instantes(DateOnly desde, DateOnly hasta) =>
        (ListarMovimientosDeDineroHandler.InicioDelDia(desde), ListarMovimientosDeDineroHandler.InicioDelDia(hasta.AddDays(1)));

    /// <summary>Día de Argentina de un instante.</summary>
    public static DateOnly DiaDe(DateTimeOffset instante) =>
        DateOnly.FromDateTime(instante.ToOffset(ListarMovimientosDeDineroHandler.HusoHorario).DateTime);
}
