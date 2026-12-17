using PuntoIOS.Application.Common.Results;

namespace PuntoIOS.Application.Features.Control;

internal static class ControlErrores
{
    /// <summary>Argentina no tiene horario de verano: el día del taller se cuenta en UTC-03:00.</summary>
    public static readonly TimeSpan HusoHorario = TimeSpan.FromHours(-3);

    public static DateOnly Hoy(DateTimeOffset ahora) =>
        DateOnly.FromDateTime(ahora.ToOffset(HusoHorario).DateTime);

    public static DateTimeOffset InicioDelDia(DateOnly dia) =>
        new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), HusoHorario).ToUniversalTime();

    public static Error RangoInvalido(int diasMaximos) =>
        new(TipoError.Validacion, "rango_invalido",
            $"El período va de una fecha a otra igual o posterior, hasta {diasMaximos} días.");

    public static Error TipoInvalido() =>
        new(TipoError.Validacion, "tipo_invalido", "El tipo de movimiento no existe.");
}
