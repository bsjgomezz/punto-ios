namespace PuntoIOS.Domain.Reparaciones;

/// <summary>
/// Plazo para retirar un equipo después de "listo para retirar" o "devolución sin reparar" (SDD §6). La fecha desde la
/// que corre la orden (<see cref="OrdenReparacion.PlazoRetiroDesde"/>) la fija el backend al cambiar de estado.
/// </summary>
public static class PlazoDeRetiro
{
    public const int Dias = 30;
}
