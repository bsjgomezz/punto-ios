using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.Puertos;

/// <summary>
/// Filtros del listado de celulares. <c>Texto</c>: cada palabra tiene que aparecer en la marca, el modelo o el color; una
/// palabra de exactamente 4 dígitos también encuentra el celular cuyo IMEI termina así (los mismos 4 que ya muestra el IMEI
/// enmascarado, así la búsqueda no revela nada más). <c>Estado</c>: solo ese estado (null = todos).
/// </summary>
public sealed record FiltroDeCelulares(string? Texto, string? Estado);

/// <summary>Portada de un celular (su primera foto sin quitar, según el orden de las fotos) y cuántas fotos tiene.</summary>
public sealed record PortadaDeCelular(Guid CelularId, Guid FotoId, int CantidadFotos);

/// <summary>Puerto de persistencia del catálogo de celulares. Siempre opera sobre el local actual.</summary>
public interface ICelularRepositorio
{
    Task<CelularEnVenta?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Celulares del más nuevo al más viejo, según <paramref name="filtro"/>.</summary>
    Task<PagedResult<CelularEnVenta>> ListarAsync(FiltroDeCelulares filtro, PageRequest pagina, CancellationToken ct);

    /// <summary>
    /// Celular no archivado con ese IMEI normalizado (sin contar <paramref name="excluirId"/>), si existe. Un archivado no
    /// cuenta como repetido: la base lo garantiza con un índice único parcial.
    /// </summary>
    Task<CelularEnVenta?> ObtenerNoArchivadoPorImeiAsync(string imeiNormalizado, Guid? excluirId, CancellationToken ct);

    /// <summary>
    /// Ejecuta <paramref name="operacion"/> con el celular bloqueado en exclusiva: dos cambios simultáneos sobre el mismo
    /// celular (estado, fotos, datos) corren uno después del otro, y lo que se guarde adentro se confirma junto al final.
    /// Contrato: el celular y sus fotos se leen ADENTRO; al empezar, lo leído antes deja de estar seguido.
    /// </summary>
    Task<T> EjecutarConCelularBloqueadoAsync<T>(Guid celularId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    void Agregar(CelularEnVenta celular);

    void AgregarFoto(FotoCelular foto);

    /// <summary>
    /// Fotos sin quitar del celular, por su orden y, a igual orden, por fecha de carga (la primera es la foto principal).
    /// </summary>
    Task<IReadOnlyList<FotoCelular>> ListarFotosAsync(Guid celularId, CancellationToken ct);

    /// <summary>Foto sin quitar del celular, o null.</summary>
    Task<FotoCelular?> ObtenerFotoAsync(Guid celularId, Guid fotoId, CancellationToken ct);

    /// <summary>Portada y cantidad de fotos de cada celular indicado, en una sola consulta (los que no tienen fotos no figuran).</summary>
    Task<IReadOnlyDictionary<Guid, PortadaDeCelular>> ObtenerPortadasAsync(IEnumerable<Guid> celularIds, CancellationToken ct);

    void AgregarGasto(GastoReacondicionamiento gasto);

    /// <summary>Borra el gasto (se confirma con <see cref="GuardarCambiosAsync"/>).</summary>
    void QuitarGasto(GastoReacondicionamiento gasto);

    /// <summary>Gastos de reacondicionamiento del celular, del más viejo al más nuevo.</summary>
    Task<IReadOnlyList<GastoReacondicionamiento>> ListarGastosAsync(Guid celularId, CancellationToken ct);

    /// <summary>Gasto del celular, o null.</summary>
    Task<GastoReacondicionamiento?> ObtenerGastoAsync(Guid celularId, Guid gastoId, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}
