using Microsoft.EntityFrameworkCore;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Control.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Consultas de solo lectura para Control del taller (S30c). Todas pasan por el filtro global por local.
/// </summary>
internal sealed class ControlRepositorio(PuntoIosDbContext db) : IControlRepositorio
{
    public async Task<IReadOnlyList<OrdenActivaControl>> ListarOrdenesActivasAsync(CancellationToken ct) =>
        await db.OrdenesReparacion.AsNoTracking()
            .Where(o => o.Estado != EstadosDeReparacion.Entregado && o.Estado != EstadosDeReparacion.Cancelado)
            .Select(o => new OrdenActivaControl(o.TecnicoUsuarioId, o.Estado, o.FechaEstimadaEntrega))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ReparacionCompletadaControl>> ListarReparacionesCompletadasAsync(
        DateTimeOffset desde, CancellationToken ct)
    {
        // Listo = última transición a listo_para_retirar desde la ventana (historial de estados).
        var candidatos = await db.Auditoria.AsNoTracking()
            .Where(a => a.Entidad == EntidadesAuditadas.Reparacion
                && a.Accion == AccionesAuditadas.EstadoCambiado
                && a.Fecha >= desde)
            .ToListAsync(ct);

        var listoPorOrden = new Dictionary<Guid, DateTimeOffset>();
        foreach (var a in candidatos)
        {
            if (a.Cambios.Any(c => c.Campo == "estado" && c.Nuevo == EstadosDeReparacion.ListoParaRetirar))
            {
                if (!listoPorOrden.TryGetValue(a.EntidadId, out var prev) || a.Fecha > prev)
                {
                    listoPorOrden[a.EntidadId] = a.Fecha;
                }
            }
        }

        if (listoPorOrden.Count == 0)
        {
            return [];
        }

        var ordenIds = listoPorOrden.Keys.ToList();

        // Recibido = primera transición a recibido (historial); si no hay (nació como recibida), se usa CreadoEn.
        var historial = await db.Auditoria.AsNoTracking()
            .Where(a => a.Entidad == EntidadesAuditadas.Reparacion
                && a.Accion == AccionesAuditadas.EstadoCambiado
                && ordenIds.Contains(a.EntidadId))
            .ToListAsync(ct);

        var recibidoPorOrden = new Dictionary<Guid, DateTimeOffset>();
        foreach (var a in historial)
        {
            if (a.Cambios.Any(c => c.Campo == "estado" && c.Nuevo == EstadosDeReparacion.Recibido))
            {
                if (!recibidoPorOrden.TryGetValue(a.EntidadId, out var prev) || a.Fecha < prev)
                {
                    recibidoPorOrden[a.EntidadId] = a.Fecha;
                }
            }
        }

        var ordenes = await db.OrdenesReparacion.AsNoTracking()
            .Where(o => ordenIds.Contains(o.Id))
            .Select(o => new { o.Id, o.TecnicoUsuarioId, o.CreadoEn })
            .ToListAsync(ct);
        var ordenPorId = ordenes.ToDictionary(o => o.Id);

        var resultado = new List<ReparacionCompletadaControl>(listoPorOrden.Count);
        foreach (var (ordenId, listoEn) in listoPorOrden)
        {
            if (!ordenPorId.TryGetValue(ordenId, out var orden))
            {
                continue;
            }

            var recibidoEn = recibidoPorOrden.TryGetValue(ordenId, out var r) ? r : orden.CreadoEn;
            resultado.Add(new ReparacionCompletadaControl(orden.TecnicoUsuarioId, recibidoEn, listoEn));
        }

        return resultado;
    }

    public async Task<PagedResult<ConsumoRepuestoFila>> ListarConsumosAsync(
        FiltroConsumosControl filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta = db.MovimientosStock.AsNoTracking()
            .Where(m => m.Tipo == TiposDeMovimientoDeStock.ConsumoReparacion);

        if (filtro.Desde is { } desde)
        {
            consulta = consulta.Where(m => m.Fecha >= desde);
        }

        if (filtro.Hasta is { } hasta)
        {
            consulta = consulta.Where(m => m.Fecha < hasta);
        }

        if (filtro.TecnicoUsuarioId is { } tecnicoId)
        {
            var numerosDelTecnico = await db.OrdenesReparacion.AsNoTracking()
                .Where(o => o.TecnicoUsuarioId == tecnicoId)
                .Select(o => o.Numero)
                .ToListAsync(ct);
            if (numerosDelTecnico.Count == 0)
            {
                return new PagedResult<ConsumoRepuestoFila>([], pagina.Page, pagina.PageSize, 0);
            }

            var motivos = numerosDelTecnico.Select(n => $"Orden {n}").ToList();
            consulta = consulta.Where(m => m.Motivo != null && motivos.Contains(m.Motivo));
        }

        var baseQ =
            from m in consulta
            join v in db.VariantesProducto.AsNoTracking() on m.VarianteId equals v.Id
            join p in db.Productos.AsNoTracking() on m.ProductoId equals p.Id
            select new { m, v, p };

        var total = await baseQ.CountAsync(ct);
        var filas = await baseQ
            .OrderByDescending(x => x.m.Fecha).ThenByDescending(x => x.m.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);

        var numeros = filas
            .Select(x => ExtraerNumeroOrden(x.m.Motivo))
            .Where(n => n.HasValue)
            .Select(n => n!.Value)
            .Distinct()
            .ToList();

        var ordenes = numeros.Count == 0
            ? new Dictionary<long, (Guid Id, Guid? TecnicoUsuarioId)>()
            : await db.OrdenesReparacion.AsNoTracking()
                .Where(o => numeros.Contains(o.Numero))
                .Select(o => new { o.Id, o.Numero, o.TecnicoUsuarioId })
                .ToDictionaryAsync(o => o.Numero, o => (o.Id, o.TecnicoUsuarioId), ct);

        var items = filas.Select(x =>
        {
            var numero = ExtraerNumeroOrden(x.m.Motivo);
            Guid? tecnicoUsuarioId = null;
            Guid ordenId = Guid.Empty;
            long numeroOrden = 0;
            if (numero.HasValue && ordenes.TryGetValue(numero.Value, out var orden))
            {
                tecnicoUsuarioId = orden.TecnicoUsuarioId;
                ordenId = orden.Id;
                numeroOrden = numero.Value;
            }
            else if (numero.HasValue)
            {
                numeroOrden = numero.Value;
            }

            return new ConsumoRepuestoFila(
                x.m.Id,
                x.m.Fecha,
                tecnicoUsuarioId,
                ordenId,
                numeroOrden,
                x.p.Id,
                x.p.Nombre,
                x.v.Id,
                x.v.Nombre,
                x.v.Sku,
                x.m.Cantidad,
                x.m.CostoUnitario);
        }).ToList();

        return new PagedResult<ConsumoRepuestoFila>(items, pagina.Page, pagina.PageSize, total);
    }

    public async Task<PagedResult<MovimientoStockFila>> ListarMovimientosAsync(
        FiltroMovimientosControl filtro, PageRequest pagina, CancellationToken ct)
    {
        var consulta =
            from m in db.MovimientosStock.AsNoTracking()
            join v in db.VariantesProducto.AsNoTracking() on m.VarianteId equals v.Id
            join p in db.Productos.AsNoTracking() on m.ProductoId equals p.Id
            select new { m, v, p };

        consulta = consulta.Where(x => x.p.Tipo == TiposDeAccesorio.Repuesto
            || (filtro.IncluirAccesorios && x.p.Tipo != TiposDeAccesorio.Repuesto));

        if (filtro.Tipo is { } tipo)
        {
            consulta = consulta.Where(x => x.m.Tipo == tipo);
        }

        if (filtro.UsuarioId is { } usuarioId)
        {
            consulta = consulta.Where(x => x.m.UsuarioId == usuarioId);
        }

        if (filtro.Desde is { } desde)
        {
            consulta = consulta.Where(x => x.m.Fecha >= desde);
        }

        if (filtro.Hasta is { } hasta)
        {
            consulta = consulta.Where(x => x.m.Fecha < hasta);
        }

        var total = await consulta.CountAsync(ct);
        var filas = await consulta
            .OrderByDescending(x => x.m.Fecha).ThenByDescending(x => x.m.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .Select(x => new MovimientoStockFila(
                x.m.Id,
                x.m.Fecha,
                x.m.Tipo,
                x.m.Cantidad,
                x.m.StockResultante,
                x.m.Motivo,
                x.m.CostoUnitario,
                x.p.Id,
                x.p.Nombre,
                x.p.Tipo,
                x.v.Id,
                x.v.Nombre,
                x.v.Sku,
                x.m.UsuarioId))
            .ToListAsync(ct);

        return new PagedResult<MovimientoStockFila>(filas, pagina.Page, pagina.PageSize, total);
    }

    private static long? ExtraerNumeroOrden(string? motivo)
    {
        const string prefijo = "Orden ";
        if (motivo is null || !motivo.StartsWith(prefijo, StringComparison.Ordinal))
        {
            return null;
        }

        return long.TryParse(motivo[prefijo.Length..], out var numero) ? numero : null;
    }
}
