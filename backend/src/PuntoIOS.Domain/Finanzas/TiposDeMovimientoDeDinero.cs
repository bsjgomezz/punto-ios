namespace PuntoIOS.Domain.Finanzas;

/// <summary>
/// Tipos de movimiento de dinero. El monto siempre es &gt; 0; el signo lo da el tipo:
/// ingreso y ajuste_cierre positivo suman a la cuenta; egreso y ajuste_cierre negativo restan.
/// Una transferencia entre cuentas se registra como dos movimientos con el mismo OrigenId:
/// egreso en la cuenta origen e ingreso en la cuenta destino (Origen = Transferencia).
/// El ajuste de un conteo de efectivo tampoco usa <see cref="AjusteCierre"/>: necesita dirección, así que se registra como
/// ingreso (sobrante) o egreso (faltante) con Origen = Cierre y categoría "Ajuste de caja"
/// (en el primer conteo, Origen = EfectivoInicial y categoría "Efectivo inicial"). <see cref="AjusteCierre"/> y
/// <see cref="Transferencia"/> quedan en el CHECK de la base sin uso en filas.
/// </summary>
public static class TiposDeMovimientoDeDinero
{
    public const string Ingreso = "ingreso";
    public const string Egreso = "egreso";
    public const string Transferencia = "transferencia";
    public const string AjusteCierre = "ajuste_cierre";

    public static readonly IReadOnlyCollection<string> Todos =
        [Ingreso, Egreso, Transferencia, AjusteCierre];

    /// <summary>Tipos que representan salida de dinero de la cuenta.</summary>
    public static bool EsSalida(string tipo) => tipo is Egreso;

    /// <summary>Tipos que representan entrada de dinero a la cuenta.</summary>
    public static bool EsEntrada(string tipo) => tipo is Ingreso;

    public static bool EsValido(string? tipo) => tipo is not null && Todos.Contains(tipo);
}
