using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Application.Features.Proveedores.Puertos;

/// <summary>Puerto de persistencia de proveedores. Siempre opera sobre el local actual.</summary>
public interface IProveedorRepositorio
{
    /// <summary>Los proveedores del local con esos ids (los que no existen, o son de otro local, no vienen).</summary>
    Task<IReadOnlyList<Proveedor>> ObtenerPorIdsAsync(IEnumerable<Guid> ids, CancellationToken ct);

    /// <summary>El proveedor del local con ese nombre normalizado (ver <see cref="Proveedor.NormalizarNombre"/>), o null.</summary>
    Task<Proveedor?> ObtenerPorNombreNormalizadoAsync(string nombreNormalizado, CancellationToken ct);

    /// <summary>El proveedor del local con ese id (activo o no), o null.</summary>
    Task<Proveedor?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Hasta <paramref name="maximo"/> proveedores ACTIVOS cuyo nombre normalizado contiene
    /// <paramref name="nombreNormalizado"/> (vacío: todos), por orden alfabético (la búsqueda del presupuesto).
    /// </summary>
    Task<IReadOnlyList<Proveedor>> BuscarAsync(string nombreNormalizado, int maximo, CancellationToken ct);

    /// <summary>
    /// Proveedores del local por orden alfabético, paginados, cuyo nombre normalizado contiene
    /// <paramref name="nombreNormalizado"/> (vacío: todos); los dados de baja solo con <paramref name="incluirInactivos"/>.
    /// </summary>
    Task<PagedResult<Proveedor>> ListarAsync(
        string nombreNormalizado, bool incluirInactivos, PageRequest pagina, CancellationToken ct);

    void Agregar(Proveedor proveedor);

    /// <summary>
    /// Guarda los cambios. Devuelve false (y descarta lo pendiente: el alta o la edición y su registro de auditoría) si otra
    /// solicitud en paralelo ya registró un proveedor con el mismo nombre normalizado en el local: lo frena el índice
    /// único de la base.
    /// </summary>
    Task<bool> IntentarGuardarAsync(CancellationToken ct);
}
