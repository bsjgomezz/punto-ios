using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Seguridad;

/// <summary>
/// Políticas que no son un permiso del catálogo (las de cada permiso llevan el código del permiso como nombre).
/// </summary>
public static class Politicas
{
    /// <summary>
    /// Política de <c>GET /sesion</c>: exige solamente un Firebase ID Token válido. A diferencia de la política por
    /// defecto, no pide el claim de usuario local: las cuentas de cliente no lo tienen y deben obtener su sesión.
    /// </summary>
    public const string SesionValida = "sesion-valida";

    /// <summary>
    /// Leer un producto por id desde <c>/accesorios</c> (S29b): accesorios.ver o repuestos.ver. El caso de uso exige el del
    /// tipo del producto (un repuesto, repuestos.ver; cualquier otro, accesorios.ver).
    /// </summary>
    public const string ProductosVer = "productos-ver";

    /// <summary>Alta y edición de productos (S29b): accesorios.gestionar o repuestos.gestionar; el caso de uso exige el del tipo.</summary>
    public const string ProductosGestionar = "productos-gestionar";

    /// <summary>Movimientos de stock a mano (S29b): accesorios.stock o repuestos.gestionar; el caso de uso exige el del tipo.</summary>
    public const string ProductosStock = "productos-stock";

    /// <summary>
    /// Alta de un proveedor (S29b): presupuestos.gestionar (el alta rápida desde el presupuesto, como antes) o
    /// compras.gestionar (la pantalla de proveedores).
    /// </summary>
    public const string ProveedoresAlta = "proveedores-alta";

    /// <summary>Testear el equipo de una orden: reparaciones.recepcion (al recibirlo) o reparaciones.trabajo_tecnico.</summary>
    public const string ReparacionesTestear = "reparaciones-testear";

    /// <summary>Permisos que acepta cada política combinada (alcanza con uno).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Combinadas = new Dictionary<string, string[]>
    {
        [ProductosVer] = [Permisos.AccesoriosVer, Permisos.RepuestosVer],
        [ProductosGestionar] = [Permisos.AccesoriosGestionar, Permisos.RepuestosGestionar],
        [ProductosStock] = [Permisos.AccesoriosStock, Permisos.RepuestosGestionar],
        [ProveedoresAlta] = [Permisos.PresupuestosGestionar, Permisos.ComprasGestionar],
        [ReparacionesTestear] = [Permisos.ReparacionesRecepcion, Permisos.ReparacionesTrabajoTecnico],
    };
}
