using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>Usa el mismo contexto (scoped) que los demás repositorios: comparte la unidad de trabajo con ellos.</summary>
internal sealed class NotificacionRepositorio(PuntoIosDbContext db) : INotificacionRepositorio
{
    public void Agregar(Notificacion notificacion) => db.Notificaciones.Add(notificacion);

    public async Task<PagedResult<Notificacion>> ListarAsync(
        Guid usuarioId, bool soloNoLeidas, PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.Notificaciones.Where(n => n.UsuarioId == usuarioId);
        if (soloNoLeidas)
        {
            consulta = consulta.Where(n => n.LeidaEn == null);
        }

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(n => n.CreadaEn).ThenByDescending(n => n.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .AsNoTracking()
            .ToListAsync(ct);

        return new PagedResult<Notificacion>(items, pagina.Page, pagina.PageSize, total);
    }

    public Task<int> ContarNoLeidasAsync(Guid usuarioId, CancellationToken ct) =>
        db.Notificaciones.CountAsync(n => n.UsuarioId == usuarioId && n.LeidaEn == null, ct);

    public Task<Notificacion?> ObtenerDelUsuarioAsync(Guid id, Guid usuarioId, CancellationToken ct) =>
        db.Notificaciones.FirstOrDefaultAsync(n => n.Id == id && n.UsuarioId == usuarioId, ct);

    /// <summary>Un solo UPDATE en la base (respeta el filtro global por local).</summary>
    public Task<int> MarcarTodasLeidasAsync(Guid usuarioId, DateTimeOffset ahora, CancellationToken ct) =>
        db.Notificaciones
            .Where(n => n.UsuarioId == usuarioId && n.LeidaEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.LeidaEn, (DateTimeOffset?)ahora), ct);

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Lee usuarios, roles y permisos del módulo Identidad (solo lectura).</summary>
internal sealed class DestinatariosDeNotificaciones(PuntoIosDbContext db) : IDestinatariosDeNotificaciones
{
    public async Task<IReadOnlyList<Guid>> UsuariosConPermisoAsync(string permiso, CancellationToken ct) =>
        await db.Usuarios
            .Where(u => u.Activo && db.RolesPermisos.Any(rp => rp.RolId == u.RolId && rp.PermisoCodigo == permiso))
            .OrderBy(u => u.Nombre).ThenBy(u => u.Id)
            .Select(u => u.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> AdministradoresAsync(CancellationToken ct) =>
        await db.Usuarios
            .Where(u => u.Activo && u.RolId == RolesDeSistema.AdministradorId)
            .OrderBy(u => u.Nombre).ThenBy(u => u.Id)
            .Select(u => u.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> SoloActivosAsync(IEnumerable<Guid> usuarioIds, CancellationToken ct)
    {
        var ids = usuarioIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.Usuarios
            .Where(u => u.Activo && ids.Contains(u.Id))
            .Select(u => u.Id)
            .ToListAsync(ct);
    }
}
