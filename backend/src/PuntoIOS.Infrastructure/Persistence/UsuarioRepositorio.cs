using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Infrastructure.Persistence;

internal sealed class UsuarioRepositorio(PuntoIosDbContext db) : IUsuarioRepositorio
{
    private IQueryable<Usuario> ConRol => db.Usuarios.Include(u => u.Rol).ThenInclude(r => r.Permisos);

    public Task<Usuario?> ObtenerPorFirebaseUidAsync(string uid, CancellationToken ct) =>
        ConRol.FirstOrDefaultAsync(u => u.FirebaseUid == uid, ct);

    public Task<Usuario?> ObtenerPorEmailAsync(string emailNormalizado, CancellationToken ct) =>
        ConRol.FirstOrDefaultAsync(u => u.Email == emailNormalizado, ct);

    public Task<Usuario?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        ConRol.FirstOrDefaultAsync(u => u.Id == id, ct);

    public async Task<PagedResult<Usuario>> ListarAsync(PageRequest pagina, CancellationToken ct)
    {
        var total = await db.Usuarios.CountAsync(ct);
        var items = await ConRol
            .OrderBy(u => u.Nombre).ThenBy(u => u.Email)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<Usuario>(items, pagina.Page, pagina.PageSize, total);
    }

    public Task<int> ContarActivosConPermisoAsync(string permiso, CancellationToken ct) =>
        db.Usuarios.CountAsync(
            u => u.Activo && db.RolesPermisos.Any(rp => rp.RolId == u.RolId && rp.PermisoCodigo == permiso),
            ct);

    public Task<int> ContarActivosConRolAsync(Guid rolId, CancellationToken ct) =>
        db.Usuarios.CountAsync(u => u.Activo && u.RolId == rolId, ct);

    public void Agregar(Usuario usuario) => db.Usuarios.Add(usuario);

    /// <summary>
    /// Lista única de las columnas que guardan el id de un usuario en un registro del negocio. Solo
    /// <c>ordenes_reparacion.tecnico_usuario_id</c> tiene clave foránea; el resto son columnas sueltas, así que
    /// toda tabla nueva con un "…UsuarioId" tiene que sumarse acá. <c>notificaciones.usuario_id</c> queda afuera a
    /// propósito: es la bandeja del propio usuario y se borra con él. Se ignora el filtro por local porque el
    /// usuario es del sistema entero, no de un local.
    /// </summary>
    public async Task<bool> TieneActividadAsync(Guid usuarioId, CancellationToken ct) =>
        await db.OrdenesReparacion.IgnoreQueryFilters()
            .AnyAsync(o => o.TecnicoUsuarioId == usuarioId || o.CreadoPorUsuarioId == usuarioId, ct)
        || await db.Clientes.IgnoreQueryFilters().AnyAsync(c => c.CreadoPorUsuarioId == usuarioId, ct)
        || await db.Dispositivos.IgnoreQueryFilters().AnyAsync(d => d.CreadoPorUsuarioId == usuarioId, ct)
        || await db.FotosOrden.IgnoreQueryFilters()
            .AnyAsync(f => f.CreadoPorUsuarioId == usuarioId || f.EliminadaPorUsuarioId == usuarioId, ct)
        || await db.VersionesPresupuesto.IgnoreQueryFilters()
            .AnyAsync(
                v => v.CreadoPorUsuarioId == usuarioId
                    || v.RespondidoPorUsuarioId == usuarioId
                    || v.EliminadaPorUsuarioId == usuarioId,
                ct)
        || await db.Auditoria.IgnoreQueryFilters().AnyAsync(r => r.UsuarioId == usuarioId, ct)
        || await db.Proveedores.IgnoreQueryFilters().AnyAsync(p => p.CreadoPorUsuarioId == usuarioId, ct)
        || await db.CelularesEnVenta.IgnoreQueryFilters().AnyAsync(c => c.CreadoPorUsuarioId == usuarioId, ct)
        || await db.FotosCelular.IgnoreQueryFilters()
            .AnyAsync(f => f.CreadoPorUsuarioId == usuarioId || f.EliminadaPorUsuarioId == usuarioId, ct)
        || await db.GastosReacondicionamiento.IgnoreQueryFilters().AnyAsync(g => g.CreadoPorUsuarioId == usuarioId, ct);

    public async Task EliminarAsync(Usuario usuario, CancellationToken ct)
    {
        var notificaciones = await db.Notificaciones.IgnoreQueryFilters()
            .Where(n => n.UsuarioId == usuario.Id)
            .ToListAsync(ct);
        db.Notificaciones.RemoveRange(notificaciones);
        db.Usuarios.Remove(usuario);
    }

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

internal sealed class RolRepositorio(PuntoIosDbContext db) : IRolRepositorio
{
    public async Task<IReadOnlyList<Rol>> ListarAsync(CancellationToken ct) =>
        await db.Roles.Include(r => r.Permisos).OrderBy(r => r.Nombre).ToListAsync(ct);

    public Task<Rol?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.Roles.Include(r => r.Permisos).FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<bool> ExisteNombreNormalizadoAsync(string nombreNormalizado, Guid? excluirId, CancellationToken ct) =>
        db.Roles.AnyAsync(
            r => r.NombreNormalizado == nombreNormalizado && (!excluirId.HasValue || r.Id != excluirId.Value), ct);

    public Task<int> ContarUsuariosAsync(Guid rolId, CancellationToken ct) =>
        db.Usuarios.CountAsync(u => u.RolId == rolId, ct);

    public void Agregar(Rol rol) => db.Roles.Add(rol);

    public void Eliminar(Rol rol) => db.Roles.Remove(rol);

    public async Task GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictoDeConcurrenciaException();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_roles_nombre_normalizado",
        })
        {
            throw new ConflictoDeNombreDeRolException();
        }
    }
}
