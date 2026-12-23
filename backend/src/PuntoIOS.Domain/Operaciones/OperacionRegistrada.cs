namespace PuntoIOS.Domain.Operaciones;

/// <summary>
/// Un envío que ya se registró, con el id que le puso la pantalla (único por local): si el mismo envío llega de nuevo, se
/// devuelve lo que se registró la primera vez en lugar de cargarlo otra vez. Se guarda en la misma transacción que lo que
/// registra: si aquello no se confirma, esto tampoco.
/// </summary>
public sealed class OperacionRegistrada
{
    public const int LargoMaximoTipo = 30;

    /// <summary>SHA-256 en hexadecimal.</summary>
    public const int LargoHuella = 64;

    private OperacionRegistrada()
    {
    }

    public Guid LocalId { get; private set; }

    /// <summary>El id que generó la pantalla al abrir el formulario.</summary>
    public Guid OperacionId { get; private set; }

    /// <summary>Código de <see cref="TiposDeOperacion"/>.</summary>
    public string Tipo { get; private set; } = string.Empty;

    /// <summary>Huella de lo que se mandó, para distinguir un reintento de otro envío con el mismo id. No permite leerlo.</summary>
    public string Huella { get; private set; } = string.Empty;

    /// <summary>Id de lo que se registró (el gasto, la compra, la venta, la orden…).</summary>
    public Guid ResultadoId { get; private set; }

    public DateTimeOffset CreadaEn { get; private set; }
}

/// <summary>Operaciones que aceptan un id de la pantalla.</summary>
public static class TiposDeOperacion
{
    public const string Gasto = "gasto";
    public const string Retiro = "retiro";
    public const string Transferencia = "transferencia";
    public const string Compra = "compra";
    public const string VentaMostrador = "venta_mostrador";
    public const string RecepcionDeEquipo = "recepcion";
    public const string CostoDeCelular = "costo_celular";
    public const string ArregloDeCelular = "arreglo_celular";
    public const string PagoDeCosto = "pago_costo";
    public const string PagoDeArreglo = "pago_arreglo";
    public const string DeshacerReparacion = "deshacer_reparacion";
    public const string DeshacerPedido = "deshacer_pedido";
    public const string DeshacerVentaCelular = "deshacer_venta_celular";
}
