using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.Identidad.Puertos;

/// <summary>Orden permitido para el listado de cuentas de cliente (el valor por defecto es <c>creada_desc</c>).</summary>
public static class OrdenCuentasCliente
{
    public const string Creada = "creada";
    public const string UltimoIngreso = "ultimoingreso";
    public const string Email = "email";
    public const string Nombre = "nombre";
    public const string Ascendente = "asc";
    public const string Descendente = "desc";

    /// <summary>Clave de orden ya resuelta: campo de la lista blanca y dirección.</summary>
    public sealed record OpcionesOrden(string Campo, bool Descendente)
    {
        public static OpcionesOrden Desde(string? sortBy, string? sortDirection)
        {
            var campo = (sortBy ?? string.Empty).Trim().ToLowerInvariant();
            if (campo is not (Creada or UltimoIngreso or Email or Nombre))
            {
                campo = Creada;
            }

            var descendente = !string.Equals(sortDirection, Ascendente, StringComparison.OrdinalIgnoreCase);
            return new OpcionesOrden(campo, descendente);
        }
    }
}

/// <summary>Persistencia de cuentas de cliente. Los listados excluyen a quien ya es personal.</summary>
public interface ICuentaClienteRepositorio
{
    Task<CuentaCliente?> ObtenerPorFirebaseUidAsync(string uid, CancellationToken ct);

    /// <param name="emailNormalizado">Email ya normalizado con <c>Usuario.NormalizarEmail</c>.</param>
    Task<CuentaCliente?> ObtenerPorEmailAsync(string emailNormalizado, CancellationToken ct);

    Task<CuentaCliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct);

    /// <summary>Cuenta vinculada con esa ficha de cliente (como mucho una, por el índice único), o null.</summary>
    Task<CuentaCliente?> ObtenerPorClienteIdAsync(Guid clienteId, CancellationToken ct);

    /// <summary>Cuentas vinculadas con alguna de esas fichas (a lo sumo una por ficha), para armar los DTO de clientes.</summary>
    Task<IReadOnlyList<CuentaCliente>> ListarPorClienteIdsAsync(IEnumerable<Guid> clienteIds, CancellationToken ct);

    /// <summary>
    /// Cuenta web (S23.8b): la cuenta con ese id si NO es personal (misma exclusión que <see cref="ListarAsync"/>), o null.
    /// </summary>
    Task<CuentaCliente?> ObtenerCuentaWebAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Cuentas web sin ficha (S23.8b): no son personal y no están vinculadas con ninguna ficha. <paramref name="buscar"/>
    /// filtra por email, nombre, apellido o teléfono (cada palabra en alguno de ellos; solo números y símbolos se compara
    /// con los dígitos del teléfono). Orden: la más nueva primero.
    /// </summary>
    Task<PagedResult<CuentaCliente>> ListarSinFichaAsync(string? buscar, PageRequest pagina, CancellationToken ct);

    /// <summary>
    /// Cuentas que no son personal (ni por uid ni por email de un <see cref="Domain.Identidad.Usuario"/>), con
    /// búsqueda opcional por email o nombre y orden por la lista blanca del repositorio.
    /// </summary>
    Task<PagedResult<CuentaCliente>> ListarAsync(
        string buscar,
        PageRequest pagina,
        OrdenCuentasCliente.OpcionesOrden orden,
        CancellationToken ct);

    void Agregar(CuentaCliente cuenta);

    /// <summary>
    /// Guarda los cambios pendientes (también los registros de auditoría agregados en la misma unidad de trabajo).
    /// Lanza <see cref="ObtenerSesion.ConflictoDeCuentaException"/> si choca con el uid único y
    /// <see cref="Common.Exceptions.ConflictoDeClienteVinculadoException"/> si la ficha ya quedó vinculada a otra cuenta.
    /// </summary>
    Task GuardarCambiosAsync(CancellationToken ct);
}
