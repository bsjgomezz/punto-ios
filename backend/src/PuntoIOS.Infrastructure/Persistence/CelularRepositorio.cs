using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Infrastructure.Persistence;

internal sealed class CelularRepositorio(PuntoIosDbContext db) : ICelularRepositorio
{
    /// <summary>Dígitos que muestra el IMEI enmascarado: la búsqueda por IMEI usa solo esos (no revela nada más).</summary>
    private const int DigitosDeImeiBuscables = 4;

    public Task<CelularEnVenta?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.CelularesEnVenta.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<PagedResult<CelularEnVenta>> ListarAsync(FiltroDeCelulares filtro, PageRequest pagina, CancellationToken ct)
    {
        IQueryable<CelularEnVenta> consulta = db.CelularesEnVenta;

        if (filtro.Estado is { } estado)
        {
            consulta = consulta.Where(c => c.Estado == estado);
        }

        // Cada palabra debe aparecer en la marca, el modelo o el color; 4 dígitos también buscan el final del IMEI.
        foreach (var palabra in (filtro.Texto ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var patron = $"%{EscaparLike(palabra)}%";
            if (palabra.Length == DigitosDeImeiBuscables && palabra.All(char.IsAsciiDigit))
            {
                consulta = consulta.Where(c =>
                    EF.Functions.ILike(c.Marca, patron)
                    || EF.Functions.ILike(c.Modelo, patron)
                    || (c.Color != null && EF.Functions.ILike(c.Color, patron))
                    || c.Imei.EndsWith(palabra));
            }
            else
            {
                consulta = consulta.Where(c =>
                    EF.Functions.ILike(c.Marca, patron)
                    || EF.Functions.ILike(c.Modelo, patron)
                    || (c.Color != null && EF.Functions.ILike(c.Color, patron)));
            }
        }

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(c => c.CreadoEn).ThenByDescending(c => c.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<CelularEnVenta>(items, pagina.Page, pagina.PageSize, total);
    }

    public Task<CelularEnVenta?> ObtenerNoArchivadoPorImeiAsync(string imeiNormalizado, Guid? excluirId, CancellationToken ct) =>
        db.CelularesEnVenta.FirstOrDefaultAsync(
            c => c.Imei == imeiNormalizado && c.Estado != EstadosDeCelular.Archivado && (excluirId == null || c.Id != excluirId),
            ct);

    /// <summary>Mismo mecanismo que las órdenes: transacción y <c>SELECT … FOR UPDATE</c> sobre la fila del celular.</summary>
    public Task<T> EjecutarConCelularBloqueadoAsync<T>(Guid celularId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);

            // Si el celular no existe no se bloquea nada y la operación lo verá como inexistente (no se borran celulares).
            await db.Database.ExecuteSqlAsync($"SELECT id FROM celulares_en_venta WHERE id = {celularId} FOR UPDATE", ct);

            var resultado = await operacion(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }

    public void Agregar(CelularEnVenta celular) => db.CelularesEnVenta.Add(celular);

    public void AgregarFoto(FotoCelular foto) => db.FotosCelular.Add(foto);

    public async Task<IReadOnlyList<FotoCelular>> ListarFotosAsync(Guid celularId, CancellationToken ct) =>
        await db.FotosCelular
            .Where(f => f.CelularId == celularId && f.EliminadaEn == null)
            .OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ThenBy(f => f.Id)
            .ToListAsync(ct);

    public Task<FotoCelular?> ObtenerFotoAsync(Guid celularId, Guid fotoId, CancellationToken ct) =>
        db.FotosCelular.FirstOrDefaultAsync(f => f.CelularId == celularId && f.Id == fotoId && f.EliminadaEn == null, ct);

    public async Task<IReadOnlyDictionary<Guid, PortadaDeCelular>> ObtenerPortadasAsync(
        IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        var ids = celularIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, PortadaDeCelular>();
        }

        // Son a lo sumo 6 fotos por celular y una página de celulares: se traen los ids y se arma en memoria.
        var fotos = await db.FotosCelular
            .Where(f => ids.Contains(f.CelularId) && f.EliminadaEn == null)
            .OrderBy(f => f.Orden).ThenBy(f => f.CreadoEn).ThenBy(f => f.Id)
            .Select(f => new { f.CelularId, f.Id })
            .ToListAsync(ct);

        return fotos
            .GroupBy(f => f.CelularId)
            .ToDictionary(g => g.Key, g => new PortadaDeCelular(g.Key, g.First().Id, g.Count()));
    }

    public void AgregarGasto(GastoReacondicionamiento gasto) => db.GastosReacondicionamiento.Add(gasto);

    public void QuitarGasto(GastoReacondicionamiento gasto) => db.GastosReacondicionamiento.Remove(gasto);

    public async Task<IReadOnlyList<GastoReacondicionamiento>> ListarGastosAsync(Guid celularId, CancellationToken ct) =>
        await db.GastosReacondicionamiento
            .Where(g => g.CelularId == celularId)
            .OrderBy(g => g.CreadoEn).ThenBy(g => g.Id)
            .ToListAsync(ct);

    public Task<GastoReacondicionamiento?> ObtenerGastoAsync(Guid celularId, Guid gastoId, CancellationToken ct) =>
        db.GastosReacondicionamiento.FirstOrDefaultAsync(g => g.CelularId == celularId && g.Id == gastoId, ct);

    public Task GuardarCambiosAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
