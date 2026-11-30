namespace PuntoIOS.Domain.Reparaciones;

/// <summary>
/// Plazo para retirar un equipo después de "listo para retirar" o "devolución sin reparar" (SDD §6). La fecha desde la
/// que corre la orden (<see cref="OrdenReparacion.PlazoRetiroDesde"/>) la fija el backend al cambiar de estado.
/// </summary>
public static class PlazoDeRetiro
{
    public const int Dias = 30;

    /// <summary>Fecha límite de retiro. La usan el portal, el panel y el vigilante de plazos vencidos (S23.5).</summary>
    public static DateTimeOffset Hasta(DateTimeOffset desde) => desde.AddDays(Dias);

    /// <summary>
    /// En el límite exacto ya está vencido (30 días cumplidos). La comparación la hace el reloj del servidor.
    /// </summary>
    public static bool Vencido(DateTimeOffset? desde, DateTimeOffset ahora) =>
        desde is { } inicio && ahora >= Hasta(inicio);
}
