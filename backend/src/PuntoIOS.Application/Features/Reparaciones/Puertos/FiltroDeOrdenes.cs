namespace PuntoIOS.Application.Features.Reparaciones.Puertos;

/// <summary>
/// Filtros del listado de órdenes. Todos son opcionales y se combinan (AND).
/// <c>SoloActivas</c> excluye los estados terminales (entregado y cancelado); por defecto es <c>false</c> (todas).
/// <c>PlazoVencido</c> (S23.5) deja solo las órdenes cuyo plazo de retiro venció antes de ahora.
/// <c>Corte</c> lo pone el caso de uso con su <c>TimeProvider</c> para que el filtro sea determinista en tests.
/// </summary>
public sealed record FiltroDeOrdenes(
    Guid? ClienteId = null,
    Guid? TecnicoId = null,
    bool SoloActivas = false,
    bool PlazoVencido = false,
    DateTimeOffset? Corte = null);
