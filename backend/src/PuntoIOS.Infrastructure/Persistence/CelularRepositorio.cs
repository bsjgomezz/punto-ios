using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

internal sealed class CelularRepositorio(PuntoIosDbContext db) : ICelularRepositorio
{
    /// <summary>Dígitos que muestra el IMEI enmascarado: la búsqueda por IMEI usa solo esos (no revela nada más).</summary>
    private const int DigitosDeImeiBuscables = 4;

    /// <summary>Acciones de la auditoría con las que se cae una venta: el celular queda oculto sin que nadie lo oculte.</summary>
    private static readonly string[] AccionesDeVentaCaida =
        [AccionesAuditadas.ReservaCancelada, AccionesAuditadas.ReservaVencida, AccionesAuditadas.VentaAnulada];

    /// <summary>Todas las acciones que le cambian el estado a un celular (a mano, reservar, liberar, vender y anular la venta).</summary>
    private static readonly string[] AccionesQueCambianElEstado =
        [AccionesAuditadas.EstadoCambiado, AccionesAuditadas.Reservado, AccionesAuditadas.Vendido, .. AccionesDeVentaCaida];

    public Task<CelularEnVenta?> ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        db.CelularesEnVenta.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<int> ContarAsync(FiltroDeCelulares filtro, CancellationToken ct) => Filtrar(filtro).CountAsync(ct);

    /// <summary>Los celulares que cumplen el filtro, sin ordenar: la única regla para la lista y para contarlos.</summary>
    private IQueryable<CelularEnVenta> Filtrar(FiltroDeCelulares filtro)
    {
        IQueryable<CelularEnVenta> consulta = db.CelularesEnVenta;

        if (filtro.Estado is { } estado)
        {
            consulta = consulta.Where(c => c.Estado == estado);
        }

        if (filtro.ConPrecio)
        {
            consulta = consulta.Where(c => c.PrecioVenta != null);
        }

        if (filtro.Id is { } id)
        {
            consulta = consulta.Where(c => c.Id == id);
        }

        consulta = filtro.Pendiente switch
        {
            FiltrosDePendienteDeCelular.Publicar => ConVentaCaida(consulta),
            FiltrosDePendienteDeCelular.Costo => consulta.Where(c => c.Estado == EstadosDeCelular.Vendido
                && db.VentasCelular.Any(v => v.CelularId == c.Id && v.AnuladaEn == null && v.CostoTotalSnapshot == null)),
            _ => consulta,
        };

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

        return consulta;
    }

    /// <summary>Los ocultos cuyo último cambio de estado en la auditoría es una venta caída.</summary>
    private IQueryable<CelularEnVenta> ConVentaCaida(IQueryable<CelularEnVenta> celulares) => celulares
        .Where(c => c.Estado == EstadosDeCelular.Oculto)
        .Where(c => AccionesDeVentaCaida.Contains(db.Auditoria
            .Where(r => r.Entidad == EntidadesAuditadas.Celular
                && r.EntidadId == c.Id
                && AccionesQueCambianElEstado.Contains(r.Accion))
            .OrderByDescending(r => r.Fecha).ThenByDescending(r => r.Id)
            .Select(r => r.Accion)
            .FirstOrDefault()));

    public async Task<PagedResult<CelularEnVenta>> ListarAsync(FiltroDeCelulares filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta = Filtrar(filtro);
        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(c => c.CreadoEn).ThenByDescending(c => c.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        return new PagedResult<CelularEnVenta>(items, pagina.Page, pagina.PageSize, total);
    }

    public Task<CelularEnVenta?> ObtenerEnStockPorImeiAsync(string imeiNormalizado, Guid? excluirId, CancellationToken ct) =>
        db.CelularesEnVenta.FirstOrDefaultAsync(
            c => c.Imei == imeiNormalizado
                && c.Estado != EstadosDeCelular.Archivado
                && c.Estado != EstadosDeCelular.Vendido
                && (excluirId == null || c.Id != excluirId),
            ct);

    public Task<VentaDeCelular?> ObtenerVentaAnteriorAsync(CelularEnVenta celular, CancellationToken ct) =>
        db.VentasCelular.AsNoTracking()
            .Where(v => v.AnuladaEn == null
                && v.CelularId != celular.Id
                && v.VendidaEn <= celular.CreadoEn
                && db.CelularesEnVenta.Any(c => c.Id == v.CelularId && c.Imei == celular.Imei))
            .OrderByDescending(v => v.VendidaEn)
            .FirstOrDefaultAsync(ct);

    /// <summary>Mismo mecanismo que las órdenes: transacción y <c>SELECT … FOR UPDATE</c> sobre la fila del celular.</summary>
    public Task<T> EjecutarConCelularBloqueadoAsync<T>(Guid celularId, Func<CancellationToken, Task<T>> operacion, CancellationToken ct) =>
        EjecutarConCelularBloqueadoAsync(celularId, operacion, (conElCelular, token) => conElCelular(token), ct);

    public Task<T> EjecutarConCelularBloqueadoAsync<T>(
        Guid celularId,
        Func<CancellationToken, Task<T>> operacion,
        Func<Func<CancellationToken, Task<T>>, CancellationToken, Task<T>> antes,
        CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            var resultado = await antes(
                async token =>
                {
                    // Si el celular no existe no se bloquea nada y la operación lo verá como inexistente (no se borran celulares).
                    await db.Database.ExecuteSqlAsync(
                        $"SELECT id FROM celulares_en_venta WHERE id = {celularId} FOR UPDATE", token);
                    return await operacion(token);
                },
                ct);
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

    public Task<Local?> ObtenerLocalAsync(Guid localId, CancellationToken ct) =>
        db.Locales.FirstOrDefaultAsync(l => l.Id == localId, ct);

    public async Task<IReadOnlyDictionary<Guid, ClienteDeCelular>> ObtenerClientesAsync(
        IEnumerable<Guid> clienteIds, CancellationToken ct)
    {
        var ids = clienteIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, ClienteDeCelular>();
        }

        var clientes = await db.Clientes.AsNoTracking()
            .Where(c => ids.Contains(c.Id))
            .Select(c => new { c.Id, c.Nombre, c.Apellido, c.Telefono, Anulada = c.AnuladaEn != null })
            .ToListAsync(ct);
        return clientes.ToDictionary(
            c => c.Id,
            c => new ClienteDeCelular(c.Id, $"{c.Nombre} {c.Apellido}".Trim(), c.Telefono, c.Anulada));
    }

    public void AgregarReserva(ReservaDeCelular reserva) => db.ReservasCelular.Add(reserva);

    public void AgregarVenta(VentaDeCelular venta) => db.VentasCelular.Add(venta);

    public Task<ReservaDeCelular?> ObtenerReservaActivaAsync(Guid celularId, CancellationToken ct) =>
        db.ReservasCelular.FirstOrDefaultAsync(r => r.CelularId == celularId && r.Estado == EstadosDeReserva.Activa, ct);

    public Task<ReservaDeCelular?> ObtenerReservaAsync(Guid reservaId, CancellationToken ct) =>
        db.ReservasCelular.FirstOrDefaultAsync(r => r.Id == reservaId, ct);

    public async Task<IReadOnlyList<ReservaDeCelular>> ListarUltimasReservasAsync(Guid celularId, int maximo, CancellationToken ct) =>
        await db.ReservasCelular
            .Where(r => r.CelularId == celularId)
            .OrderByDescending(r => r.CreadaEn).ThenByDescending(r => r.Id)
            .Take(maximo)
            .ToListAsync(ct);

    public async Task<IReadOnlySet<Guid>> ObtenerConVentaCaidaAsync(IEnumerable<Guid> celularIds, CancellationToken ct)
    {
        var ids = celularIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var caidos = await ConVentaCaida(db.CelularesEnVenta.Where(c => ids.Contains(c.Id)))
            .Select(c => c.Id)
            .ToListAsync(ct);
        return caidos.ToHashSet();
    }

    public async Task<IReadOnlyDictionary<Guid, string>> ObtenerNumerosDePedidoAsync(
        IEnumerable<Guid> pedidoIds, CancellationToken ct)
    {
        var ids = pedidoIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await db.PedidosTienda
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Numero })
            .ToDictionaryAsync(p => p.Id, p => p.Numero, ct);
    }

    public Task<VentaDeCelular?> ObtenerVentaAsync(Guid celularId, CancellationToken ct) =>
        db.VentasCelular.FirstOrDefaultAsync(v => v.CelularId == celularId && v.AnuladaEn == null, ct);

    public Task<IReadOnlySet<Guid>> ObtenerRecompradosAsync(IReadOnlyCollection<Guid> celularIds, CancellationToken ct) =>
        RecompradosAsync(db, celularIds, ct);

    /// <summary>La única regla de "volvió al local", para todo lo que anula la venta de un celular.</summary>
    internal static async Task<IReadOnlySet<Guid>> RecompradosAsync(
        PuntoIosDbContext db, IReadOnlyCollection<Guid> celularIds, CancellationToken ct) =>
        (await db.CelularesEnVenta
            .Where(c => celularIds.Contains(c.Id) && db.CelularesEnVenta.Any(otro => otro.Id != c.Id
                && otro.Imei == c.Imei
                && otro.Estado != EstadosDeCelular.Archivado
                && (otro.Estado != EstadosDeCelular.Vendido || otro.CreadoEn > c.CreadoEn)))
            .Select(c => c.Id)
            .ToListAsync(ct)).ToHashSet();

    public async Task<PagedResult<ReservaConCelular>> ListarReservasAsync(string filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.ReservasCelular.AsNoTracking()
            .Join(db.CelularesEnVenta.AsNoTracking(), r => r.CelularId, c => c.Id, (r, c) => new { Reserva = r, Celular = c });

        consulta = filtro switch
        {
            FiltrosDeReservas.Activas => consulta.Where(x => x.Reserva.Estado == EstadosDeReserva.Activa),
            FiltrosDeReservas.PorDecidir => consulta.Where(x => x.Reserva.DestinoSena == DestinosDeSena.PorDecidir),
            _ => consulta,
        };

        var ordenada = filtro switch
        {
            FiltrosDeReservas.Activas => consulta.OrderBy(x => x.Reserva.VenceEn).ThenBy(x => x.Reserva.Id),
            FiltrosDeReservas.PorDecidir => consulta
                .OrderByDescending(x => x.Reserva.CanceladaEn ?? x.Reserva.VencidaEn)
                .ThenByDescending(x => x.Reserva.Id),
            _ => consulta.OrderByDescending(x => x.Reserva.CreadaEn).ThenByDescending(x => x.Reserva.Id),
        };

        var total = await consulta.CountAsync(ct);
        var items = await ordenada.Skip(pagina.Skip).Take(pagina.PageSize).ToListAsync(ct);
        return new PagedResult<ReservaConCelular>(
            items.Select(x => new ReservaConCelular(x.Reserva, x.Celular)).ToList(), pagina.Page, pagina.PageSize, total);
    }

    public async Task<PagedResult<VentaConCelular>> ListarVentasAsync(
        DateTimeOffset? desde, DateTimeOffset? hasta, PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.VentasCelular.AsNoTracking()
            .Where(v => v.AnuladaEn == null)
            .Join(db.CelularesEnVenta.AsNoTracking(), v => v.CelularId, c => c.Id, (v, c) => new { Venta = v, Celular = c });
        if (desde is { } inicio)
        {
            consulta = consulta.Where(x => x.Venta.VendidaEn >= inicio);
        }

        if (hasta is { } fin)
        {
            consulta = consulta.Where(x => x.Venta.VendidaEn < fin);
        }

        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(x => x.Venta.VendidaEn).ThenByDescending(x => x.Venta.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<VentaConCelular>(
            items.Select(x => new VentaConCelular(x.Venta, x.Celular)).ToList(), pagina.Page, pagina.PageSize, total);
    }

    public async Task<IReadOnlyList<ReservaPorVencer>> ListarReservasVencidasAsync(
        DateTimeOffset ahora, int maximo, CancellationToken ct) =>
        await db.ReservasCelular.AsNoTracking()
            .Where(r => r.Estado == EstadosDeReserva.Activa && r.VenceEn < ahora)
            .OrderBy(r => r.VenceEn).ThenBy(r => r.Id)
            .Take(maximo)
            .Select(r => new ReservaPorVencer(r.Id, r.CelularId))
            .ToListAsync(ct);

    public Task BloquearReservaAsync(Guid reservaId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM reservas_celular WHERE id = {reservaId} FOR UPDATE", ct);

    public async Task GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: CelularEnVentaConfiguration.IndiceImei,
        })
        {
            throw new ConflictoDeImeiException();
        }
    }

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
