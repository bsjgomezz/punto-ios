namespace PuntoIOS.Domain.Finanzas;

/// <summary>
/// Categorías de los movimientos que generan los cobros existentes (S31). Un contraasiento (anulación, devolución)
/// lleva la MISMA categoría que el movimiento que revierte: así la suma con signo por categoría da lo neto
/// (p. ej. una venta de mostrador anulada suma cero en "Venta mostrador"). La carga histórica de la migración
/// S31 usa estos mismos textos.
/// </summary>
public static class CategoriasDeMovimientoDeDinero
{
    public const string Reparacion = "Reparación";
    public const string SenaReserva = "Seña reserva";
    public const string VentaCelular = "Venta celular";
    public const string VentaMostrador = "Venta mostrador";
    public const string PedidoWeb = "Pedido web";
    public const string Mercaderia = "Mercadería";

    /// <summary>Lo que se pagó por un celular en venta o por arreglarlo: costo del equipo, nunca gasto operativo.</summary>
    public const string CompraDeCelular = "Compra de celular";
    public const string ArregloDeCelular = "Arreglo de celular";

    /// <summary>Retiro por gasto personal (S32): categoría separada, nunca entra en los gastos operativos.</summary>
    public const string RetiroPersonal = "Retiro por gasto personal";

    /// <summary>Lo que sobró o faltó al contar la plata (origen <c>cierre</c>).</summary>
    public const string AjusteDeCaja = "Ajuste de caja";

    /// <summary>La diferencia del primer conteo de efectivo (origen <c>efectivo_inicial</c>).</summary>
    public const string EfectivoInicial = "Efectivo inicial";

    /// <summary>Las dos patas (egreso e ingreso) de una transferencia entre cuentas (origen <c>transferencia</c>).</summary>
    public const string Transferencia = "Transferencia";
}

/// <summary>
/// Catálogo de categorías de los gastos operativos (S32, origen <c>gasto</c>). El retiro personal NO está acá: tiene su
/// propia categoría (<see cref="CategoriasDeMovimientoDeDinero.RetiroPersonal"/>) y su propio origen.
/// </summary>
public static class CategoriasDeGasto
{
    public const string Alquiler = "Alquiler";
    public const string Servicios = "Servicios";
    public const string Sueldos = "Sueldos";
    public const string Impuestos = "Impuestos";
    public const string Publicidad = "Publicidad";
    public const string Insumos = "Insumos";
    public const string Otros = "Otros";

    public static readonly IReadOnlyList<string> Todas = [Alquiler, Servicios, Sueldos, Impuestos, Publicidad, Insumos, Otros];

    public static bool EsValida(string? categoria) => categoria is not null && Todas.Contains(categoria);
}
