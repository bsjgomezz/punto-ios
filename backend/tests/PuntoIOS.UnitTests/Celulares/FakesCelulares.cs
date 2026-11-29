using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.UnitTests.Celulares;

internal sealed class CelularRepoEnMemoria : ICelularRepositorio
{
    public List<CelularEnVenta> Celulares { get; } = [];

    public List<FotoCelular> Fotos { get; } = [];

    public List<GastoReacondicionamiento> Gastos { get; } = [];

    public int Guardados { get; private set; }

    public int Bloqueos { get; private set; }

    public Task<CelularEnVenta?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Celulares.FirstOrDefault(c => c.Id == id));

    public Task<PagedResult<CelularEnVenta>> ListarAsync(FiltroDeCelulares filtro, PageRequest pagina, CancellationToken ct)
    {
        var items = Celulares
            .Where(c => filtro.Estado is null || c.Estado == filtro.Estado)
            .Where(c => filtro.Texto is null || c.Modelo.Contains(filtro.Texto, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.CreadoEn)
            .ToList();
        return Task.FromResult(new PagedResult<CelularEnVenta>(
            items.Skip(pagina.Skip).Take(pagina.PageSize).ToList(), pagina.Page, pagina.PageSize, items.Count));
    }

    public Task<CelularEnVenta?> ObtenerNoArchivadoPorImeiAsync(string imeiNormalizado, Guid? excluirId, CancellationToken ct) =>
        Task.FromResult(Celulares.FirstOrDefault(c =>
            c.Imei == imeiNormalizado && c.Estado != EstadosDeCelular.Archivado && c.Id != excluirId));

    public Task<T> EjecutarConCelularBloqueadoAsync<T>(Guid celularId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        Bloqueos++;
        return operacion(ct);
    }

    public void Agregar(CelularEnVenta celular) => Celulares.Add(celular);

    public void AgregarFoto(FotoCelular foto) => Fotos.Add(foto);

    public Task<IReadOnlyList<FotoCelular>> ListarFotosAsync(Guid celularId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<FotoCelular>>(
            Fotos.Where(f => f.CelularId == celularId && !f.EstaEliminada).OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ToList());

    public Task<FotoCelular?> ObtenerFotoAsync(Guid celularId, Guid fotoId, CancellationToken ct) =>
        Task.FromResult(Fotos.FirstOrDefault(f => f.CelularId == celularId && f.Id == fotoId && !f.EstaEliminada));

    public Task<IReadOnlyDictionary<Guid, PortadaDeCelular>> ObtenerPortadasAsync(IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        var ids = celularIds.ToHashSet();
        IReadOnlyDictionary<Guid, PortadaDeCelular> portadas = Fotos
            .Where(f => ids.Contains(f.CelularId) && !f.EstaEliminada)
            .GroupBy(f => f.CelularId)
            .ToDictionary(g => g.Key, g => new PortadaDeCelular(g.Key, g.OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).First().Id, g.Count()));
        return Task.FromResult(portadas);
    }

    public void AgregarGasto(GastoReacondicionamiento gasto) => Gastos.Add(gasto);

    public void QuitarGasto(GastoReacondicionamiento gasto) => Gastos.Remove(gasto);

    public Task<IReadOnlyList<GastoReacondicionamiento>> ListarGastosAsync(Guid celularId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GastoReacondicionamiento>>(
            Gastos.Where(g => g.CelularId == celularId).OrderBy(g => g.CreadoEn).ToList());

    public Task<GastoReacondicionamiento?> ObtenerGastoAsync(Guid celularId, Guid gastoId, CancellationToken ct) =>
        Task.FromResult(Gastos.FirstOrDefault(g => g.CelularId == celularId && g.Id == gastoId));

    public Task GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.CompletedTask;
    }
}

/// <summary>Usuario autenticado con los permisos indicados (para lo que depende de celulares.ver_costos).</summary>
internal sealed class UsuarioConPermisos(Guid usuarioId, params string[] permisos) : ICurrentUserAccessor
{
    public CurrentUser? GetCurrentUser() => new("uid", "a@b.com", true, null, usuarioId, "Gestión", permisos);
}
