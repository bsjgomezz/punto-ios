namespace PuntoIOS.Domain.Accesorios;

/// <summary>
/// Movimiento de stock de una variante (S23.9): inmutable, con la cantidad siempre positiva (el tipo dice si suma o
/// resta), el stock que quedó, el motivo (obligatorio en los ajustes), el costo unitario (solo en un ingreso), quién y
/// la fecha del servidor. Se crea solo desde <see cref="VarianteDeProducto.RegistrarMovimiento"/>.
/// </summary>
public sealed class MovimientoDeStock
{
    public const int CantidadMaxima = 99_999;
    public const int LargoMinimoMotivo = 3;
    public const int LargoMaximoMotivo = 200;

    /// <summary>Motivo del movimiento que crea el stock inicial de una variante nueva.</summary>
    public const string MotivoStockInicial = "Stock inicial";

    private MovimientoDeStock()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid ProductoId { get; private set; }

    public Guid VarianteId { get; private set; }

    /// <summary>Código de <see cref="TiposDeMovimientoDeStock"/>.</summary>
    public string Tipo { get; private set; } = string.Empty;

    /// <summary>Siempre mayor a cero.</summary>
    public int Cantidad { get; private set; }

    public int StockResultante { get; private set; }

    public string? Motivo { get; private set; }

    /// <summary>
    /// Costo unitario en pesos (solo en un ingreso o una compra). Sensible: solo con accesorios.ver_costos (o
    /// repuestos.ver_costos si el producto es un repuesto).
    /// </summary>
    public decimal? CostoUnitario { get; private set; }

    public Guid? UsuarioId { get; private set; }

    public DateTimeOffset Fecha { get; private set; }

    /// <summary>Cantidad válida para un movimiento: de 1 a <see cref="CantidadMaxima"/>.</summary>
    public static bool CantidadEsValida(int cantidad) => cantidad is > 0 and <= CantidadMaxima;

    /// <summary>
    /// Motivo limpio (null si viene vacío). Devuelve false si falta en un ajuste o no tiene entre 3 y 200 caracteres.
    /// </summary>
    public static bool MotivoEsValido(string tipo, string? motivo)
    {
        var limpio = Producto.Limpiar(motivo);
        if (limpio.Length == 0)
        {
            return !TiposDeMovimientoDeStock.ExigeMotivo(tipo);
        }

        return limpio.Length is >= LargoMinimoMotivo and <= LargoMaximoMotivo;
    }

    /// <summary>
    /// Costo unitario válido: solo en un ingreso o una compra, cero o más, hasta 2 decimales y sin superar el tope de montos.
    /// </summary>
    public static bool CostoUnitarioEsValido(string tipo, decimal? costoUnitario) =>
        costoUnitario is not { } costo
        || (TiposDeMovimientoDeStock.AdmiteCostoUnitario(tipo) && VarianteDeProducto.CostoEsValido(costo));

    internal static void Validar(string tipo, int cantidad, string? motivo, decimal? costoUnitario)
    {
        if (tipo is null || !TiposDeMovimientoDeStock.Catalogo.ContainsKey(tipo))
        {
            throw new ArgumentException("El tipo de movimiento no existe.", nameof(tipo));
        }

        if (!CantidadEsValida(cantidad))
        {
            throw new ArgumentException($"La cantidad va de 1 a {CantidadMaxima}.", nameof(cantidad));
        }

        if (!MotivoEsValido(tipo, motivo))
        {
            throw new ArgumentException(
                $"El motivo tiene que tener entre {LargoMinimoMotivo} y {LargoMaximoMotivo} caracteres (obligatorio en los ajustes).",
                nameof(motivo));
        }

        if (!CostoUnitarioEsValido(tipo, costoUnitario))
        {
            throw new ArgumentException(
                "El costo unitario solo va en un ingreso o una compra, y no puede ser negativo.", nameof(costoUnitario));
        }
    }

    internal static MovimientoDeStock Crear(
        Guid localId,
        Guid productoId,
        Guid varianteId,
        string tipo,
        int cantidad,
        int stockResultante,
        string? motivo,
        decimal? costoUnitario,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        var limpio = Producto.Limpiar(motivo);
        return new MovimientoDeStock
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            ProductoId = productoId,
            VarianteId = varianteId,
            Tipo = tipo,
            Cantidad = cantidad,
            StockResultante = stockResultante,
            Motivo = limpio.Length == 0 ? null : limpio,
            CostoUnitario = costoUnitario,
            UsuarioId = usuarioId,
            Fecha = ahora,
        };
    }
}
