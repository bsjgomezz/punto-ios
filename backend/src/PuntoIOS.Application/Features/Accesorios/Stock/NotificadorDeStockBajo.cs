using System.Globalization;
using PuntoIOS.Application.Features.Notificaciones.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Application.Features.Accesorios.Stock;

/// <summary>
/// Aviso interno de stock bajo (S23.9): una notificación a cada usuario activo con <see cref="Permiso"/>, cuando una
/// variante cruza hacia abajo su stock mínimo (la regla de "una vez por cruce" es del dominio:
/// <see cref="VarianteDeProducto.RegistrarMovimiento"/>). Incluye a quien registró el movimiento: es un aviso para
/// reponer, no el eco de una acción. NO guarda: el caso de uso lo llama antes de su <c>GuardarCambiosAsync</c>, así el
/// aviso se confirma en la misma transacción que el movimiento.
/// </summary>
public sealed class NotificadorDeStockBajo(INotificacionRepositorio notificaciones, IDestinatariosDeNotificaciones destinatarios)
{
    public const string Permiso = Permisos.AccesoriosGestionar;

    /// <summary>Ruta del frontend con la ficha del accesorio.</summary>
    public static string Enlace(Guid productoId) => $"/accesorios/{productoId}";

    /// <summary>Agrega los avisos y devuelve a cuántos usuarios avisó.</summary>
    public async Task<int> StockBajoAsync(
        Producto producto, VarianteDeProducto variante, DateTimeOffset ahora, CancellationToken ct)
    {
        var ids = (await destinatarios.UsuariosConPermisoAsync(Permiso, ct)).Distinct().ToList();
        var stock = variante.StockActual.ToString(CultureInfo.InvariantCulture);
        var minimo = variante.StockMinimo.ToString(CultureInfo.InvariantCulture);
        foreach (var id in ids)
        {
            notificaciones.Agregar(Notificacion.Crear(
                producto.LocalId,
                id,
                TiposDeNotificacion.StockBajo,
                $"Stock bajo: {producto.Nombre} ({variante.Nombre})",
                $"Quedan {stock} de {producto.Nombre} ({variante.Nombre}, SKU {variante.Sku}); el mínimo es {minimo}. Conviene reponer.",
                Enlace(producto.Id),
                producto.Id,
                ahora));
        }

        return ids.Count;
    }
}
