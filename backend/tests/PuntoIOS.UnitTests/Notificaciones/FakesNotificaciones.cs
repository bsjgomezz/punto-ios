using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Dispositivos.Puertos;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.UnitTests.Notificaciones;

internal sealed class NotificacionRepoEnMemoria : INotificacionRepositorio
{
    public List<Notificacion> Notificaciones { get; } = [];

    public int Guardados { get; private set; }

    public void Agregar(Notificacion notificacion) => Notificaciones.Add(notificacion);

    public Task<PagedResult<Notificacion>> ListarAsync(
        Guid usuarioId, bool soloNoLeidas, PageRequest pagina, CancellationToken ct)
    {
        var items = Notificaciones
            .Where(n => n.UsuarioId == usuarioId && (!soloNoLeidas || n.LeidaEn is null))
            .OrderByDescending(n => n.CreadaEn).ThenByDescending(n => n.Id)
            .ToList();
        return Task.FromResult(new PagedResult<Notificacion>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public Task<int> ContarNoLeidasAsync(Guid usuarioId, CancellationToken ct) =>
        Task.FromResult(Notificaciones.Count(n => n.UsuarioId == usuarioId && n.LeidaEn is null));

    public Task<Notificacion?> ObtenerDelUsuarioAsync(Guid id, Guid usuarioId, CancellationToken ct) =>
        Task.FromResult(Notificaciones.FirstOrDefault(n => n.Id == id && n.UsuarioId == usuarioId));

    public Task<int> MarcarTodasLeidasAsync(Guid usuarioId, DateTimeOffset ahora, CancellationToken ct)
    {
        var noLeidas = Notificaciones.Where(n => n.UsuarioId == usuarioId && n.LeidaEn is null).ToList();
        foreach (var notificacion in noLeidas)
        {
            notificacion.MarcarLeida(ahora);
        }

        return Task.FromResult(noLeidas.Count);
    }

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }

    /// <summary>Destinatarios de las notificaciones de ese tipo, en el orden en que se agregaron.</summary>
    public List<Guid> Para(string tipo) => Notificaciones.Where(n => n.Tipo == tipo).Select(n => n.UsuarioId).ToList();
}

/// <summary>Usuarios del sistema en memoria: id, si está activo y los permisos de su rol.</summary>
internal sealed class DestinatariosEnMemoria : IDestinatariosDeNotificaciones
{
    public List<(Guid Id, bool Activo, string[] Permisos)> Usuarios { get; } = [];

    public DestinatariosEnMemoria Con(Guid id, bool activo = true, params string[] permisos)
    {
        Usuarios.Add((id, activo, permisos));
        return this;
    }

    public Task<IReadOnlyList<Guid>> UsuariosConPermisoAsync(string permiso, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            Usuarios.Where(u => u.Activo && u.Permisos.Contains(permiso)).Select(u => u.Id).ToList());

    public Task<IReadOnlyList<Guid>> AdministradoresAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(Usuarios.Where(u => u.Activo).Select(u => u.Id).ToList());

    public Task<IReadOnlyList<Guid>> SoloActivosAsync(IEnumerable<Guid> usuarioIds, CancellationToken ct)
    {
        var ids = usuarioIds.ToHashSet();
        return Task.FromResult<IReadOnlyList<Guid>>(
            Usuarios.Where(u => u.Activo && ids.Contains(u.Id)).Select(u => u.Id).ToList());
    }
}

internal static class Notificadores
{
    /// <summary>Notificador sin usuarios a quienes avisar: para las pruebas que no miran los avisos.</summary>
    public static NotificadorDeReparaciones SinDestinatarios(IClienteRepositorio clientes, IDispositivoRepositorio dispositivos) =>
        new(new NotificacionRepoEnMemoria(), new DestinatariosEnMemoria(), clientes, dispositivos);

    /// <summary>Aviso de stock bajo sin usuarios a quienes avisar.</summary>
    public static NotificadorDeStockBajo DeStockSinDestinatarios() => new(new NotificacionRepoEnMemoria(), new DestinatariosEnMemoria());
}
