using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Testeos;

namespace PuntoIOS.Application.Features.Testeos.Puertos;

/// <summary>Testeo completado con el nombre de quien lo inició (null si ese usuario ya no existe).</summary>
public sealed record TesteoConAutor(Testeo Testeo, string? IniciadoPor);

public interface ITesteoRepositorio
{
    /// <summary>
    /// Modelo del equipo de la orden, el canje o el celular, como lo ve quien abre el testeo ("Apple iPhone 13 128 GB").
    /// Null si la ficha no existe.
    /// </summary>
    Task<string?> DescribirEquipoAsync(string origen, Guid origenId, CancellationToken ct);

    void Agregar(Testeo testeo);

    /// <summary>Borra los testeos de la ficha que no llegaron a completarse: su código deja de servir.</summary>
    Task DescartarPendientesAsync(string origen, Guid origenId, CancellationToken ct);

    /// <summary>Los completados de la ficha, del más nuevo al más viejo.</summary>
    Task<PagedResult<TesteoConAutor>> ListarCompletadosAsync(
        string origen, Guid origenId, PageRequest pagina, CancellationToken ct);

    Task<Testeo?> ObtenerPorHuellaAsync(string huella, CancellationToken ct);

    Task<T> EjecutarEnTransaccionAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    /// <summary><c>FOR UPDATE</c>: dos envíos a la vez no completan dos veces el mismo testeo.</summary>
    Task BloquearPorHuellaAsync(string huella, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}
