using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Application.Features.Proveedores.Puertos;

/// <summary>Puerto de persistencia de proveedores. Siempre opera sobre el local actual.</summary>
public interface IProveedorRepositorio
{
    /// <summary>Los proveedores del local con esos ids (los que no existen, o son de otro local, no vienen).</summary>
    Task<IReadOnlyList<Proveedor>> ObtenerPorIdsAsync(IEnumerable<Guid> ids, CancellationToken ct);

    /// <summary>El proveedor del local con ese nombre normalizado (ver <see cref="Proveedor.NormalizarNombre"/>), o null.</summary>
    Task<Proveedor?> ObtenerPorNombreNormalizadoAsync(string nombreNormalizado, CancellationToken ct);

    /// <summary>
    /// Hasta <paramref name="maximo"/> proveedores cuyo nombre normalizado contiene <paramref name="nombreNormalizado"/>
    /// (vacío: todos), por orden alfabético.
    /// </summary>
    Task<IReadOnlyList<Proveedor>> BuscarAsync(string nombreNormalizado, int maximo, CancellationToken ct);

    void Agregar(Proveedor proveedor);

    /// <summary>
    /// Guarda los cambios. Devuelve false (y descarta el alta pendiente) si otra solicitud en paralelo ya registró un
    /// proveedor con el mismo nombre normalizado en el local: lo frena el índice único de la base.
    /// </summary>
    Task<bool> IntentarGuardarAsync(CancellationToken ct);
}
