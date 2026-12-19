using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Finanzas;

/// <summary>
/// Cuentas que se siembran en cada local (decisión F11: plata separada por medio) y el mapa por defecto
/// método de pago → cuenta. El mapa vive en la base (<see cref="CuentaMetodoDePago"/>, configurable por local); esto es
/// solo el valor inicial que siembra la migración S31 (que lo repite en SQL: una prueba de integración verifica que
/// coincidan).
/// </summary>
public static class CuentasDeDineroPorDefecto
{
    public const string Efectivo = "efectivo";
    public const string Banco = "banco";
    public const string MercadoPago = "mercado_pago";

    /// <summary>Código → (nombre, es efectivo).</summary>
    public static readonly IReadOnlyDictionary<string, (string Nombre, bool EsEfectivo)> Cuentas =
        new Dictionary<string, (string Nombre, bool EsEfectivo)>
        {
            [Efectivo] = ("Efectivo", true),
            [Banco] = ("Banco", false),
            [MercadoPago] = ("Mercado Pago", false),
        };

    /// <summary>
    /// Método de pago (<see cref="MetodosDePago"/>) → código de cuenta: efectivo → Efectivo; transferencia, débito y
    /// crédito → Banco; Mercado Pago → Mercado Pago.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> CuentaPorMetodo = new Dictionary<string, string>
    {
        [MetodosDePago.Efectivo] = Efectivo,
        [MetodosDePago.TransferenciaBancaria] = Banco,
        [MetodosDePago.TarjetaDebito] = Banco,
        [MetodosDePago.TarjetaCredito] = Banco,
        [MetodosDePago.MercadoPago] = MercadoPago,
    };
}
