using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Canjes.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Canjes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Panel;

/// <summary>Los renglones de "Para hacer hoy".</summary>
public static class CodigosDePendiente
{
    public const string ComprobantesPorRevisar = "comprobantes_por_revisar";
    public const string DevolucionesPorHacer = "devoluciones_por_hacer";
    public const string PedidosPorEntregar = "pedidos_por_entregar";
    public const string CanjesPorCotizar = "canjes_por_cotizar";
    public const string ReparacionesParaEntregar = "reparaciones_para_entregar";
    public const string CelularesParaPublicar = "celulares_para_publicar";
    public const string CelularesSinCosto = "celulares_sin_costo";
    public const string RepuestosPorReponer = "repuestos_por_reponer";
    public const string AccesoriosPorReponer = "accesorios_por_reponer";
    public const string CajaSinCerrar = "caja_sin_cerrar";
}

public sealed record PendienteDto(string Codigo, int Cantidad);

public sealed record PendientesDto(IReadOnlyList<PendienteDto> Pendientes);

/// <summary>
/// "Para hacer hoy" (<c>GET /panel/pendientes</c>): lo que hay para hacer y quien llama puede resolver, en un orden fijo y
/// sin ceros. Cada cantidad es el total de la lista que abre su renglón: se cuenta con el mismo filtro y en el mismo
/// repositorio que la lista, así que los productos con stock bajo se cuentan por producto y no por variante. Una consulta por
/// renglón y solo de los que el usuario puede ver. No lleva datos de clientes, montos ni IMEI.
/// </summary>
public sealed class ObtenerPendientesHandler(
    IPedidoRepositorio pedidos,
    ICanjeRepositorio canjes,
    IOrdenReparacionRepositorio ordenes,
    ICelularRepositorio celulares,
    IProductoRepositorio productos,
    ICajaRepositorio cajas,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<PendientesDto> HandleAsync(CancellationToken ct)
    {
        var permisos = usuarioActual.GetCurrentUser()?.Permisos ?? [];
        var pendientes = new List<PendienteDto>();
        foreach (var renglon in Renglones())
        {
            // De a una: comparten la conexión de la solicitud.
            if (renglon.Permisos.All(permisos.Contains) && await renglon.ContarAsync(ct) is > 0 and var cantidad)
            {
                pendientes.Add(new PendienteDto(renglon.Codigo, cantidad));
            }
        }

        return new PendientesDto(pendientes);
    }

    private sealed record Renglon(string Codigo, string[] Permisos, Func<CancellationToken, Task<int>> ContarAsync);

    /// <summary>En el orden en que se muestran. El filtro de cada uno es el que arma su lista con los parámetros de su enlace.</summary>
    private Renglon[] Renglones() =>
    [
        new(CodigosDePendiente.ComprobantesPorRevisar, [Permisos.PedidosGestionar],
            ct => pedidos.ContarAsync(new FiltroDePedidos(null, null, [EstadosDePago.Informado]), ct)),
        new(CodigosDePendiente.DevolucionesPorHacer, [Permisos.PedidosGestionar],
            ct => pedidos.ContarAsync(new FiltroDePedidos(null, null, [EstadosDePago.ADevolver]), ct)),
        new(CodigosDePendiente.PedidosPorEntregar, [Permisos.PedidosGestionar],
            ct => pedidos.ContarAsync(new FiltroDePedidos(null, null, PorEntregar: true), ct)),
        new(CodigosDePendiente.CanjesPorCotizar, [Permisos.CanjesGestionar],
            ct => canjes.ContarAsync(
                new FiltroDeCanjes([EstadosDeCanje.Nueva], false, SolicitudDeCanje.Hoy(reloj.GetUtcNow()), null), ct)),
        new(CodigosDePendiente.ReparacionesParaEntregar, [Permisos.ReparacionesRecepcion],
            ct => ordenes.ContarAsync(new FiltroDeOrdenes(ParaEntregar: true), ct)),
        new(CodigosDePendiente.CelularesParaPublicar, [Permisos.CelularesGestionar],
            ct => celulares.ContarAsync(new FiltroDeCelulares(null, null, FiltrosDePendienteDeCelular.Publicar), ct)),
        new(CodigosDePendiente.CelularesSinCosto, [Permisos.CelularesGestionar, Permisos.CelularesVerCostos],
            ct => celulares.ContarAsync(new FiltroDeCelulares(null, null, FiltrosDePendienteDeCelular.Costo), ct)),
        new(CodigosDePendiente.RepuestosPorReponer, [Permisos.RepuestosGestionar],
            ct => productos.ContarAsync(new FiltroDeProductos(null, TiposDeAccesorio.Repuesto, null, StockBajo: true), ct)),
        new(CodigosDePendiente.AccesoriosPorReponer, [Permisos.AccesoriosStock],
            ct => productos.ContarAsync(new FiltroDeProductos(null, null, null, StockBajo: true, ExcluirRepuestos: true), ct)),
        new(CodigosDePendiente.CajaSinCerrar, [Permisos.CajaOperar], ContarCajaSinCerrarAsync),
    ];

    /// <summary>1 si la caja abierta (hay una sola por local) se abrió un día de Argentina anterior al de hoy.</summary>
    private async Task<int> ContarCajaSinCerrarAsync(CancellationToken ct) =>
        await cajas.ObtenerAbiertaAsync(ct) is { } caja
        && RangoDelReporte.DiaDe(caja.AbiertaEn) < RangoDelReporte.DiaDe(reloj.GetUtcNow()) ? 1 : 0;
}
