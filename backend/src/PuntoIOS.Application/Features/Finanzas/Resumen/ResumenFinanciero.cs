using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas.Resumen;

/// <summary>Montos por fuente de venta (ventas o costo de lo vendido) y su total.</summary>
public sealed record MontosPorFuenteDto(decimal Reparaciones, decimal Celulares, decimal Mostrador, decimal PedidosWeb, decimal Total);

/// <summary>Ventas de mostrador del período que están anuladas: no cuentan como venta ni como costo.</summary>
public sealed record VentasAnuladasDto(int Cantidad, decimal Monto);

/// <summary>
/// Lo vendido sin costo cargado: <c>Cantidad</c> de renglones (líneas de venta, celulares o repuestos consumidos) y el
/// <c>Monto</c> que queda aparte por ellos, que no suma ni resta en la ganancia (<see cref="CuentaDeVenta"/>).
/// </summary>
public sealed record SinCostoDto(int Cantidad, decimal Monto);

public sealed record GastoPorCategoriaDto(string Categoria, decimal Monto);

/// <summary>Gastos operativos del período (origen <c>gasto</c>, sin los anulados), en total y por categoría.</summary>
public sealed record GastosOperativosDto(decimal Total, IReadOnlyList<GastoPorCategoriaDto> PorCategoria);

/// <summary>
/// Plata que entró y salió de la cuenta en el período (todo el libro: cobros, señas, compras, gastos, retiros,
/// transferencias, ajustes y contraasientos) y el saldo actual (todo el historial, sin importar el período).
/// </summary>
public sealed record FlujoDeCuentaDto(Guid CuentaId, string Nombre, string Codigo, decimal Ingresos, decimal Egresos, decimal SaldoActual);

/// <summary>Un día del gráfico (día de Argentina): ventas, gastos operativos y ganancia neta (ventas − sin costo − costo − gastos).</summary>
public sealed record DiaDelResumenDto(DateOnly Fecha, decimal Ventas, decimal Gastos, decimal GananciaNeta);

/// <param name="Codigo"><c>costo_faltante</c>: hay ítems vendidos sin costo registrado.</param>
/// <param name="Fuente">Código de origen: <c>reparacion</c>, <c>venta_celular</c>, <c>mostrador</c> o <c>pedido_web</c>.</param>
/// <param name="Cantidad">Ítems sin costo (líneas de venta, repuestos consumidos o celulares).</param>
public sealed record AdvertenciaDelResumenDto(string Codigo, string Fuente, int Cantidad, string Mensaje);

/// <summary>
/// Resumen financiero del período (S33, <c>GET /finanzas/resumen</c>). Reglas en <c>docs/ADR/0002-reglas-de-ganancia-y-flujo.md</c>.
/// Siempre <c>Ventas.Total − SinCosto.Monto − CostoDeLoVendido.Total = GananciaBruta</c>; <c>SinCostoPorFuente.Total</c> es
/// <c>SinCosto.Monto</c>. <c>PusisteEnEquipos</c>: lo pagado por celulares en venta y sus arreglos, sin lo que se dio vuelta; no
/// resta en la ganancia, que ya lo cuenta como costo al vender. <c>Retiros</c> y <c>PusisteEnEquipos</c> van en null si quien
/// consulta no los puede ver (<see cref="MovimientosOcultos"/>); si hay alguno en el período, <c>HayMovimientosOcultos</c>, y lo
/// que entró y salió de cada cuenta no lo suma (el saldo sí).
/// </summary>
public sealed record ResumenFinancieroDto(
    DateOnly Desde,
    DateOnly Hasta,
    MontosPorFuenteDto Ventas,
    VentasAnuladasDto VentasAnuladas,
    MontosPorFuenteDto CostoDeLoVendido,
    decimal GananciaBruta,
    GastosOperativosDto GastosOperativos,
    decimal GananciaNeta,
    decimal? Retiros,
    decimal AjustesDeCaja,
    IReadOnlyList<FlujoDeCuentaDto> Cuentas,
    IReadOnlyList<DiaDelResumenDto> SerieDiaria,
    IReadOnlyList<AdvertenciaDelResumenDto> Advertencias,
    SinCostoDto SinCosto,
    MontosPorFuenteDto SinCostoPorFuente,
    decimal? PusisteEnEquipos,
    bool HayMovimientosOcultos);

/// <summary>Cuenta con su saldo actual, para el resumen.</summary>
public sealed record CuentaParaResumen(Guid Id, string Nombre, string Codigo, decimal SaldoActual);

/// <summary>
/// Cálculo puro del resumen (S33, ADR-0002). Las <b>ventas</b> salen de los orígenes (reparaciones entregadas, celulares
/// vendidos, mostrador no anulado, pedidos web entregados), nunca del libro de dinero: así la seña (ingreso de dinero,
/// no venta) y las compras de mercadería (egreso, no gasto) no se cuentan como venta ni como gasto. El <b>libro</b> da
/// los gastos operativos (origen <c>gasto</c>, sin anulados), los retiros (aparte, no restan ganancia), los ajustes de
/// caja (aparte) y el flujo por cuenta. Bruta = ventas − lo vendido sin costo cargado − costo de lo vendido (la cuenta de
/// cada venta es <see cref="CuentaDeVenta"/>); neta = bruta − gastos operativos.
/// </summary>
public static class CalculadoraDeResumenFinanciero
{
    public const string CodigoCostoFaltante = "costo_faltante";

    /// <summary>Fuentes de venta en el orden en que se informan.</summary>
    public static readonly IReadOnlyList<string> Fuentes =
    [
        OrigenesDeMovimientoDeDinero.Reparacion,
        OrigenesDeMovimientoDeDinero.VentaCelular,
        OrigenesDeMovimientoDeDinero.Mostrador,
        OrigenesDeMovimientoDeDinero.PedidoWeb,
    ];

    private static readonly IReadOnlyDictionary<string, string> NombresDeFuente = new Dictionary<string, string>
    {
        [OrigenesDeMovimientoDeDinero.Reparacion] = "reparaciones",
        [OrigenesDeMovimientoDeDinero.VentaCelular] = "celulares",
        [OrigenesDeMovimientoDeDinero.Mostrador] = "mostrador",
        [OrigenesDeMovimientoDeDinero.PedidoWeb] = "pedidos web",
    };

    /// <param name="ocultos">Orígenes del libro que no ve quien consulta (<see cref="MovimientosOcultos"/>).</param>
    public static ResumenFinancieroDto Calcular(
        DateOnly desde,
        DateOnly hasta,
        DatosDelResumen datos,
        IReadOnlyList<CuentaParaResumen> cuentas,
        IReadOnlyCollection<string>? ocultos = null)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(cuentas);

        var ventasPorFuente = Fuentes.ToDictionary(f => f, _ => 0m);
        var costoPorFuente = Fuentes.ToDictionary(f => f, _ => 0m);
        var sinCostoPorFuente = Fuentes.ToDictionary(f => f, _ => 0m);
        var renglonesSinCosto = Fuentes.ToDictionary(f => f, _ => 0);
        var ventasPorDia = new Dictionary<DateOnly, decimal>();
        var gananciaPorDia = new Dictionary<DateOnly, decimal>();
        var gastosPorDia = new Dictionary<DateOnly, decimal>();
        var anuladas = 0;
        var montoAnulado = 0m;

        foreach (var venta in datos.Ventas)
        {
            if (!ventasPorFuente.ContainsKey(venta.Fuente))
            {
                throw new ArgumentException($"Fuente de venta desconocida: {venta.Fuente}.", nameof(datos));
            }

            if (venta.Anulada)
            {
                anuladas++;
                montoAnulado += venta.Monto;
                continue;
            }

            var dia = RangoDelReporte.DiaDe(venta.Fecha);
            var cuenta = CuentaDeVenta.De(venta);
            ventasPorFuente[venta.Fuente] += cuenta.Vendido;
            costoPorFuente[venta.Fuente] += cuenta.Costo;
            sinCostoPorFuente[venta.Fuente] += cuenta.SinCosto;
            renglonesSinCosto[venta.Fuente] += cuenta.RenglonesSinCosto;
            Sumar(ventasPorDia, dia, cuenta.Vendido);
            Sumar(gananciaPorDia, dia, cuenta.Ganancia);
        }

        var gastosPorCategoria = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var retiros = 0m;
        var ajustes = 0m;
        var enEquipos = 0m;
        var hayOcultos = false;
        var ingresosPorCuenta = new Dictionary<Guid, decimal>();
        var egresosPorCuenta = new Dictionary<Guid, decimal>();
        foreach (var movimiento in datos.Movimientos)
        {
            if (ocultos?.Contains(movimiento.Origen) == true)
            {
                hayOcultos = true;
                continue;
            }

            var efecto = movimiento.EfectoSobreSaldo;
            Sumar(efecto >= 0 ? ingresosPorCuenta : egresosPorCuenta, movimiento.CuentaId, Math.Abs(efecto));

            var esEgreso = movimiento.Tipo == TiposDeMovimientoDeDinero.Egreso;
            var anulado = datos.EgresosManualesAnulados.Contains(movimiento.OrigenId);
            switch (movimiento.Origen)
            {
                case OrigenesDeMovimientoDeDinero.Gasto when esEgreso && !anulado:
                    Sumar(gastosPorCategoria, movimiento.Categoria, movimiento.Monto);
                    Sumar(gastosPorDia, RangoDelReporte.DiaDe(movimiento.Fecha), movimiento.Monto);
                    break;
                case OrigenesDeMovimientoDeDinero.Retiro when esEgreso && !anulado:
                    retiros += movimiento.Monto;
                    break;
                case OrigenesDeMovimientoDeDinero.CompraCelular or OrigenesDeMovimientoDeDinero.ArregloCelular
                    when esEgreso && !anulado:
                    enEquipos += movimiento.Monto;
                    break;
                case OrigenesDeMovimientoDeDinero.Cierre:
                    ajustes += efecto;
                    break;
            }
        }

        var totalVentas = ventasPorFuente.Values.Sum();
        var totalCosto = costoPorFuente.Values.Sum();
        var totalGastos = gastosPorCategoria.Values.Sum();
        var totalSinCosto = sinCostoPorFuente.Values.Sum();
        var bruta = totalVentas - totalSinCosto - totalCosto;

        var serie = new List<DiaDelResumenDto>(hasta.DayNumber - desde.DayNumber + 1);
        for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
        {
            var ventasDia = ventasPorDia.GetValueOrDefault(dia);
            var gastosDia = gastosPorDia.GetValueOrDefault(dia);
            serie.Add(new DiaDelResumenDto(dia, ventasDia, gastosDia, gananciaPorDia.GetValueOrDefault(dia) - gastosDia));
            if (dia == DateOnly.MaxValue)
            {
                break;
            }
        }

        var advertencias = Fuentes
            .Where(f => renglonesSinCosto[f] > 0)
            .Select(f => new AdvertenciaDelResumenDto(
                CodigoCostoFaltante,
                f,
                renglonesSinCosto[f],
                $"{renglonesSinCosto[f]} {(renglonesSinCosto[f] == 1 ? "ítem" : "ítems")} de {NombresDeFuente[f]} sin costo cargado: " +
                "lo cobrado por eso queda aparte, no suma ni resta en la ganancia."))
            .ToList();

        return new ResumenFinancieroDto(
            desde,
            hasta,
            PorFuente(ventasPorFuente),
            new VentasAnuladasDto(anuladas, montoAnulado),
            PorFuente(costoPorFuente),
            bruta,
            new GastosOperativosDto(
                totalGastos,
                gastosPorCategoria
                    .OrderByDescending(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal)
                    .Select(g => new GastoPorCategoriaDto(g.Key, g.Value))
                    .ToList()),
            bruta - totalGastos,
            ocultos?.Contains(OrigenesDeMovimientoDeDinero.Retiro) == true ? null : retiros,
            ajustes,
            cuentas
                .Select(c => new FlujoDeCuentaDto(
                    c.Id, c.Nombre, c.Codigo, ingresosPorCuenta.GetValueOrDefault(c.Id), egresosPorCuenta.GetValueOrDefault(c.Id), c.SaldoActual))
                .ToList(),
            serie,
            advertencias,
            new SinCostoDto(renglonesSinCosto.Values.Sum(), totalSinCosto),
            PorFuente(sinCostoPorFuente),
            ocultos?.Contains(OrigenesDeMovimientoDeDinero.CompraCelular) == true ? null : enEquipos,
            hayOcultos);
    }

    private static MontosPorFuenteDto PorFuente(IReadOnlyDictionary<string, decimal> montos) => new(
        montos[OrigenesDeMovimientoDeDinero.Reparacion],
        montos[OrigenesDeMovimientoDeDinero.VentaCelular],
        montos[OrigenesDeMovimientoDeDinero.Mostrador],
        montos[OrigenesDeMovimientoDeDinero.PedidoWeb],
        montos.Values.Sum());

    private static void Sumar<TClave>(Dictionary<TClave, decimal> acumulado, TClave clave, decimal monto)
        where TClave : notnull =>
        acumulado[clave] = acumulado.GetValueOrDefault(clave) + monto;
}

/// <param name="Desde">Primer día (Argentina), obligatorio.</param>
/// <param name="Hasta">Último día (Argentina), obligatorio; a lo sumo 366 días en total.</param>
public sealed record ObtenerResumenFinancieroQuery(DateOnly? Desde, DateOnly? Hasta);

/// <summary>
/// Resumen financiero del período (<c>GET /finanzas/resumen</c>, <c>finanzas.ver</c>). 400 <c>rango_obligatorio</c>,
/// <c>rango_invalido</c> o <c>rango_demasiado_largo</c> (<see cref="RangoDelReporte"/>).
/// </summary>
public sealed class ObtenerResumenFinancieroHandler(
    IResumenFinancieroRepositorio resumen, IFinanzasRepositorio finanzas, ICurrentUserAccessor usuarioActual)
{
    public async Task<Resultado<ResumenFinancieroDto>> HandleAsync(ObtenerResumenFinancieroQuery consulta, CancellationToken ct)
    {
        if (RangoDelReporte.Validar(consulta.Desde, consulta.Hasta) is { } error)
        {
            return Resultado<ResumenFinancieroDto>.Falla(error);
        }

        var desde = consulta.Desde!.Value;
        var hasta = consulta.Hasta!.Value;
        var (inicio, fin) = RangoDelReporte.Instantes(desde, hasta);
        var datos = await resumen.ObtenerDatosAsync(inicio, fin, ct);
        var cuentas = await finanzas.ListarCuentasAsync(ct);
        var saldos = await finanzas.SaldosPorCuentaAsync(ct);
        return Resultado<ResumenFinancieroDto>.Ok(CalculadoraDeResumenFinanciero.Calcular(
            desde,
            hasta,
            datos,
            cuentas.Select(c => new CuentaParaResumen(c.Id, c.Nombre, c.Codigo, saldos.GetValueOrDefault(c.Id))).ToList(),
            MovimientosOcultos.Para(usuarioActual)));
    }
}
