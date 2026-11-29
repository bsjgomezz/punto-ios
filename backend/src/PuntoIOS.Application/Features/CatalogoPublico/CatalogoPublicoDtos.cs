using PuntoIOS.Application.Features.CatalogoPublico.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.CatalogoPublico;

/// <summary>Estado físico con su nombre para mostrar (código de <see cref="EstadosFisicos"/>).</summary>
public sealed record EstadoFisicoPublicoDto(string Codigo, string Nombre);

/// <summary>
/// Equipo tal como lo ve cualquiera en el catálogo público (S23). DTO propio a propósito: nunca lleva el IMEI (ni
/// enmascarado), costos, gastos, ganancia, accesorios internos, fechas, auditoría ni datos de usuarios. <c>Estado</c>:
/// "disponible" o "reservado". <c>PrecioVenta</c>: en pesos (un equipo publicado o reservado siempre lo tiene; null solo
/// por seguridad). <c>FotoIds</c>: en el orden de la ficha; la primera es la portada.
/// </summary>
public sealed record CelularPublicoDto(
    Guid Id,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    EstadoFisicoPublicoDto EstadoFisico,
    int? SaludBateria,
    string? Defectos,
    decimal? PrecioVenta,
    string Estado,
    IReadOnlyList<Guid> FotoIds)
{
    public static CelularPublicoDto Desde(CelularPublicado publicado)
    {
        var c = publicado.Celular;
        return new CelularPublicoDto(
            c.Id,
            c.Marca,
            c.Modelo,
            c.Almacenamiento,
            c.Color,
            new EstadoFisicoPublicoDto(c.EstadoFisico, EstadosFisicos.Catalogo.GetValueOrDefault(c.EstadoFisico, c.EstadoFisico)),
            c.SaludBateria,
            c.Defectos,
            c.PrecioVenta,
            c.Estado,
            publicado.FotoIds.ToList());
    }
}
