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
    /// La fecha de inicio más nueva que ya venció a esa hora: están vencidos los plazos que empezaron en ella o antes. Es la
    /// misma regla de <see cref="Vencido"/>, para filtrar en la base.
    /// </summary>
    public static DateTimeOffset VencidosDesde(DateTimeOffset ahora) => ahora.AddDays(-Dias);

    /// <summary>
    /// En el límite exacto ya está vencido (30 días cumplidos). La comparación la hace el reloj del servidor.
    /// </summary>
    public static bool Vencido(DateTimeOffset? desde, DateTimeOffset ahora) =>
        desde is { } inicio && ahora >= Hasta(inicio);
}
