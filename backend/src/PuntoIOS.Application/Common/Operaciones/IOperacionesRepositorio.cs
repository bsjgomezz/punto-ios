namespace PuntoIOS.Application.Common.Operaciones;

/// <summary>Lo que ya se registró con un id de operación.</summary>
public sealed record OperacionPrevia(string Tipo, string Huella, Guid ResultadoId);

/// <summary>
/// Ids de operación ya usados en el local (índice único por local e id). Todo va dentro de la transacción de quien registra.
/// </summary>
public interface IOperacionesRepositorio
{
    /// <summary>
    /// Se queda con el id, o devuelve lo que ya se registró con él. Si otra solicitud lo está usando en este momento, espera a
    /// que termine: si se confirma, devuelve lo suyo; si no, el id queda para esta.
    /// </summary>
    Task<OperacionPrevia?> ReservarAsync(Guid operacionId, string tipo, string huella, DateTimeOffset ahora, CancellationToken ct);

    /// <summary>Anota qué se registró con el id reservado.</summary>
    Task CompletarAsync(Guid operacionId, Guid resultadoId, CancellationToken ct);

    /// <summary>Suelta el id reservado: no se registró nada y se puede volver a usar.</summary>
    Task SoltarAsync(Guid operacionId, CancellationToken ct);
}
