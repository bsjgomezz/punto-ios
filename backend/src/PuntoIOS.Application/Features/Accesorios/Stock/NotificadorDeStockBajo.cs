using System.Globalization;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Application.Features.Accesorios.Stock;

/// <summary>
/// Aviso interno de stock bajo (S23.9): una notificación a cada usuario activo con <see cref="Permiso"/> (con
/// <see cref="PermisoRepuestos"/> si el producto es un repuesto, S29b), cuando una
/// variante cruza hacia abajo su stock mínimo (la regla de "una vez por cruce" es del dominio:
/// <see cref="VarianteDeProducto.RegistrarMovimiento"/>). Incluye a quien registró el movimiento: es un aviso para
/// reponer, no el eco de una acción. El número del mínimo solo lo lee quien lo configura (accesorios.stock_minimo), como en la
/// ficha. NO guarda: el caso de uso lo llama antes de su <c>GuardarCambiosAsync</c>, así el
/// aviso se confirma en la misma transacción que el movimiento.
/// </summary>
public sealed class NotificadorDeStockBajo(INotificacionRepositorio notificaciones, IDestinatariosDeNotificaciones destinatarios)
{
    public const string Permiso = Permisos.AccesoriosGestionar;

    /// <summary>Permiso de quienes reciben el aviso de un repuesto (S29b): cada sección es de su rol.</summary>
    public const string PermisoRepuestos = Permisos.RepuestosGestionar;

    /// <summary>Ruta del frontend con la ficha del accesorio.</summary>
    public static string Enlace(Guid productoId) => $"/accesorios/{productoId}";

    /// <summary>Ruta del frontend con la ficha del repuesto (sección Repuestos, S29b).</summary>
    public static string EnlaceRepuesto(Guid productoId) => $"/repuestos/{productoId}";

    /// <summary>Agrega los avisos y devuelve a cuántos usuarios avisó.</summary>
    public async Task<int> StockBajoAsync(
        Producto producto, VarianteDeProducto variante, DateTimeOffset ahora, CancellationToken ct)
    {
        var esRepuesto = producto.Tipo == TiposDeAccesorio.Repuesto;
        var ids = (await destinatarios.UsuariosConPermisoAsync(esRepuesto ? PermisoRepuestos : Permiso, ct)).Distinct().ToList();
        var stock = variante.StockActual.ToString(CultureInfo.InvariantCulture);
        var minimo = variante.StockMinimo.ToString(CultureInfo.InvariantCulture);
        var venElMinimo = (await destinatarios.UsuariosConPermisoAsync(Permisos.AccesoriosStockMinimo, ct)).ToHashSet();
        foreach (var id in ids)
        {
            notificaciones.Agregar(Notificacion.Crear(
                producto.LocalId,
                id,
                TiposDeNotificacion.StockBajo,
                $"Stock bajo: {producto.Nombre} ({variante.Nombre})",
                $"Quedan {stock} de {producto.Nombre} ({variante.Nombre}, SKU {variante.Sku}){(venElMinimo.Contains(id) ? $"; el mínimo es {minimo}" : string.Empty)}. Conviene reponer.",
                esRepuesto ? EnlaceRepuesto(producto.Id) : Enlace(producto.Id),
                producto.Id,
                ahora));
        }

        return ids.Count;
    }
}
