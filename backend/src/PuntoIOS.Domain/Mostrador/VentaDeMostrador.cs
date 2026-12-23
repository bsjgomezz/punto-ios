using System.Globalization;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Mostrador;

/// <summary>Estados de una venta de mostrador (S30b): se registra y, con motivo, se puede anular (terminal).</summary>
public static class EstadosDeVentaDeMostrador
{
    public const string Registrada = "registrada";
    public const string Anulada = "anulada";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Registrada] = "Registrada",
        [Anulada] = "Anulada",
    };
}

/// <summary>
/// Un renglón de la venta: un accesorio (<c>VarianteId</c> y <c>ProductoId</c>) o un celular (<c>CelularId</c>), nunca los
/// dos ni ninguno. Del accesorio lleva la variante, la cantidad, el precio de lista al vender, el precio cobrado por unidad (igual o
/// menor: menor es un descuento) y una copia (snapshot) de los nombres, el SKU y el tipo del producto.
/// <c>Subtotal</c> = precio unitario × cantidad.
/// <para>
/// El de un celular (<see cref="DeCelular"/>) es siempre de una unidad y copia el nombre del modelo en <c>ProductoNombre</c>,
/// el almacenamiento y el color, sin IMEI; no lleva variante ni SKU. Su precio puede ser menor o mayor que el de lista, y su
/// costo va null: el costo y la garantía de un celular viven en su <see cref="VentaDeCelular"/>.
/// </para>
/// <para>
/// <c>CostoUnitario</c>: copia del costo de la variante (el costo promedio del inventario, S29b) en el momento de vender;
/// es lo que el resumen financiero toma como costo de lo vendido (ADR-0002). Null si la variante no tenía costo cargado.
/// Es interno: nunca viaja en los DTOs de la venta. En ventas anteriores a la migración <c>CostoEnLineasDeVenta</c> se
/// rellenó con el costo de la variante al migrar (aproximado) o quedó null si no tenía.
/// </para>
/// </summary>
public sealed record ItemDeVentaDeMostrador(
    Guid? VarianteId,
    Guid? ProductoId,
    string ProductoNombre,
    string VarianteNombre,
    string Sku,
    string TipoProducto,
    int Cantidad,
    decimal PrecioLista,
    decimal PrecioUnitario,
    decimal Subtotal,
    decimal? CostoUnitario = null,
    Guid? CelularId = null,
    string? Almacenamiento = null,
    string? Color = null)
{
    /// <summary><c>TipoProducto</c> del renglón de un celular.</summary>
    public const string TipoCelular = "celular";

    /// <param name="costoUnitario">El costo actual de la variante (<c>VarianteDeProducto.Costo</c>), o null si no tiene.</param>
    public static ItemDeVentaDeMostrador Crear(
        Guid varianteId,
        Guid productoId,
        string productoNombre,
        string varianteNombre,
        string sku,
        string tipoProducto,
        int cantidad,
        decimal precioLista,
        decimal precioUnitario,
        decimal? costoUnitario) =>
        new(varianteId, productoId, productoNombre, varianteNombre, sku, tipoProducto, cantidad, precioLista, precioUnitario,
            precioUnitario * cantidad, costoUnitario);

    /// <summary>El renglón de un celular con precio de venta, al precio cobrado.</summary>
    public static ItemDeVentaDeMostrador DeCelular(CelularEnVenta celular, decimal precio)
    {
        ArgumentNullException.ThrowIfNull(celular);
        return new(
            null, null, CelularEnVenta.NombreDelModelo(celular.Marca, celular.Modelo), string.Empty, string.Empty, TipoCelular, 1,
            celular.PrecioVenta ?? throw new ArgumentException("El celular no tiene precio de venta.", nameof(celular)),
            precio, precio, null, celular.Id, celular.Almacenamiento, celular.Color);
    }

    public bool EsCelular => CelularId is not null;

    /// <summary>"iPhone 13 128 GB Azul" en un celular; en un accesorio, el nombre del producto.</summary>
    public string NombreCompleto =>
        EsCelular ? string.Join(' ', new[] { ProductoNombre, Almacenamiento, Color }.Where(p => p is not null)) : ProductoNombre;

    public bool TieneDescuento => PrecioUnitario < PrecioLista;
}

/// <summary>
/// Venta de mostrador (S30b) de accesorios y celulares, por local, sin pedido web. Los repuestos no se venden: solo los
/// llevan ventas viejas, que se siguen viendo y se pueden anular. Al registrarla, cada accesorio resta stock de su variante con un movimiento <see cref="TiposDeMovimientoDeStock.Venta"/> (motivo "Venta V-000045"), solo de
/// lo disponible (lo reservado por pedidos o reparaciones no se vende); eso lo hace el caso de uso con las variantes
/// bloqueadas. Cada celular se vende con su <see cref="VentaDeCelular"/>. Anularla (con motivo) devuelve el stock con
/// movimientos <see cref="TiposDeMovimientoDeStock.Devolucion"/> y anula las ventas de sus celulares.
/// El precio por unidad se congela al vender: el de lista de la variante o uno menor (descuento, con permiso).
/// </summary>
public sealed class VentaDeMostrador
{
    public const string PrefijoNumero = "V-";
    public const int LargoMaximoNumero = 20;
    public const int MinimoItems = 1;
    public const int MaximoItems = 50;
    public const int CantidadMinimaPorItem = 1;
    public const int CantidadMaximaPorItem = 999;
    public const int LargoMaximoNota = 300;
    public const int LargoMinimoMotivo = 3;
    public const int LargoMaximoMotivo = 300;

    private VentaDeMostrador()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>"V-000045": prefijo y 6 dígitos de la secuencia; único por local.</summary>
    public string Numero { get; private set; } = string.Empty;

    /// <summary>Todos los renglones: accesorios y celulares.</summary>
    public List<ItemDeVentaDeMostrador> Items { get; private set; } = [];

    public IEnumerable<ItemDeVentaDeMostrador> Accesorios => Items.Where(i => !i.EsCelular);

    public IEnumerable<ItemDeVentaDeMostrador> Celulares => Items.Where(i => i.EsCelular);

    /// <summary>Suma de los subtotales, en pesos.</summary>
    public decimal Total { get; private set; }

    /// <summary>Código de <see cref="MetodosDePago"/>.</summary>
    public string MetodoPago { get; private set; } = MetodosDePago.Efectivo;

    /// <summary>Ficha del cliente, opcional.</summary>
    public Guid? ClienteId { get; private set; }

    public string? Nota { get; private set; }

    /// <summary>Código de <see cref="EstadosDeVentaDeMostrador"/>.</summary>
    public string Estado { get; private set; } = EstadosDeVentaDeMostrador.Registrada;

    public Guid? UsuarioId { get; private set; }

    public DateTimeOffset RegistradaEn { get; private set; }

    public DateTimeOffset? AnuladaEn { get; private set; }

    public Guid? AnuladaPorUsuarioId { get; private set; }

    public string? MotivoAnulacion { get; private set; }

    public bool EstaAnulada => Estado == EstadosDeVentaDeMostrador.Anulada;

    public int CantidadDeUnidades => Items.Sum(i => i.Cantidad);

    public bool TieneDescuento => Items.Any(i => i.TieneDescuento);

    /// <summary>"V-000045" a partir del número de la secuencia.</summary>
    public static string NumeroGenerado(long numero) =>
        PrefijoNumero + numero.ToString("D6", CultureInfo.InvariantCulture);

    public static bool CantidadEsValida(int cantidad) => cantidad is >= CantidadMinimaPorItem and <= CantidadMaximaPorItem;

    /// <summary>Precio por unidad válido: mayor a cero, hasta 2 decimales y sin superar el precio de lista.</summary>
    public static bool PrecioUnitarioEsValido(decimal precio, decimal precioLista) =>
        VarianteDeProducto.PrecioEsValido(precio) && precio <= precioLista;

    public static bool MetodoDePagoEsValido(string? metodo) => metodo is not null && MetodosDePago.Catalogo.ContainsKey(metodo);

    public static bool NotaEsValida(string? nota) => (nota?.Trim().Length ?? 0) <= LargoMaximoNota;

    public static bool MotivoEsValido(string? motivo) => Producto.Limpiar(motivo).Length is >= LargoMinimoMotivo and <= LargoMaximoMotivo;

    /// <summary>
    /// Registra la venta. Lanza <see cref="ArgumentException"/> si los ítems no son de 1 a 50, repiten una variante o
    /// un celular, o alguno no es de un accesorio o de un celular (uno solo de los dos) o tiene una cantidad, un precio o un costo inválidos, si el método de pago no existe o si la nota es demasiado larga.
    /// </summary>
    public static VentaDeMostrador Registrar(
        Guid localId,
        string numero,
        IReadOnlyList<ItemDeVentaDeMostrador> items,
        string metodoPago,
        Guid? clienteId,
        string? nota,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (string.IsNullOrWhiteSpace(numero) || numero.Length > LargoMaximoNumero)
        {
            throw new ArgumentException("El número de la venta no es válido.", nameof(numero));
        }

        if (items.Count is < MinimoItems or > MaximoItems)
        {
            throw new ArgumentException($"Una venta lleva de {MinimoItems} a {MaximoItems} ítems.", nameof(items));
        }

        if (items.Any(i => i.EsCelular != i.VarianteId is null || i.EsCelular != i.ProductoId is null))
        {
            throw new ArgumentException("Cada ítem es de un accesorio o de un celular.", nameof(items));
        }

        if (items.Select(i => i.CelularId ?? i.VarianteId).Distinct().Count() != items.Count)
        {
            throw new ArgumentException("Una venta no puede repetir una variante ni un celular.", nameof(items));
        }

        foreach (var item in items)
        {
            if (!CantidadEsValida(item.Cantidad))
            {
                throw new ArgumentException(
                    $"La cantidad de cada ítem va de {CantidadMinimaPorItem} a {CantidadMaximaPorItem}.", nameof(items));
            }

            if (item.EsCelular)
            {
                if (item.Cantidad != 1 || item.CostoUnitario is not null || !CelularEnVenta.PrecioEsValido(item.PrecioUnitario))
                {
                    throw new ArgumentException("Un celular va de a uno, con precio mayor a cero y sin costo.", nameof(items));
                }
            }
            else if (!PrecioUnitarioEsValido(item.PrecioUnitario, item.PrecioLista))
            {
                throw new ArgumentException(
                    "El precio por unidad tiene que ser mayor a cero y no puede superar el de lista.", nameof(items));
            }

            if (item.Subtotal != item.PrecioUnitario * item.Cantidad)
            {
                throw new ArgumentException("El subtotal de un ítem es su precio unitario por la cantidad.", nameof(items));
            }

            if (item.CostoUnitario is { } costo && !VarianteDeProducto.CostoEsValido(costo))
            {
                throw new ArgumentException("El costo de un ítem no es válido.", nameof(items));
            }
        }

        if (!MetodoDePagoEsValido(metodoPago))
        {
            throw new ArgumentException("El método de pago no existe.", nameof(metodoPago));
        }

        if (!NotaEsValida(nota))
        {
            throw new ArgumentException($"La nota admite hasta {LargoMaximoNota} caracteres.", nameof(nota));
        }

        return new VentaDeMostrador
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Numero = numero,
            Items = items.ToList(),
            Total = items.Sum(i => i.Subtotal),
            MetodoPago = metodoPago,
            ClienteId = clienteId,
            Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim(),
            Estado = EstadosDeVentaDeMostrador.Registrada,
            UsuarioId = usuarioId,
            RegistradaEn = ahora,
        };
    }

    /// <summary>
    /// Pasa a anulada con el motivo (3 a 300). Lanza <see cref="InvalidOperationException"/> si ya estaba anulada y
    /// <see cref="ArgumentException"/> si el motivo no es válido. El stock lo devuelve el caso de uso.
    /// </summary>
    public void Anular(string? motivo, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (EstaAnulada)
        {
            throw new InvalidOperationException("La venta ya está anulada.");
        }

        if (!MotivoEsValido(motivo))
        {
            throw new ArgumentException(
                $"El motivo tiene que tener entre {LargoMinimoMotivo} y {LargoMaximoMotivo} caracteres.", nameof(motivo));
        }

        Estado = EstadosDeVentaDeMostrador.Anulada;
        MotivoAnulacion = Producto.Limpiar(motivo);
        AnuladaEn = ahora;
        AnuladaPorUsuarioId = usuarioId;
    }

    /// <summary>Motivo de los movimientos de stock de la venta: "Venta V-000045".</summary>
    public string MotivoDeMovimiento() => $"Venta {Numero}";

    /// <summary>Motivo de los movimientos que devuelven el stock al anular: "Anulación de venta V-000045".</summary>
    public string MotivoDeAnulacion() => $"Anulación de venta {Numero}";
}
