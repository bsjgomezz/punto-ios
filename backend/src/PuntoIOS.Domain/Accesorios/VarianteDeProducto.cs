using System.Globalization;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Accesorios;

/// <summary>Resultado de registrar un movimiento: el movimiento y si hay que avisar que la variante quedó con stock bajo.</summary>
public sealed record MovimientoRegistrado(MovimientoDeStock Movimiento, bool AvisarStockBajo);

/// <summary>
/// Variante de un producto (S23.9): lo que tiene precio y stock (color, potencia, modelo…). El stock NUNCA se edita a
/// mano: <see cref="StockActual"/> solo cambia con <see cref="RegistrarMovimiento"/>, que el caso de uso llama con la fila
/// de la variante bloqueada, y nunca queda negativo. Una variante con movimientos no se borra: se desactiva.
/// <para>
/// Stock bajo: <c>StockActual ≤ StockMinimo</c>. El aviso se da una sola vez por cruce hacia abajo (de más del mínimo a
/// igual o menos), y <see cref="AvisoStockBajoEn"/> se borra cuando el stock vuelve a quedar por encima del mínimo (así
/// el próximo cruce vuelve a avisar).
/// </para>
/// <para>
/// Reservas (S23.10): un pedido de la tienda reserva unidades (<see cref="StockReservado"/>, siempre entre 0 y
/// <see cref="StockActual"/>). Lo que se puede vender es <see cref="Disponible"/>. Un movimiento que resta no puede dejar
/// el stock por debajo de lo reservado. El stock bajo sigue mirando <see cref="StockActual"/>.
/// </para>
/// </summary>
public sealed class VarianteDeProducto
{
    public const int LargoMaximoNombre = 60;
    public const int LargoMaximoSku = 40;
    public const string PrefijoSkuGenerado = "ACC-";
    public const int StockMinimoMaximo = 9999;

    /// <summary>Tope del stock de una variante (con margen para cualquier local).</summary>
    public const int StockMaximo = 999_999;

    /// <summary>Tope del precio y del costo: el mismo que los montos del presupuesto (numeric(12,2)).</summary>
    public const decimal MontoMaximo = ItemDePresupuesto.MontoMaximo;

    private VarianteDeProducto()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid ProductoId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    /// <summary>En mayúsculas; único por local (índice).</summary>
    public string Sku { get; private set; } = string.Empty;

    /// <summary>Precio de venta en pesos, mayor a cero.</summary>
    public decimal Precio { get; private set; }

    /// <summary>
    /// Costo en pesos (cero o más). Sensible: solo con accesorios.ver_costos (repuestos.ver_costos en un repuesto). Las
    /// compras (S29b) lo llevan al costo promedio ponderado.
    /// </summary>
    public decimal? Costo { get; private set; }

    public int StockActual { get; private set; }

    /// <summary>Unidades reservadas por pedidos de la tienda pendientes o preparados (S23.10). Entre 0 y el stock actual.</summary>
    public int StockReservado { get; private set; }

    public int StockMinimo { get; private set; }

    public bool Activa { get; private set; } = true;

    /// <summary>Cuándo se avisó el último cruce hacia abajo del mínimo; null si no hay aviso pendiente de rearmar.</summary>
    public DateTimeOffset? AvisoStockBajoEn { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    public bool StockBajo => Activa && StockActual <= StockMinimo;

    /// <summary>Lo que se puede vender: el stock menos lo reservado en pedidos (S23.10).</summary>
    public int Disponible => StockActual - StockReservado;

    public static VarianteDeProducto Crear(
        Guid localId,
        Guid productoId,
        string nombre,
        string sku,
        decimal precio,
        decimal? costo,
        int stockMinimo,
        DateTimeOffset ahora)
    {
        var limpio = ValidarNombre(nombre);
        var skuNormalizado = ValidarSku(sku);
        ValidarMontos(precio, costo);
        ValidarStockMinimo(stockMinimo);

        return new VarianteDeProducto
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            ProductoId = productoId,
            Nombre = limpio,
            Sku = skuNormalizado,
            Precio = precio,
            Costo = costo,
            StockActual = 0,
            StockMinimo = stockMinimo,
            Activa = true,
            CreadoEn = ahora,
        };
    }

    /// <summary>
    /// Reemplaza los datos editables (nunca el stock) y devuelve los campos que cambiaron. Con
    /// <paramref name="actualizarCosto"/> en falso el costo queda como está (quien no ve costos no lo pisa).
    /// </summary>
    public IReadOnlyList<CambioDeCampo> Actualizar(
        string nombre, string sku, decimal precio, bool actualizarCosto, decimal? costo, int stockMinimo, bool activa)
    {
        var limpio = ValidarNombre(nombre);
        var skuNormalizado = ValidarSku(sku);
        ValidarMontos(precio, actualizarCosto ? costo : null);
        ValidarStockMinimo(stockMinimo);

        var cambios = new List<CambioDeCampo>();
        void Registrar(string campo, string? anterior, string? nuevo)
        {
            if (anterior != nuevo)
            {
                cambios.Add(new CambioDeCampo(campo, anterior, nuevo));
            }
        }

        Registrar("nombre", Nombre, limpio);
        Registrar("sku", Sku, skuNormalizado);
        Registrar("precio", FormatearMonto(Precio), FormatearMonto(precio));
        if (actualizarCosto)
        {
            Registrar("costo", FormatearMonto(Costo), FormatearMonto(costo));
            Costo = costo;
        }

        Registrar("stock_minimo", Entero(StockMinimo), Entero(stockMinimo));
        Registrar("activa", Activa ? "si" : "no", activa ? "si" : "no");

        Nombre = limpio;
        Sku = skuNormalizado;
        Precio = precio;
        StockMinimo = stockMinimo;
        Activa = activa;

        // Si con el mínimo nuevo el stock queda por encima, el próximo cruce hacia abajo vuelve a avisar.
        if (StockActual > StockMinimo)
        {
            AvisoStockBajoEn = null;
        }

        return cambios;
    }

    /// <summary>
    /// El movimiento respeta las reservas: uno que resta no puede dejar el stock por debajo de lo reservado en pedidos
    /// (S23.10). Los que suman siempre las respetan.
    /// </summary>
    public bool RespetaReservas(string tipo, int cantidad) =>
        !TiposDeMovimientoDeStock.Resta(tipo) || (long)StockActual - cantidad >= StockReservado;

    /// <summary>
    /// Reserva unidades para un pedido (llamar con la fila de la variante bloqueada). Lanza
    /// <see cref="ArgumentException"/> si la cantidad no es positiva e <see cref="InvalidOperationException"/> si no hay
    /// tantas disponibles.
    /// </summary>
    public void Reservar(int cantidad)
    {
        if (cantidad <= 0)
        {
            throw new ArgumentException("La cantidad a reservar tiene que ser mayor a cero.", nameof(cantidad));
        }

        if (Disponible < cantidad)
        {
            throw new InvalidOperationException($"No hay {cantidad} unidades disponibles: quedan {Disponible}.");
        }

        StockReservado += cantidad;
    }

    /// <summary>
    /// Libera unidades reservadas (el pedido se entregó, se canceló o venció). Lanza <see cref="ArgumentException"/> si la
    /// cantidad no es positiva e <see cref="InvalidOperationException"/> si es más de lo reservado.
    /// </summary>
    public void LiberarReserva(int cantidad)
    {
        if (cantidad <= 0)
        {
            throw new ArgumentException("La cantidad a liberar tiene que ser mayor a cero.", nameof(cantidad));
        }

        if (cantidad > StockReservado)
        {
            throw new InvalidOperationException($"No se pueden liberar {cantidad} unidades: hay {StockReservado} reservadas.");
        }

        StockReservado -= cantidad;
    }

    /// <summary>Se puede registrar el movimiento sin que el stock quede negativo ni pase del máximo.</summary>
    public bool AdmiteMovimiento(string tipo, int cantidad)
    {
        var resultante = (long)StockActual + (TiposDeMovimientoDeStock.Resta(tipo) ? -(long)cantidad : cantidad);
        return resultante is >= 0 and <= StockMaximo;
    }

    /// <summary>
    /// Registra un movimiento y actualiza el stock (llamar con la fila de la variante bloqueada). Lanza
    /// <see cref="InvalidOperationException"/> si el stock quedaría negativo o por debajo de lo reservado en pedidos
    /// (<see cref="RespetaReservas"/>) y <see cref="ArgumentException"/> si el
    /// movimiento no es válido (tipo, cantidad, motivo o costo unitario). Devuelve si hay que avisar stock bajo: solo
    /// una variante activa que cruzó hacia abajo su mínimo y no tenía un aviso pendiente.
    /// </summary>
    public MovimientoRegistrado RegistrarMovimiento(
        string tipo, int cantidad, string? motivo, decimal? costoUnitario, Guid? usuarioId, DateTimeOffset ahora)
    {
        MovimientoDeStock.Validar(tipo, cantidad, motivo, costoUnitario);

        var anterior = StockActual;
        var resultante = (long)anterior + (TiposDeMovimientoDeStock.Resta(tipo) ? -(long)cantidad : cantidad);
        if (resultante < 0)
        {
            throw new InvalidOperationException("No hay stock suficiente para ese movimiento.");
        }

        if (resultante < StockReservado)
        {
            throw new InvalidOperationException($"Hay {StockReservado} unidades reservadas en pedidos.");
        }

        if (resultante > StockMaximo)
        {
            throw new ArgumentException($"El stock de una variante no puede superar {StockMaximo}.", nameof(cantidad));
        }

        StockActual = (int)resultante;
        var movimiento = MovimientoDeStock.Crear(
            LocalId, ProductoId, Id, tipo, cantidad, StockActual, motivo, costoUnitario, usuarioId, ahora);

        var avisar = false;
        if (StockActual > StockMinimo)
        {
            AvisoStockBajoEn = null;
        }
        else if (Activa && anterior > StockMinimo && AvisoStockBajoEn is null)
        {
            AvisoStockBajoEn = ahora;
            avisar = true;
        }

        return new MovimientoRegistrado(movimiento, avisar);
    }

    /// <summary>
    /// Registra la compra de <paramref name="cantidad"/> unidades a <paramref name="costoUnitario"/> (S29b; llamar con la
    /// fila de la variante bloqueada): un movimiento <see cref="TiposDeMovimientoDeStock.Compra"/> con ese costo y el
    /// costo de la variante pasa al promedio ponderado (<see cref="CostoPromedio"/>), calculado con el stock y el costo de
    /// antes de la compra. Sumar nunca avisa stock bajo; si el stock queda por encima del mínimo, el aviso se rearma.
    /// Lanza como <see cref="RegistrarMovimiento"/>.
    /// </summary>
    public MovimientoRegistrado RegistrarCompra(
        int cantidad, decimal costoUnitario, string motivo, Guid? usuarioId, DateTimeOffset ahora)
    {
        var stockAntes = StockActual;
        var costoAntes = Costo;
        var registrado = RegistrarMovimiento(
            TiposDeMovimientoDeStock.Compra, cantidad, motivo, costoUnitario, usuarioId, ahora);
        Costo = CostoPromedio(stockAntes, costoAntes, cantidad, costoUnitario);
        return registrado;
    }

    /// <summary>
    /// Costo promedio ponderado después de comprar (S29b): sin costo anterior o sin stock (≤ 0) es el costo de la compra;
    /// si no, <c>(stockAntes × costoAntes + cantidad × costoUnitario) / (stockAntes + cantidad)</c>, redondeado a 2
    /// decimales (el medio centavo se aleja del cero). Nunca queda fuera del rango entre los dos costos.
    /// </summary>
    public static decimal CostoPromedio(int stockAntes, decimal? costoAntes, int cantidad, decimal costoUnitario)
    {
        if (costoAntes is not { } costo || stockAntes <= 0)
        {
            return costoUnitario;
        }

        var promedio = ((stockAntes * costo) + (cantidad * costoUnitario)) / (stockAntes + cantidad);
        return decimal.Round(promedio, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>"ACC-000042" a partir del número de la secuencia.</summary>
    public static string SkuGenerado(long numero) =>
        PrefijoSkuGenerado + numero.ToString("D6", CultureInfo.InvariantCulture);

    /// <summary>
    /// SKU normalizado (sin espacios en los extremos y en mayúsculas) o null si no es válido: 1 a 40 caracteres entre
    /// letras A–Z, dígitos, guion, guion bajo y punto.
    /// </summary>
    public static string? NormalizarSku(string? sku)
    {
        var limpio = (sku ?? string.Empty).Trim().ToUpperInvariant();
        if (limpio.Length is 0 or > LargoMaximoSku)
        {
            return null;
        }

        return limpio.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c is '-' or '_' or '.') ? limpio : null;
    }

    /// <summary>Nombre de variante limpio (sin espacios de más), o null si no tiene entre 1 y 60 caracteres.</summary>
    public static string? NormalizarNombre(string? nombre)
    {
        var limpio = Producto.Limpiar(nombre);
        return limpio.Length is 0 or > LargoMaximoNombre ? null : limpio;
    }

    /// <summary>Precio válido: mayor a cero, hasta 2 decimales y sin superar <see cref="MontoMaximo"/>.</summary>
    public static bool PrecioEsValido(decimal precio) => precio > 0 && MontoEnRango(precio);

    /// <summary>Costo válido: cero o más, hasta 2 decimales y sin superar <see cref="MontoMaximo"/>.</summary>
    public static bool CostoEsValido(decimal costo) => costo >= 0 && MontoEnRango(costo);

    public static bool StockMinimoEsValido(int stockMinimo) => stockMinimo is >= 0 and <= StockMinimoMaximo;

    /// <summary>Monto como queda en el historial: punto decimal y siempre 2 decimales (null = vacío).</summary>
    public static string? FormatearMonto(decimal? monto) => monto?.ToString("0.00", CultureInfo.InvariantCulture);

    private static bool MontoEnRango(decimal monto) => monto <= MontoMaximo && decimal.Round(monto, 2) == monto;

    private static string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);

    private static string ValidarNombre(string nombre) =>
        NormalizarNombre(nombre)
        ?? throw new ArgumentException($"El nombre de la variante tiene que tener entre 1 y {LargoMaximoNombre} caracteres.", nameof(nombre));

    private static string ValidarSku(string sku) =>
        NormalizarSku(sku) ?? throw new ArgumentException("El SKU no es válido.", nameof(sku));

    private static void ValidarMontos(decimal precio, decimal? costo)
    {
        if (!PrecioEsValido(precio))
        {
            throw new ArgumentException("El precio tiene que ser mayor a cero y admite hasta 2 decimales.", nameof(precio));
        }

        if (costo is { } valor && !CostoEsValido(valor))
        {
            throw new ArgumentException("El costo no puede ser negativo y admite hasta 2 decimales.", nameof(costo));
        }
    }

    private static void ValidarStockMinimo(int stockMinimo)
    {
        if (!StockMinimoEsValido(stockMinimo))
        {
            throw new ArgumentException($"El stock mínimo va de 0 a {StockMinimoMaximo}.", nameof(stockMinimo));
        }
    }
}
