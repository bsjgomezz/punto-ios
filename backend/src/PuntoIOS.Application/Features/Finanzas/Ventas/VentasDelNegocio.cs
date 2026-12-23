using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Ventas;

/// <summary>
/// Canales de la sección Ventas: <c>locales</c> (mostrador y celulares vendidos a mano), <c>web</c> (pedidos de la tienda
/// entregados) y <c>todas</c>. Las reparaciones quedan afuera.
/// </summary>
public static class CanalesDeVenta
{
    public const string Todas = "todas";
    public const string Locales = "locales";
    public const string Web = "web";

    public static readonly IReadOnlyList<string> Todos = [Todas, Locales, Web];

    private static readonly IReadOnlyList<string> FuentesLocales =
        [OrigenesDeMovimientoDeDinero.Mostrador, OrigenesDeMovimientoDeDinero.VentaCelular];

    private static readonly IReadOnlyList<string> FuentesWeb = [OrigenesDeMovimientoDeDinero.PedidoWeb];

    /// <summary>Códigos de origen (los del resumen financiero) que entran en el canal.</summary>
    public static IReadOnlyList<string> FuentesDe(string canal) => canal switch
    {
        Todas => [.. FuentesLocales, .. FuentesWeb],
        Locales => FuentesLocales,
        Web => FuentesWeb,
        _ => throw new ArgumentException($"Canal de venta desconocido: {canal}.", nameof(canal)),
    };

    /// <summary><c>locales</c> o <c>web</c> según la fuente de una venta.</summary>
    public static string DeLaFuente(string fuente) => FuentesWeb.Contains(fuente) ? Web : Locales;

    /// <summary>El canal pedido (sin canal = <c>todas</c>) o 400 <c>canal_invalido</c>.</summary>
    public static Resultado<string> Leer(string? canal)
    {
        var limpio = string.IsNullOrWhiteSpace(canal) ? Todas : canal.Trim();
        return Todos.Contains(limpio)
            ? Resultado<string>.Ok(limpio)
            : Resultado<string>.Falla(TipoError.Validacion, "canal_invalido", "El canal tiene que ser todas, locales o web.");
    }
}

/// <summary>Qué se vendió, en una línea: "iPhone 13 128 GB Azul, Funda de silicona × 2".</summary>
public static class DescripcionDeVenta
{
    /// <summary>Los celulares primero; después los productos, con la cantidad solo si es más de una.</summary>
    public static string De(IEnumerable<string> celulares, IEnumerable<(string Nombre, int Cantidad)> productos) =>
        string.Join(", ", celulares.Concat(productos.Select(p => p.Cantidad > 1 ? $"{p.Nombre} × {p.Cantidad}" : p.Nombre)));
}

/// <summary>
/// <c>Cantidad</c>: ventas con algún renglón sin costo cargado. <c>Monto</c>: lo que queda aparte por esos renglones
/// (<see cref="CuentaDeVenta"/>); suma a lo vendido, no al costo ni a la ganancia.
/// </summary>
public sealed record VentasSinCostoDto(int Cantidad, decimal Monto);

/// <summary>
/// Un día de la serie (día de Argentina). <c>Cantidad</c>: todas las ventas del día; <c>SinCosto</c>: cuántas de ellas
/// tienen algún renglón sin costo.
/// </summary>
public sealed record DiaDeVentasDto(
    DateOnly Fecha, decimal VendidoLocales, decimal VendidoWeb, decimal Ganancia, int Cantidad, int SinCosto);

/// <summary>
/// Totales del período y del canal (<c>GET /finanzas/ventas</c>). <c>Costo</c> y <c>Ganancia</c> son los de los
/// renglones con costo: siempre <c>Vendido − SinCosto.Monto − Costo = Ganancia</c>. La serie trae todos los días del rango.
/// </summary>
public sealed record VentasDelPeriodoDto(
    DateOnly Desde,
    DateOnly Hasta,
    string Canal,
    decimal Vendido,
    decimal Costo,
    decimal Ganancia,
    int Cantidad,
    VentasSinCostoDto SinCosto,
    IReadOnlyList<DiaDeVentasDto> SerieDiaria);

/// <summary>
/// Una venta del día. <c>Id</c>: el de la venta de mostrador, la venta de celular o el pedido, según <c>Fuente</c>
/// (<c>mostrador</c>, <c>venta_celular</c>, <c>pedido_web</c>); <c>Canal</c>: <c>locales</c> o <c>web</c>; <c>CelularId</c>:
/// solo en <c>venta_celular</c>. Con <c>CostoFaltante</c> (a algún renglón le falta el costo), <c>MontoSinCosto</c> es lo que
/// queda aparte y <c>Costo</c> y <c>Ganancia</c> son los del resto, que es lo que suma al acumulado; si no se conoce el costo
/// de ninguno, los dos son null y la venta no lo mueve (<c>GananciaDespues</c> = <c>GananciaAntes</c>).
/// <c>CelularesSinCosto</c>: los celulares de la venta a los que les falta el costo (vacío si no hay). Nunca lleva IMEI, número de serie ni datos del cliente.
/// </summary>
public sealed record VentaDelDiaDto(
    Guid Id,
    string Fuente,
    string Canal,
    string? Numero,
    string Descripcion,
    DateTimeOffset Fecha,
    decimal Monto,
    decimal? Costo,
    decimal? Ganancia,
    bool CostoFaltante,
    decimal MontoSinCosto,
    decimal GananciaAntes,
    decimal GananciaDespues,
    Guid? CelularId,
    IReadOnlyList<CelularSinCosto> CelularesSinCosto);

/// <summary>
/// Las ventas de un día y un canal en orden de hora, con lo ganado antes y después de cada una dentro de ese canal
/// (<c>GET /finanzas/ventas/dia</c>).
/// </summary>
public sealed record VentasDelDiaDto(
    DateOnly Fecha, string Canal, decimal Vendido, decimal Ganancia, IReadOnlyList<VentaDelDiaDto> Ventas);

/// <summary>
/// Cálculo puro de la sección Ventas sobre las mismas ventas que lee el resumen financiero (ADR-0002). Las anuladas no
/// cuentan en nada. El costo, la ganancia y lo que queda aparte de cada una salen de <see cref="CuentaDeVenta"/>, igual que en
/// el resumen: las dos cuentas coinciden.
/// </summary>
public static class CalculadoraDeVentas
{
    public static VentasDelPeriodoDto DelPeriodo(DateOnly desde, DateOnly hasta, string canal, IEnumerable<VentaDelPeriodo> ventas)
    {
        var porDia = DelCanal(canal, ventas).ToLookup(v => RangoDelReporte.DiaDe(v.Fecha));
        var vendido = 0m;
        var costo = 0m;
        var ganancia = 0m;
        var cantidad = 0;
        var sinCosto = 0;
        var montoSinCosto = 0m;
        var serie = new List<DiaDeVentasDto>(hasta.DayNumber - desde.DayNumber + 1);
        for (var numero = desde.DayNumber; numero <= hasta.DayNumber; numero++)
        {
            var fecha = DateOnly.FromDayNumber(numero);
            var dia = new DiaDeVentasDto(fecha, 0m, 0m, 0m, 0, 0);
            foreach (var venta in porDia[fecha])
            {
                dia = CanalesDeVenta.DeLaFuente(venta.Fuente) == CanalesDeVenta.Web
                    ? dia with { VendidoWeb = dia.VendidoWeb + venta.Monto, Cantidad = dia.Cantidad + 1 }
                    : dia with { VendidoLocales = dia.VendidoLocales + venta.Monto, Cantidad = dia.Cantidad + 1 };
                var cuenta = CuentaDeVenta.De(venta);
                costo += cuenta.Costo;
                montoSinCosto += cuenta.SinCosto;
                dia = dia with
                {
                    Ganancia = dia.Ganancia + cuenta.Ganancia,
                    SinCosto = dia.SinCosto + (cuenta.RenglonesSinCosto > 0 ? 1 : 0),
                };
            }

            vendido += dia.VendidoLocales + dia.VendidoWeb;
            ganancia += dia.Ganancia;
            cantidad += dia.Cantidad;
            sinCosto += dia.SinCosto;
            serie.Add(dia);
        }

        return new VentasDelPeriodoDto(
            desde, hasta, canal, vendido, costo, ganancia, cantidad, new VentasSinCostoDto(sinCosto, montoSinCosto), serie);
    }

    /// <summary>Las ventas tienen que traer su <see cref="VentaDelPeriodo.Detalle"/>.</summary>
    public static VentasDelDiaDto DelDia(DateOnly fecha, string canal, IEnumerable<VentaDelPeriodo> ventas)
    {
        var acumulado = 0m;
        var lista = new List<VentaDelDiaDto>();
        var enOrden = DelCanal(canal, ventas)
            .Select(v => (Venta: v, Detalle: v.Detalle ?? throw new ArgumentException("Falta el detalle de la venta.", nameof(ventas))))
            .OrderBy(x => x.Venta.Fecha)
            .ThenBy(x => x.Venta.Fuente, StringComparer.Ordinal)
            .ThenBy(x => x.Detalle.Id);
        foreach (var (venta, detalle) in enOrden)
        {
            var cuenta = CuentaDeVenta.De(venta);
            var antes = acumulado;
            acumulado += cuenta.Ganancia;
            lista.Add(new VentaDelDiaDto(
                detalle.Id,
                venta.Fuente,
                CanalesDeVenta.DeLaFuente(venta.Fuente),
                detalle.Numero,
                detalle.Descripcion,
                venta.Fecha,
                venta.Monto,
                cuenta.SeConoceAlgo ? cuenta.Costo : null,
                cuenta.SeConoceAlgo ? cuenta.Ganancia : null,
                cuenta.RenglonesSinCosto > 0,
                cuenta.SinCosto,
                antes,
                acumulado,
                detalle.CelularId,
                detalle.CelularesSinCosto));
        }

        return new VentasDelDiaDto(fecha, canal, lista.Sum(v => v.Monto), acumulado, lista);
    }

    private static IEnumerable<VentaDelPeriodo> DelCanal(string canal, IEnumerable<VentaDelPeriodo> ventas)
    {
        var fuentes = CanalesDeVenta.FuentesDe(canal);
        return ventas.Where(v => !v.Anulada && fuentes.Contains(v.Fuente));
    }
}

/// <param name="Desde">Primer día (Argentina), obligatorio.</param>
/// <param name="Hasta">Último día (Argentina), obligatorio; a lo sumo 366 días en total.</param>
/// <param name="Canal"><c>todas</c> (por defecto), <c>locales</c> o <c>web</c>.</param>
public sealed record ObtenerVentasDelPeriodoQuery(DateOnly? Desde, DateOnly? Hasta, string? Canal);

/// <summary>
/// Totales y serie por día de lo vendido (<c>GET /finanzas/ventas</c>, <c>finanzas.ver</c>). 400 <c>canal_invalido</c> o los
/// del rango del resumen (<see cref="RangoDelReporte"/>).
/// </summary>
public sealed class ObtenerVentasDelPeriodoHandler(IResumenFinancieroRepositorio resumen)
{
    public async Task<Resultado<VentasDelPeriodoDto>> HandleAsync(ObtenerVentasDelPeriodoQuery consulta, CancellationToken ct)
    {
        var canal = CanalesDeVenta.Leer(consulta.Canal);
        if ((canal.Error ?? RangoDelReporte.Validar(consulta.Desde, consulta.Hasta)) is { } error)
        {
            return Resultado<VentasDelPeriodoDto>.Falla(error);
        }

        var desde = consulta.Desde!.Value;
        var hasta = consulta.Hasta!.Value;
        var (inicio, fin) = RangoDelReporte.Instantes(desde, hasta);
        var ventas = await resumen.ObtenerVentasAsync(inicio, fin, CanalesDeVenta.FuentesDe(canal.Valor!), conDetalle: false, ct);
        return Resultado<VentasDelPeriodoDto>.Ok(CalculadoraDeVentas.DelPeriodo(desde, hasta, canal.Valor!, ventas));
    }
}

/// <param name="Fecha">Día de Argentina, obligatorio.</param>
/// <param name="Canal"><c>todas</c> (por defecto), <c>locales</c> o <c>web</c>.</param>
public sealed record ObtenerVentasDelDiaQuery(DateOnly? Fecha, string? Canal);

/// <summary>
/// Las ventas de un día con su acumulado (<c>GET /finanzas/ventas/dia</c>, <c>finanzas.ver</c>). 400 <c>canal_invalido</c>,
/// <c>rango_obligatorio</c> (sin fecha) o <c>rango_invalido</c>.
/// </summary>
public sealed class ObtenerVentasDelDiaHandler(IResumenFinancieroRepositorio resumen)
{
    public async Task<Resultado<VentasDelDiaDto>> HandleAsync(ObtenerVentasDelDiaQuery consulta, CancellationToken ct)
    {
        var canal = CanalesDeVenta.Leer(consulta.Canal);
        var errorDeFecha = consulta.Fecha is null
            ? new Error(TipoError.Validacion, "rango_obligatorio", "Indicá el día.")
            : RangoDelReporte.Validar(consulta.Fecha, consulta.Fecha);
        if ((canal.Error ?? errorDeFecha) is { } error)
        {
            return Resultado<VentasDelDiaDto>.Falla(error);
        }

        var fecha = consulta.Fecha!.Value;
        var (inicio, fin) = RangoDelReporte.Instantes(fecha, fecha);
        var ventas = await resumen.ObtenerVentasAsync(inicio, fin, CanalesDeVenta.FuentesDe(canal.Valor!), conDetalle: true, ct);
        return Resultado<VentasDelDiaDto>.Ok(CalculadoraDeVentas.DelDia(fecha, canal.Valor!, ventas));
    }
}
