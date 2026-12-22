namespace PuntoIOS.Domain.Pedidos;

/// <summary>
/// Un celular en venta en el carrito de una cuenta de cliente. Va aparte de los accesorios (<see cref="ItemDeCarrito"/>)
/// porque es una unidad única: una fila por cuenta y celular, sin cantidad. Estar en un carrito no lo reserva: se reserva
/// al confirmar el pedido.
/// </summary>
public sealed class CelularDeCarrito
{
    private CelularDeCarrito()
    {
    }

    public Guid Id { get; private set; }

    public Guid CuentaClienteId { get; private set; }

    public Guid CelularId { get; private set; }

    public DateTimeOffset AgregadoEn { get; private set; }

    public static CelularDeCarrito Crear(Guid cuentaClienteId, Guid celularId, DateTimeOffset ahora) => new()
    {
        Id = Guid.CreateVersion7(),
        CuentaClienteId = cuentaClienteId,
        CelularId = celularId,
        AgregadoEn = ahora,
    };
}
