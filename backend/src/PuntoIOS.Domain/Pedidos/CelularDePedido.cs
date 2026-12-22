using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Domain.Pedidos;

/// <summary>
/// Un iPhone (o cualquier celular en venta) del pedido: copia del equipo, su portada y el precio al momento de pedir. No
/// cambia después aunque la ficha cambie. Es una unidad única: no lleva cantidad.
/// <para>
/// No tiene IMEI, número de serie, costo ni ganancia a propósito: esta copia viaja al cliente y se guarda en el JSON del
/// pedido. El costo se copia recién al entregar, solo en la venta (<see cref="VentaDeCelular"/>).
/// </para>
/// </summary>
public sealed record CelularDePedido(
    Guid CelularId,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    Guid? FotoId,
    decimal Precio)
{
    /// <summary>
    /// Copia de la ficha con su precio de venta actual. <paramref name="fotoId"/>: la portada, si tiene. Lanza
    /// <see cref="ArgumentException"/> si el celular no tiene precio.
    /// </summary>
    public static CelularDePedido Desde(CelularEnVenta celular, Guid? fotoId)
    {
        ArgumentNullException.ThrowIfNull(celular);
        if (celular.PrecioVenta is not { } precio)
        {
            throw new ArgumentException("El celular no tiene precio de venta.", nameof(celular));
        }

        return new CelularDePedido(
            celular.Id, celular.Marca, celular.Modelo, celular.Almacenamiento, celular.Color, fotoId, precio);
    }
}
