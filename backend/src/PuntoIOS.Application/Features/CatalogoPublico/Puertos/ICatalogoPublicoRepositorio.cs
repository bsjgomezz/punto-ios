using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.CatalogoPublico.Puertos;

/// <summary>Celular visible en el catálogo público con los ids de sus fotos sin quitar, en orden (la primera es la portada).</summary>
public sealed record CelularPublicado(CelularEnVenta Celular, IReadOnlyList<Guid> FotoIds);

/// <summary>
/// Lectura del catálogo público (S23). No hay usuario: cada método recibe el local explícitamente y filtra por él, además
/// del filtro global. Solo devuelve celulares en estado visible (<see cref="EstadosDeCelular.EsVisibleEnCatalogo"/>:
/// disponible o reservado) y fotos sin quitar.
/// </summary>
public interface ICatalogoPublicoRepositorio
{
    /// <summary>
    /// Hasta <paramref name="maximo"/> celulares visibles del local: primero los disponibles y después los reservados, y en
    /// cada grupo del más nuevo al más viejo.
    /// </summary>
    Task<IReadOnlyList<CelularPublicado>> ListarAsync(Guid localId, int maximo, CancellationToken ct);

    /// <summary>El celular si existe, es del local y está visible; si no, null.</summary>
    Task<CelularPublicado?> ObtenerAsync(Guid localId, Guid celularId, CancellationToken ct);

    /// <summary>La foto sin quitar de un celular visible del local; si no, null.</summary>
    Task<FotoCelular?> ObtenerFotoAsync(Guid localId, Guid celularId, Guid fotoId, CancellationToken ct);
}
