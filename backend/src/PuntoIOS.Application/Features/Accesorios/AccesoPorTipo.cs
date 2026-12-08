using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Accesorios;

/// <summary>
/// Sección del panel desde la que se consultan los productos (S29b). Accesorios: todos menos los repuestos (un repuesto
/// pedido por id se ve con repuestos.ver). Repuestos: solo los de tipo repuesto (cualquier otro es inexistente).
/// </summary>
public enum SeccionDeProductos
{
    Accesorios,
    Repuestos,
}

/// <summary>Lo que se quiere hacer con un producto; el permiso que hace falta depende de su tipo (<see cref="AccesoPorTipo"/>).</summary>
public enum AccionSobreProducto
{
    /// <summary>Ver la ficha, las fotos y los movimientos.</summary>
    Ver,

    /// <summary>Alta y edición de datos, estado, variantes y fotos.</summary>
    Gestionar,

    /// <summary>Registrar movimientos de stock a mano.</summary>
    MoverStock,
}

/// <summary>
/// Autorización por tipo de producto (S29b): cada sección es de su rol. Un repuesto pide <c>repuestos.*</c> y
/// <c>accesorios.*</c> ya no alcanza; cualquier otro tipo pide <c>accesorios.*</c> y <c>repuestos.*</c> no alcanza. Los
/// endpoints admiten cualquiera de los dos (política combinada) y el caso de uso decide con el producto en la mano:
/// sin el permiso del tipo responde 403 <c>sin_permiso_repuestos</c> o <c>sin_permiso_accesorios</c>.
/// </summary>
public static class AccesoPorTipo
{
    public const string SinPermisoRepuestos = "sin_permiso_repuestos";
    public const string SinPermisoAccesorios = "sin_permiso_accesorios";

    public static bool EsRepuesto(string tipo) => tipo == TiposDeAccesorio.Repuesto;

    /// <summary>
    /// Permiso que exige la acción sobre un producto de ese tipo. Repuesto: ver → repuestos.ver; gestionar y mover stock →
    /// repuestos.gestionar. Otro: accesorios.ver, accesorios.gestionar y accesorios.stock.
    /// </summary>
    public static string Permiso(string tipo, AccionSobreProducto accion) => (EsRepuesto(tipo), accion) switch
    {
        (true, AccionSobreProducto.Ver) => Permisos.RepuestosVer,
        (true, _) => Permisos.RepuestosGestionar,
        (false, AccionSobreProducto.Ver) => Permisos.AccesoriosVer,
        (false, AccionSobreProducto.Gestionar) => Permisos.AccesoriosGestionar,
        (false, _) => Permisos.AccesoriosStock,
    };

    /// <summary>Permiso para ver y cargar costos de un producto de ese tipo: repuestos.ver_costos o accesorios.ver_costos.</summary>
    public static string PermisoDeCostos(string tipo) =>
        EsRepuesto(tipo) ? Permisos.RepuestosVerCostos : Permisos.AccesoriosVerCostos;

    public static bool Tiene(ICurrentUserAccessor usuarioActual, string permiso) =>
        usuarioActual.GetCurrentUser()?.Permisos?.Contains(permiso) == true;

    public static bool PuedeVerCostos(ICurrentUserAccessor usuarioActual, string tipo) =>
        Tiene(usuarioActual, PermisoDeCostos(tipo));

    /// <summary>Null si quien llama puede hacer la acción sobre un producto de ese tipo; si no, el error 403.</summary>
    public static Error? Exigir(ICurrentUserAccessor usuarioActual, string tipo, AccionSobreProducto accion) =>
        Tiene(usuarioActual, Permiso(tipo, accion)) ? null : SinPermiso(tipo, accion);

    /// <summary>
    /// Si el producto pertenece a la sección: en Repuestos solo los repuestos (cualquier otro se responde como
    /// inexistente); en Accesorios todos (un repuesto queda sujeto a repuestos.ver).
    /// </summary>
    public static bool EsDeLaSeccion(string tipo, SeccionDeProductos seccion) =>
        seccion == SeccionDeProductos.Accesorios || EsRepuesto(tipo);

    /// <summary>Un producto no puede pasar de repuesto a otro tipo ni al revés (cada uno es de su sección).</summary>
    public static bool CambiaDeSeccion(string tipoActual, string tipoNuevo) => EsRepuesto(tipoActual) != EsRepuesto(tipoNuevo);

    public static Error CambioDeTipoNoPermitido() =>
        new(
            TipoError.Conflicto,
            "cambio_de_tipo_no_permitido",
            "Un repuesto no puede pasar a ser accesorio ni un accesorio a ser repuesto: cargalo de nuevo en la otra sección.");

    private static Error SinPermiso(string tipo, AccionSobreProducto accion)
    {
        var que = accion == AccionSobreProducto.Ver ? "ver" : "gestionar";
        return EsRepuesto(tipo)
            ? new Error(TipoError.Prohibido, SinPermisoRepuestos, $"No tenés permiso para {que} repuestos.")
            : new Error(TipoError.Prohibido, SinPermisoAccesorios, $"No tenés permiso para {que} accesorios.");
    }
}
