using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Adaptador de las solicitudes de acceso. Se registran al identificar a quien no está registrado, como efecto
/// secundario de mejor esfuerzo: las fallas de lectura y guardado se dejan en el log (el caso de uso las ignora) y
/// el uid duplicado por dos solicitudes en paralelo de la misma cuenta nueva no es un error.
/// </summary>
internal sealed class SolicitudAccesoRepositorio(PuntoIosDbContext db, ILogger<SolicitudAccesoRepositorio> logger)
    : ISolicitudAccesoRepositorio
{
    public Task<SolicitudAcceso?> ObtenerPorFirebaseUidAsync(string uid, CancellationToken ct) =>
        RegistrandoFallasAsync(() => db.SolicitudesAcceso.FirstOrDefaultAsync(s => s.FirebaseUid == uid, ct), "leer");

    public Task<SolicitudAcceso?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.SolicitudesAcceso.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<int> ContarAsync(CancellationToken ct) =>
        RegistrandoFallasAsync(() => db.SolicitudesAcceso.CountAsync(ct), "contar");

    public async Task<IReadOnlyList<SolicitudAcceso>> ListarPendientesAsync(int maximo, CancellationToken ct) =>
        await db.SolicitudesAcceso
            .Where(s => !db.Usuarios.Any(u => u.Email == s.Email))
            .OrderByDescending(s => s.UltimaVezEn).ThenByDescending(s => s.Id)
            .Take(maximo)
            .ToListAsync(ct);

    public void Agregar(SolicitudAcceso solicitud) => db.SolicitudesAcceso.Add(solicitud);

    public void Eliminar(SolicitudAcceso solicitud) => db.SolicitudesAcceso.Remove(solicitud);

    public async Task EliminarPorEmailAsync(string emailNormalizado, CancellationToken ct)
    {
        var solicitudes = await db.SolicitudesAcceso.Where(s => s.Email == emailNormalizado).ToListAsync(ct);
        db.SolicitudesAcceso.RemoveRange(solicitudes);
    }

    public async Task GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Otra solicitud en paralelo de la misma cuenta nueva ya la insertó: no hay nada más que hacer.
            DescartarCambiosPendientes();
            logger.LogDebug("Solicitud de acceso ya registrada en paralelo; se ignora el duplicado.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Que no quede en el contexto un cambio que vuelva a fallar en el próximo guardado de la misma solicitud HTTP.
            DescartarCambiosPendientes();
            logger.LogWarning(ex, "No se pudo guardar la solicitud de acceso.");
            throw;
        }
    }

    private void DescartarCambiosPendientes()
    {
        foreach (var entrada in db.ChangeTracker.Entries<SolicitudAcceso>()
                     .Where(e => e.State != EntityState.Unchanged && e.State != EntityState.Detached)
                     .ToList())
        {
            entrada.State = EntityState.Detached;
        }
    }

    private async Task<T> RegistrandoFallasAsync<T>(Func<Task<T>> consulta, string operacion)
    {
        try
        {
            return await consulta();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "No se pudo {Operacion} las solicitudes de acceso.", operacion);
            throw;
        }
    }
}
