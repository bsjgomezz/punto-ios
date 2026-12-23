using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;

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
    /// Mira todas las columnas que guardan el id de un usuario. La lista sale del modelo (las propiedades "…UsuarioId" de cada
    /// tabla), así una tabla nueva queda incluida sola. <c>notificaciones</c> queda afuera a propósito: es la bandeja del
    /// propio usuario y se borra con él. Los ids que viajan dentro de una columna JSON (las ofertas de un canje, los
    /// comprobantes) siempre dejan además su registro en la auditoría. No se filtra por local porque el usuario es del sistema
    /// entero, no de un local.
    /// </summary>
    public async Task<bool> TieneActividadAsync(Guid usuarioId, CancellationToken ct)
    {
        var consultas =
            from entidad in db.Model.GetEntityTypes()
            where !entidad.IsMappedToJson() && entidad.ClrType != typeof(Notificacion) && entidad.GetTableName() is not null
            let tabla = StoreObjectIdentifier.Table(entidad.GetTableName()!, entidad.GetSchema())
            from propiedad in entidad.GetProperties()
            where propiedad.Name.EndsWith("UsuarioId", StringComparison.Ordinal)
            select $"EXISTS (SELECT 1 FROM \"{tabla.Name}\" WHERE \"{propiedad.GetColumnName(tabla)}\" = {{0}})";

        // Los nombres salen del modelo, nunca de lo que mandó alguien; el id va como parámetro.
#pragma warning disable EF1002
        return await db.Database
            .SqlQueryRaw<bool>($"SELECT {string.Join(" OR ", consultas)} AS \"Value\"", usuarioId)
            .SingleAsync(ct);
#pragma warning restore EF1002
    }

    public async Task EliminarAsync(Usuario usuario, CancellationToken ct)
    {
        var notificaciones = await db.Notificaciones.IgnoreQueryFilters()
            .Where(n => n.UsuarioId == usuario.Id)
            .ToListAsync(ct);
        db.Notificaciones.RemoveRange(notificaciones);
        db.Usuarios.Remove(usuario);
    }

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    /// <summary>
    /// El turno lo da la fila del rol Administrador: no se borra nunca, y bloquearla no molesta a quien solo lee ni a la clave
    /// foránea de los usuarios.
    /// </summary>
    public Task<T> EjecutarConAccesosBloqueadosAsync<T>(Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlAsync(
                $"SELECT id FROM roles WHERE id = {RolesDeSistema.AdministradorId} FOR NO KEY UPDATE", ct);
            var resultado = await operacion(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }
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
