using System.Globalization;
using PuntoIOS.Domain.Accesorios;

namespace PuntoIOS.Domain.Compras;

/// <summary>Estados de una compra a un proveedor (S29b): se registra y, con motivo, se puede anular (terminal).</summary>
public static class EstadosDeCompra
{
    public const string Registrada = "registrada";
    public const string Anulada = "anulada";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Registrada] = "Registrada",
        [Anulada] = "Anulada",
    };

    public static string Nombre(string estado) => Catalogo.GetValueOrDefault(estado, estado);
}

/// <summary>
/// Un ítem de la compra: la variante, la cantidad, el costo unitario y una copia (snapshot) del nombre del producto y de
/// la variante al momento de comprar. <c>Subtotal</c> = costo unitario × cantidad.
/// </summary>
public sealed record ItemDeCompra(
    Guid VarianteId,
    Guid ProductoId,
    string ProductoNombre,
    string VarianteNombre,
    int Cantidad,
    decimal CostoUnitario,
    decimal Subtotal)
{
    public static ItemDeCompra Crear(
        Guid varianteId, Guid productoId, string productoNombre, string varianteNombre, int cantidad, decimal costoUnitario) =>
        new(varianteId, productoId, productoNombre, varianteNombre, cantidad, costoUnitario, costoUnitario * cantidad);
}

/// <summary>
/// Compra a un proveedor (S29b), por local. Al registrarla, cada ítem suma stock a su variante con un movimiento
/// <see cref="TiposDeMovimientoDeStock.Compra"/> y lleva su costo al promedio ponderado
/// (<see cref="VarianteDeProducto.RegistrarCompra"/>); eso lo hace el caso de uso con las variantes bloqueadas. Anularla
/// (con motivo) resta lo que sumó, solo si alcanza el stock no reservado, y NO recalcula el costo. Las variantes pueden ser
/// de accesorios o de repuestos.
/// </summary>
public sealed class CompraAProveedor
{
    public const string PrefijoNumero = "C-";
    public const int LargoMaximoNumero = 20;
    public const int MinimoItems = 1;
    public const int MaximoItems = 100;
    public const int CantidadMinimaPorItem = 1;
    public const int CantidadMaximaPorItem = 9999;
    public const int LargoMaximoComprobante = 60;
    public const int LargoMaximoNota = 500;
    public const int LargoMinimoMotivo = 3;
    public const int LargoMaximoMotivo = 300;

    /// <summary>Tope del costo unitario: el mismo que los montos de las variantes (numeric(12,2)).</summary>
    public const decimal CostoUnitarioMaximo = VarianteDeProducto.MontoMaximo;

    private CompraAProveedor()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>"C-000123": prefijo y 6 dígitos de la secuencia; único por local.</summary>
    public string Numero { get; private set; } = string.Empty;

    public Guid ProveedorId { get; private set; }

    /// <summary>Día de la compra (el del comprobante), en días de Argentina. No puede ser posterior al día en que se registra.</summary>
    public DateOnly Fecha { get; private set; }

    /// <summary>Número de comprobante (factura, remito…), opcional, hasta 60.</summary>
    public string? Comprobante { get; private set; }

    public string? Nota { get; private set; }

    /// <summary>Código de <see cref="EstadosDeCompra"/>.</summary>
    public string Estado { get; private set; } = EstadosDeCompra.Registrada;

    public List<ItemDeCompra> Items { get; private set; } = [];

    /// <summary>Suma de los subtotales, en pesos.</summary>
    public decimal Total { get; private set; }

    public Guid? UsuarioId { get; private set; }

    public DateTimeOffset RegistradaEn { get; private set; }

    public DateTimeOffset? AnuladaEn { get; private set; }

    public Guid? AnuladaPorUsuarioId { get; private set; }

    public string? MotivoAnulacion { get; private set; }

    public bool EstaAnulada => Estado == EstadosDeCompra.Anulada;

    public int CantidadDeUnidades => Items.Sum(i => i.Cantidad);

    /// <summary>"C-000123" a partir del número de la secuencia.</summary>
    public static string NumeroGenerado(long numero) =>
        PrefijoNumero + numero.ToString("D6", CultureInfo.InvariantCulture);

    /// <summary>Cantidad válida por ítem: de 1 a 9999.</summary>
    public static bool CantidadEsValida(int cantidad) => cantidad is >= CantidadMinimaPorItem and <= CantidadMaximaPorItem;

    /// <summary>Costo unitario válido: cero o más, hasta 2 decimales y sin superar 99.999.999,99.</summary>
    public static bool CostoUnitarioEsValido(decimal costo) => VarianteDeProducto.CostoEsValido(costo);

    /// <summary>Comprobante (recortado) de hasta 60 caracteres; vacío es válido (no se carga).</summary>
    public static bool ComprobanteEsValido(string? comprobante) => Limpiar(comprobante).Length <= LargoMaximoComprobante;

    /// <summary>Nota (recortada en los extremos) de hasta 500 caracteres; vacía es válida.</summary>
    public static bool NotaEsValida(string? nota) => (nota?.Trim().Length ?? 0) <= LargoMaximoNota;

    /// <summary>Motivo de anulación (sin espacios de más) de 3 a 300 caracteres.</summary>
    public static bool MotivoEsValido(string? motivo) => Limpiar(motivo).Length is >= LargoMinimoMotivo and <= LargoMaximoMotivo;

    /// <summary>
    /// Registra la compra. Lanza <see cref="ArgumentException"/> si los ítems no son de 1 a 100, repiten una variante,
    /// o alguno tiene una cantidad o un costo inválidos, o si el comprobante o la nota son demasiado largos.
    /// </summary>
    public static CompraAProveedor Registrar(
        Guid localId,
        string numero,
        Guid proveedorId,
        DateOnly fecha,
        string? comprobante,
        string? nota,
        IReadOnlyList<ItemDeCompra> items,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (string.IsNullOrWhiteSpace(numero) || numero.Length > LargoMaximoNumero)
        {
            throw new ArgumentException("El número de la compra no es válido.", nameof(numero));
        }

        if (proveedorId == Guid.Empty)
        {
            throw new ArgumentException("La compra necesita un proveedor.", nameof(proveedorId));
        }

        if (items.Count is < MinimoItems or > MaximoItems)
        {
            throw new ArgumentException($"Una compra lleva de {MinimoItems} a {MaximoItems} ítems.", nameof(items));
        }

        if (items.Select(i => i.VarianteId).Distinct().Count() != items.Count)
        {
            throw new ArgumentException("Una compra no puede repetir una variante.", nameof(items));
        }

        foreach (var item in items)
        {
            if (!CantidadEsValida(item.Cantidad))
            {
                throw new ArgumentException(
                    $"La cantidad de cada ítem va de {CantidadMinimaPorItem} a {CantidadMaximaPorItem}.", nameof(items));
            }

            if (!CostoUnitarioEsValido(item.CostoUnitario))
            {
                throw new ArgumentException(
                    "El costo unitario no puede ser negativo, admite hasta 2 decimales y no puede superar 99.999.999,99.",
                    nameof(items));
            }

            if (item.Subtotal != item.CostoUnitario * item.Cantidad)
            {
                throw new ArgumentException("El subtotal de un ítem es su costo unitario por la cantidad.", nameof(items));
            }
        }

        if (!ComprobanteEsValido(comprobante))
        {
            throw new ArgumentException($"El comprobante admite hasta {LargoMaximoComprobante} caracteres.", nameof(comprobante));
        }

        if (!NotaEsValida(nota))
        {
            throw new ArgumentException($"La nota admite hasta {LargoMaximoNota} caracteres.", nameof(nota));
        }

        var comprobanteLimpio = Limpiar(comprobante);
        return new CompraAProveedor
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Numero = numero,
            ProveedorId = proveedorId,
            Fecha = fecha,
            Comprobante = comprobanteLimpio.Length == 0 ? null : comprobanteLimpio,
            Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim(),
            Estado = EstadosDeCompra.Registrada,
            Items = items.ToList(),
            Total = items.Sum(i => i.Subtotal),
            UsuarioId = usuarioId,
            RegistradaEn = ahora,
        };
    }

    /// <summary>
    /// Pasa a anulada con el motivo (3 a 300). Lanza <see cref="InvalidOperationException"/> si ya estaba anulada y
    /// <see cref="ArgumentException"/> si el motivo no es válido. El stock lo revierte el caso de uso, con las variantes
    /// bloqueadas, antes de llamar acá.
    /// </summary>
    public void Anular(string? motivo, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (EstaAnulada)
        {
            throw new InvalidOperationException("La compra ya está anulada.");
        }

        if (!MotivoEsValido(motivo))
        {
            throw new ArgumentException(
                $"El motivo tiene que tener entre {LargoMinimoMotivo} y {LargoMaximoMotivo} caracteres.", nameof(motivo));
        }

        Estado = EstadosDeCompra.Anulada;
        MotivoAnulacion = Limpiar(motivo);
        AnuladaEn = ahora;
        AnuladaPorUsuarioId = usuarioId;
    }

    /// <summary>Motivo de los movimientos de stock que registra la compra: "Compra C-000123".</summary>
    public string MotivoDeMovimiento() => $"Compra {Numero}";

    /// <summary>Motivo de los movimientos de stock que registra la anulación: "Anulación de compra C-000123".</summary>
    public string MotivoDeAnulacion() => $"Anulación de compra {Numero}";

    private static string Limpiar(string? texto) => Producto.Limpiar(texto);
}
