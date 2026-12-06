namespace PuntoIOS.Domain.Pedidos;

/// <summary>
/// Una variante en el carrito de una cuenta de cliente (S23.10): el carrito con sesión vive en el servidor, así se ve igual
/// en el celular y en la compu. Una fila por variante (índice único por cuenta y variante), con cantidad de 1 a
/// <see cref="CantidadMaxima"/> y a lo sumo <see cref="MaximoItems"/> variantes por cuenta. Al pasar el carrito a pedido
/// se vacía.
/// </summary>
public sealed class ItemDeCarrito
{
    public const int CantidadMaxima = PedidoDeTienda.CantidadMaximaPorItem;

    public const int MaximoItems = PedidoDeTienda.MaximoItems;

    private ItemDeCarrito()
    {
    }

    public Guid Id { get; private set; }

    public Guid CuentaClienteId { get; private set; }

    public Guid VarianteId { get; private set; }

    public int Cantidad { get; private set; }

    public DateTimeOffset AgregadoEn { get; private set; }

    /// <summary>Lleva la cantidad al rango 1 a <see cref="CantidadMaxima"/> (el carrito recorta, no falla).</summary>
    public static int Recortar(int cantidad) => Math.Clamp(cantidad, 1, CantidadMaxima);

    /// <summary>Lanza <see cref="ArgumentException"/> si la cantidad no va de 1 a <see cref="CantidadMaxima"/>.</summary>
    public static ItemDeCarrito Crear(Guid cuentaClienteId, Guid varianteId, int cantidad, DateTimeOffset ahora)
    {
        Validar(cantidad);
        return new ItemDeCarrito
        {
            Id = Guid.CreateVersion7(),
            CuentaClienteId = cuentaClienteId,
            VarianteId = varianteId,
            Cantidad = cantidad,
            AgregadoEn = ahora,
        };
    }

    /// <summary>Lanza <see cref="ArgumentException"/> si la cantidad no va de 1 a <see cref="CantidadMaxima"/>.</summary>
    public void CambiarCantidad(int cantidad)
    {
        Validar(cantidad);
        Cantidad = cantidad;
    }

    private static void Validar(int cantidad)
    {
        if (cantidad is < 1 or > CantidadMaxima)
        {
            throw new ArgumentException($"La cantidad va de 1 a {CantidadMaxima}.", nameof(cantidad));
        }
    }
}
