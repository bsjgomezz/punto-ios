using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Comentarios.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Comentarios;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Persistence.Configurations;

namespace PuntoIOS.Infrastructure.Persistence;

/// <summary>
/// Comentarios de clientes, del local actual por el filtro global. Qué compra se puede comentar sale siempre de las mismas
/// cuatro consultas (<see cref="Reparaciones"/>, <see cref="Pedidos"/>, <see cref="Ventas"/> y <see cref="Celulares"/>): las
/// usan la lista y la búsqueda de una sola, así no puede entrar por una lo que no entra por la otra.
/// </summary>
internal sealed class ComentarioRepositorio(PuntoIosDbContext db) : IComentarioRepositorio
{
    private IQueryable<ComentarioDeCliente> SinBorrarPorElCliente =>
        db.ComentariosCliente.Where(c => c.BorradoPorElClienteEn == null);

    public async Task<IReadOnlyCollection<Guid>> FichasDeLaPersonaAsync(Guid clienteId, CancellationToken ct)
    {
        // Hacia arriba, hasta la ficha vigente. Un ciclo no puede haber (se reemplaza una vigente por una nueva), pero si lo
        // hubiera el conjunto lo corta.
        var recorridas = new HashSet<Guid>();
        var vigente = clienteId;
        Guid? actual = clienteId;
        while (actual is { } id && recorridas.Add(id))
        {
            vigente = id;
            actual = await db.Clientes.Where(c => c.Id == id).Select(c => c.ReemplazadaPorClienteId).SingleOrDefaultAsync(ct);
        }

        // Hacia abajo, todas las que terminaron en ella. Las ventas a nombre de una ficha reemplazada siguen siendo suyas.
        var fichas = new HashSet<Guid> { vigente };
        var nivel = new List<Guid> { vigente };
        while (nivel.Count > 0)
        {
            var reemplazadas = await db.Clientes
                .Where(c => c.ReemplazadaPorClienteId != null && nivel.Contains(c.ReemplazadaPorClienteId.Value))
                .Select(c => c.Id)
                .ToListAsync(ct);
            nivel = reemplazadas.Where(fichas.Add).ToList();
        }

        return fichas;
    }

    public async Task<IReadOnlyList<CompraComentada>> ListarParaComentarAsync(DuenoDeCompras dueno, int maximo, CancellationToken ct)
    {
        var comentadas = SinBorrarPorElCliente;
        var compras = await ReparacionesAsync(
            Reparaciones(dueno)
                .Where(o => !comentadas.Any(c => c.Tipo == TiposDeCompra.Reparacion && c.ReferenciaId == o.Id))
                .OrderByDescending(o => o.EntregadoEn ?? o.CreadoEn).ThenByDescending(o => o.Id)
                .Take(maximo),
            ct);

        compras.AddRange((await Pedidos(dueno).AsNoTracking()
                .Where(p => !comentadas.Any(c => c.Tipo == TiposDeCompra.Pedido && c.ReferenciaId == p.Id))
                .OrderByDescending(p => p.EntregadoEn).ThenByDescending(p => p.Id)
                .Take(maximo)
                .ToListAsync(ct))
            .Select(DePedido));

        compras.AddRange((await Ventas(dueno).AsNoTracking()
                .Where(v => !comentadas.Any(c => c.Tipo == TiposDeCompra.Venta && c.ReferenciaId == v.Id))
                .OrderByDescending(v => v.RegistradaEn).ThenByDescending(v => v.Id)
                .Take(maximo)
                .ToListAsync(ct))
            .Select(DeVenta));

        compras.AddRange(await CelularesAsync(
            Celulares(dueno)
                .Where(v => !comentadas.Any(c => c.Tipo == TiposDeCompra.Celular && c.ReferenciaId == v.Id))
                .OrderByDescending(v => v.VendidaEn).ThenByDescending(v => v.Id)
                .Take(maximo),
            ct));

        return compras.OrderByDescending(c => c.Fecha).ThenByDescending(c => c.Id).ToList();
    }

    public async Task<CompraComentada?> BuscarCompraAsync(DuenoDeCompras dueno, string tipo, Guid id, CancellationToken ct)
    {
        switch (tipo)
        {
            case TiposDeCompra.Reparacion:
                return (await ReparacionesAsync(Reparaciones(dueno).Where(o => o.Id == id), ct)).SingleOrDefault();
            case TiposDeCompra.Pedido:
                return await Pedidos(dueno).AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct) is { } pedido
                    ? DePedido(pedido)
                    : null;
            case TiposDeCompra.Venta:
                return await Ventas(dueno).AsNoTracking().SingleOrDefaultAsync(v => v.Id == id, ct) is { } venta
                    ? DeVenta(venta)
                    : null;
            case TiposDeCompra.Celular:
                return (await CelularesAsync(Celulares(dueno).Where(v => v.Id == id), ct)).SingleOrDefault();
            default:
                return null;
        }
    }

    public async Task<IReadOnlyList<ComentarioDeCliente>> ListarHechosAsync(DuenoDeCompras dueno, CancellationToken ct) =>
        await Hechos(dueno).AsNoTracking().OrderByDescending(c => c.CreadoEn).ThenByDescending(c => c.Id).ToListAsync(ct);

    public Task<ComentarioDeCliente?> ObtenerHechoAsync(DuenoDeCompras dueno, Guid id, CancellationToken ct) =>
        Hechos(dueno).SingleOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> TieneComentarioAsync(string tipo, Guid referenciaId, CancellationToken ct) =>
        SinBorrarPorElCliente.AnyAsync(c => c.Tipo == tipo && c.ReferenciaId == referenciaId, ct);

    public async Task<IReadOnlyList<DateTimeOffset>> FechasDeLaPersonaAsync(
        DuenoDeCompras dueno, DateTimeOffset desde, CancellationToken ct)
    {
        var cuentaId = dueno.CuentaId;
        var fichas = dueno.Fichas.ToList();
        return await db.ComentariosCliente
            .Where(c => c.CreadoEn > desde
                && ((cuentaId != null && c.CuentaClienteId == cuentaId)
                    || (c.ClienteId != null && fichas.Contains(c.ClienteId.Value))))
            .OrderByDescending(c => c.CreadoEn)
            .Select(c => c.CreadoEn)
            .ToListAsync(ct);
    }

    public async Task<PagedResult<ComentarioDeCliente>> ListarPublicosAsync(Guid localId, PageRequest pagina, CancellationToken ct)
    {
        var consulta = Publicados().AsNoTracking().Where(c => c.LocalId == localId);
        var total = await consulta.CountAsync(ct);
        var items = await consulta
            .OrderByDescending(c => c.CreadoEn).ThenByDescending(c => c.Id)
            .Skip(pagina.Skip).Take(pagina.PageSize)
            .ToListAsync(ct);
        return new PagedResult<ComentarioDeCliente>(items, pagina.Page, pagina.PageSize, total);
    }

    public async Task<PagedResult<ComentarioDelPanel>> ListarDelPanelAsync(
        bool quitados, string? buscar, PageRequest pagina, CancellationToken ct)
    {
        var consulta = (quitados ? SinBorrarPorElCliente.Where(c => c.QuitadoEn != null) : Publicados()).AsNoTracking();

        // Cada palabra tiene que aparecer en el nombre, el texto o la compra (ya normalizados).
        foreach (var palabra in (buscar ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var patron = $"%{EscaparLike(Producto.NormalizarParaBusqueda(palabra))}%";
            consulta = consulta.Where(c => EF.Functions.Like(c.TextoBusqueda, patron));
        }

        var total = await consulta.CountAsync(ct);
        var ordenada = quitados ? consulta.OrderByDescending(c => c.QuitadoEn) : consulta.OrderByDescending(c => c.CreadoEn);
        var items = await ordenada.ThenByDescending(c => c.Id).Skip(pagina.Skip).Take(pagina.PageSize).ToListAsync(ct);
        return new PagedResult<ComentarioDelPanel>(await ConCelularAsync(items, ct), pagina.Page, pagina.PageSize, total);
    }

    public async Task<ComentarioDelPanel?> ObtenerDelPanelAsync(Guid id, CancellationToken ct) =>
        await SinBorrarPorElCliente.SingleOrDefaultAsync(c => c.Id == id, ct) is { } comentario
            ? (await ConCelularAsync([comentario], ct)).Single()
            : null;

    /// <summary>Estrategia de ejecución, seguimiento limpio, transacción explícita y <c>SELECT … FOR UPDATE</c>.</summary>
    public Task<T> EjecutarConComentarioBloqueadoAsync<T>(Guid id, Func<CancellationToken, Task<T>> operacion, CancellationToken ct)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        return estrategia.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlAsync($"SELECT id FROM comentarios_cliente WHERE id = {id} FOR UPDATE", ct);
            var resultado = await operacion(ct);
            await transaccion.CommitAsync(ct);
            return resultado;
        });
    }

    public void Agregar(ComentarioDeCliente comentario) => db.ComentariosCliente.Add(comentario);

    public async Task GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ComentarioDeClienteConfiguration.IndiceUnoPorCompra,
        })
        {
            throw new ConflictoDeComentarioException();
        }
    }

    private IQueryable<OrdenReparacion> Reparaciones(DuenoDeCompras dueno)
    {
        var fichas = dueno.Fichas.ToList();
        return db.OrdenesReparacion
            .Where(o => fichas.Contains(o.ClienteId) && o.Estado == EstadosDeReparacion.Entregado);
    }

    private IQueryable<PedidoDeTienda> Pedidos(DuenoDeCompras dueno)
    {
        var cuentaId = dueno.SoloReparaciones ? null : dueno.CuentaId;
        return db.PedidosTienda
            .Where(p => cuentaId != null && p.CuentaClienteId == cuentaId && p.Estado == EstadosDePedido.Entregado);
    }

    private IQueryable<VentaDeMostrador> Ventas(DuenoDeCompras dueno)
    {
        var fichas = dueno.SoloReparaciones ? [] : dueno.Fichas.ToList();
        return db.VentasMostrador
            .Where(v => v.ClienteId != null
                && fichas.Contains(v.ClienteId.Value)
                && v.Estado == EstadosDeVentaDeMostrador.Registrada);
    }

    /// <summary>Solo las ventas sueltas: el celular de un pedido o de una venta de mostrador se comenta con ellos.</summary>
    private IQueryable<VentaDeCelular> Celulares(DuenoDeCompras dueno)
    {
        var fichas = dueno.SoloReparaciones ? [] : dueno.Fichas.ToList();
        return db.VentasCelular
            .Where(v => v.ClienteId != null
                && fichas.Contains(v.ClienteId.Value)
                && v.AnuladaEn == null
                && v.PedidoId == null
                && v.VentaMostradorId == null);
    }

    /// <summary>
    /// Ninguna de las consultas que usa lleva <c>AsNoTracking</c>: en una subconsulta se lo pasaría a toda, y lo que se cambie
    /// en el comentario no se guardaría.
    /// </summary>
    private IQueryable<ComentarioDeCliente> Hechos(DuenoDeCompras dueno)
    {
        var cuentaId = dueno.CuentaId;
        var reparaciones = Reparaciones(dueno);
        var ventas = Ventas(dueno);
        var celulares = Celulares(dueno);
        return SinBorrarPorElCliente.Where(c =>
            (cuentaId != null && c.CuentaClienteId == cuentaId)
            || (c.Tipo == TiposDeCompra.Reparacion && reparaciones.Any(o => o.Id == c.ReferenciaId))
            || (c.Tipo == TiposDeCompra.Venta && ventas.Any(v => v.Id == c.ReferenciaId))
            || (c.Tipo == TiposDeCompra.Celular && celulares.Any(v => v.Id == c.ReferenciaId)));
    }

    /// <summary>
    /// Los que se ven en la web: sin borrar, sin quitar y con su compra todavía entregada y sin anular. Es la única regla de
    /// "publicado", para la página de inicio y para el panel.
    /// </summary>
    private IQueryable<ComentarioDeCliente> Publicados() =>
        SinBorrarPorElCliente.Where(c => c.QuitadoEn == null
            && ((c.Tipo == TiposDeCompra.Reparacion
                    && db.OrdenesReparacion.Any(o => o.Id == c.ReferenciaId && o.Estado == EstadosDeReparacion.Entregado))
                || (c.Tipo == TiposDeCompra.Pedido
                    && db.PedidosTienda.Any(p => p.Id == c.ReferenciaId && p.Estado == EstadosDePedido.Entregado))
                || (c.Tipo == TiposDeCompra.Venta
                    && db.VentasMostrador.Any(v => v.Id == c.ReferenciaId && v.Estado == EstadosDeVentaDeMostrador.Registrada))
                || (c.Tipo == TiposDeCompra.Celular
                    && db.VentasCelular.Any(v => v.Id == c.ReferenciaId && v.AnuladaEn == null))));

    /// <summary>De la orden y su equipo solo salen el número, la marca y el modelo.</summary>
    private async Task<List<CompraComentada>> ReparacionesAsync(IQueryable<OrdenReparacion> consulta, CancellationToken ct)
    {
        var filas = await consulta
            .Join(
                db.Dispositivos,
                o => o.DispositivoId,
                d => d.Id,
                (o, d) => new { o.Id, o.Numero, Fecha = o.EntregadoEn ?? o.CreadoEn, d.Marca, d.Modelo })
            .ToListAsync(ct);
        return filas
            .Select(f =>
            {
                var equipo = CelularEnVenta.NombreDelModelo(f.Marca, f.Modelo);
                return new CompraComentada(
                    TiposDeCompra.Reparacion,
                    f.Id,
                    f.Numero.ToString(CultureInfo.InvariantCulture),
                    $"Reparación · {equipo}",
                    equipo,
                    f.Fecha);
            })
            .ToList();
    }

    private async Task<List<CompraComentada>> CelularesAsync(IQueryable<VentaDeCelular> consulta, CancellationToken ct)
    {
        var filas = await consulta
            .Join(
                db.CelularesEnVenta,
                v => v.CelularId,
                c => c.Id,
                (v, c) => new { v.Id, v.VendidaEn, c.Marca, c.Modelo, c.Almacenamiento, c.Color })
            .ToListAsync(ct);
        return filas
            .Select(f => new CompraComentada(
                TiposDeCompra.Celular,
                f.Id,
                null,
                CelularEnVenta.NombreComercialDe(f.Marca, f.Modelo, f.Almacenamiento, f.Color),
                null,
                f.VendidaEn))
            .ToList();
    }

    private static CompraComentada DePedido(PedidoDeTienda pedido) =>
        new(TiposDeCompra.Pedido, pedido.Id, pedido.Numero, $"Pedido {pedido.Numero}", null, pedido.EntregadoEn ?? pedido.CreadoEn);

    private static CompraComentada DeVenta(VentaDeMostrador venta)
    {
        var primero = venta.Items[0].NombreCompleto;
        var titulo = venta.Items.Count == 1 ? primero : $"{primero} y {venta.Items.Count - 1} más";
        return new(TiposDeCompra.Venta, venta.Id, venta.Numero, titulo, null, venta.RegistradaEn);
    }

    private async Task<IReadOnlyList<ComentarioDelPanel>> ConCelularAsync(
        IReadOnlyList<ComentarioDeCliente> comentarios, CancellationToken ct)
    {
        var ventas = comentarios.Where(c => c.Tipo == TiposDeCompra.Celular).Select(c => c.ReferenciaId).ToList();
        var celulares = ventas.Count == 0
            ? new Dictionary<Guid, Guid>()
            : await db.VentasCelular.Where(v => ventas.Contains(v.Id)).ToDictionaryAsync(v => v.Id, v => v.CelularId, ct);
        return comentarios
            .Select(c => new ComentarioDelPanel(c, celulares.TryGetValue(c.ReferenciaId, out var celularId) ? celularId : null))
            .ToList();
    }

    private static string EscaparLike(string valor) =>
        valor.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
