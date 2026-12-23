using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Operaciones;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Ids de operación. Todo con SQL directo, para no depender de cuándo guarda el caso de uso. El <c>INSERT … ON CONFLICT DO
/// NOTHING</c> espera a la transacción que esté usando el mismo id: si se confirma no inserta, y si se descarta sí.
/// </summary>
internal sealed class OperacionesRepositorio(PuntoIosDbContext db, ILocalActual local) : IOperacionesRepositorio
{
    public async Task<OperacionPrevia?> ReservarAsync(
        Guid operacionId, string tipo, string huella, DateTimeOffset ahora, CancellationToken ct)
    {
        // Sin transacción el id quedaría gastado aunque la operación no se registre.
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("El id de operación se reserva dentro de una transacción.");
        }

        var insertadas = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO operaciones_registradas (local_id, operacion_id, tipo, huella, resultado_id, creada_en)
            VALUES ({local.LocalId}, {operacionId}, {tipo}, {huella}, {Guid.Empty}, {ahora})
            ON CONFLICT (local_id, operacion_id) DO NOTHING
            """,
            ct);
        return insertadas > 0
            ? null
            : await db.OperacionesRegistradas.AsNoTracking()
                .Where(o => o.OperacionId == operacionId)
                .Select(o => new OperacionPrevia(o.Tipo, o.Huella, o.ResultadoId))
                .SingleAsync(ct);
    }

    public Task CompletarAsync(Guid operacionId, Guid resultadoId, CancellationToken ct) =>
        db.OperacionesRegistradas
            .Where(o => o.OperacionId == operacionId)
            .ExecuteUpdateAsync(cambios => cambios.SetProperty(o => o.ResultadoId, resultadoId), ct);

    public Task SoltarAsync(Guid operacionId, CancellationToken ct) =>
        db.OperacionesRegistradas.Where(o => o.OperacionId == operacionId).ExecuteDeleteAsync(ct);
}
