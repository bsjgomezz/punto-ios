using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.Application.Features.Clientes.Puertos;

/// <summary>Puerto de persistencia de clientes. Siempre opera sobre el local actual.</summary>
public interface IClienteRepositorio
{
    Task<Cliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<Cliente>> ObtenerPorIdsAsync(IEnumerable<Guid> ids, CancellationToken ct);

    /// <summary>
    /// Cliente cuyo código de seguimiento vigente tiene esa huella (ver <c>CodigoSeguimiento.Huella</c>), o null.
    /// Un código regenerado deja de encontrarse porque la huella guardada pasa a ser la del código nuevo. Nunca devuelve
    /// una ficha anulada (S23.8b).
    /// </summary>
    Task<Cliente?> ObtenerPorHuellaDeCodigoAsync(string huella, CancellationToken ct);

    /// <summary>Clientes no anulados cuyo teléfono normalizado coincide (para detectar duplicados).</summary>
    Task<IReadOnlyList<Cliente>> BuscarPorTelefonoAsync(string telefonoNormalizado, CancellationToken ct);

    /// <summary>
    /// Busca por nombre, apellido, email o teléfono. Sin texto devuelve todos. Orden: apellido, nombre. Excluye las fichas
    /// anuladas.
    /// </summary>
    Task<PagedResult<Cliente>> BuscarAsync(string? texto, PageRequest pagina, CancellationToken ct);

    /// <summary>
    /// Transacción que empieza bloqueando (en orden de id) las fichas
    /// <paramref name="clienteIds"/> y las cuentas web <paramref name="cuentaIds"/> más las vinculadas con esas fichas, y
    /// después ejecuta <paramref name="operacion"/> (S23.8b: anular y crear, vincular y desvincular la cuenta web). Antes de
    /// bloquear se limpia el seguimiento de entidades: la operación tiene que leer todo adentro. Si la operación lanza una
    /// excepción no se confirma nada.
    /// </summary>
    Task<T> EjecutarConFichasBloqueadasAsync<T>(
        IReadOnlyCollection<Guid> clienteIds,
        IReadOnlyCollection<Guid> cuentaIds,
        Func<CancellationToken, Task<T>> operacion,
        CancellationToken ct);

    /// <summary>
    /// Toma la ficha en modo compartido (<c>FOR SHARE</c>) hasta el fin de la transacción de quien llama: espera a quien la
    /// esté anulando o editando y no deja que la anulen mientras tanto; dos que la comparten no se esperan. La ficha se lee
    /// después.
    /// </summary>
    Task CompartirFichaAsync(Guid clienteId, CancellationToken ct);

    void Agregar(Cliente cliente);

    Task GuardarCambiosAsync(CancellationToken ct);
}
