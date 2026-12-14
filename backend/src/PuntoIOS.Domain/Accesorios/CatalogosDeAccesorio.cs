namespace PuntoIOS.Domain.Accesorios;

/// <summary>Catálogo fijo de tipos de accesorio (S23.9). El código viaja en la API; el nombre es el que se muestra.</summary>
public static class TiposDeAccesorio
{
    public const string Cargador = "cargador";
    public const string Cable = "cable";
    public const string Bateria = "bateria";
    public const string Funda = "funda";
    public const string Vidrio = "vidrio";
    public const string Auricular = "auricular";
    public const string Soporte = "soporte";
    public const string Otro = "otro";

    /// <summary>
    /// Repuesto para reparaciones (S29a). Se gestiona como un producto más del panel, pero nunca se ve ni se vende en la
    /// tienda pública, y no exige foto para publicarse.
    /// </summary>
    public const string Repuesto = "repuesto";

    /// <summary>Tipos con su nombre, en el orden en que se muestran.</summary>
    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Cargador] = "Cargador",
        [Cable] = "Cable",
        [Bateria] = "Batería",
        [Funda] = "Funda",
        [Vidrio] = "Vidrio templado",
        [Auricular] = "Auriculares",
        [Soporte] = "Soporte",
        [Otro] = "Otro",
        [Repuesto] = "Repuesto",
    };

    /// <summary>Los repuestos nunca aparecen en la tienda pública (listado, detalle, carrito ni pedidos).</summary>
    public static bool SeVeEnTienda(string codigo) => codigo != Repuesto;

    /// <summary>Publicar exige al menos una foto, salvo para los repuestos (no se muestran en la tienda).</summary>
    public static bool ExigeFotoParaPublicar(string codigo) => codigo != Repuesto;

    public static string Nombre(string codigo) => Catalogo.GetValueOrDefault(codigo, codigo);
}

/// <summary>
/// Estados de un producto de la tienda (S23.9). Todo producto nace en borrador; solo los publicados se ven en la tienda
/// pública. Archivado es terminal.
/// </summary>
public static class EstadosDeProducto
{
    public const string Borrador = "borrador";
    public const string Publicado = "publicado";
    public const string Oculto = "oculto";
    public const string Archivado = "archivado";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Borrador] = "Borrador",
        [Publicado] = "Publicado",
        [Oculto] = "Oculto",
        [Archivado] = "Archivado",
    };

    /// <summary>Estados en los que se pueden editar los datos, las variantes y las fotos (todos menos archivado).</summary>
    public static bool EsEditable(string estado) => estado is Borrador or Publicado or Oculto;

    public static string Nombre(string estado) => Catalogo.GetValueOrDefault(estado, estado);
}

/// <summary>
/// Transiciones manuales: borrador → publicado; publicado ↔ oculto; cualquiera (menos el mismo) → archivado, que es
/// terminal. Todo lo demás se rechaza, incluido quedarse en el mismo estado.
/// </summary>
public static class MaquinaDeEstadosDeProducto
{
    public static readonly IReadOnlyDictionary<string, string[]> Transiciones = new Dictionary<string, string[]>
    {
        [EstadosDeProducto.Borrador] = [EstadosDeProducto.Publicado, EstadosDeProducto.Archivado],
        [EstadosDeProducto.Publicado] = [EstadosDeProducto.Oculto, EstadosDeProducto.Archivado],
        [EstadosDeProducto.Oculto] = [EstadosDeProducto.Publicado, EstadosDeProducto.Archivado],
        [EstadosDeProducto.Archivado] = [],
    };

    public static bool PuedeTransicionar(string desde, string hacia) =>
        Transiciones.TryGetValue(desde, out var permitidos) && permitidos.Contains(hacia);
}

/// <summary>
/// Tipos de movimiento de stock (S23.9). Ingreso (compra o reposición), ajustes con motivo obligatorio y devolución
/// suman o restan según el tipo; la cantidad siempre es positiva. "venta" no se registra a mano: lo registra el sistema al
/// entregar un pedido de la tienda (S23.10). "compra" y "anulacion_compra" los registran las compras a proveedores (S29b).
/// </summary>
public static class TiposDeMovimientoDeStock
{
    public const string Ingreso = "ingreso";
    public const string AjustePositivo = "ajuste_positivo";
    public const string AjusteNegativo = "ajuste_negativo";
    public const string Devolucion = "devolucion";

    /// <summary>Lo registra el sistema al entregar un pedido de la tienda (S23.10), con motivo "Pedido PED-000012".</summary>
    public const string Venta = "venta";

    /// <summary>
    /// Lo registra el sistema al registrar una compra a un proveedor (S29b), con motivo "Compra C-000123" y el costo unitario
    /// de la compra. Suma stock y recalcula el costo promedio de la variante.
    /// </summary>
    public const string Compra = "compra";

    /// <summary>
    /// Lo registra el sistema al anular una compra (S29b), con motivo "Anulación de compra C-000123". Resta lo que la compra
    /// sumó; no recalcula el costo (el costo promedio no se "des-promedia").
    /// </summary>
    public const string AnulacionCompra = "anulacion_compra";

    /// <summary>
    /// Lo registra el sistema al terminar una reparación (S30a): descuenta los repuestos reservados, con motivo
    /// "Orden 1040" y el costo promedio del momento. Resta stock.
    /// </summary>
    public const string ConsumoReparacion = "consumo_reparacion";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Ingreso] = "Ingreso",
        [AjustePositivo] = "Ajuste positivo",
        [AjusteNegativo] = "Ajuste negativo",
        [Devolucion] = "Devolución",
        [Venta] = "Venta",
        [Compra] = "Compra",
        [AnulacionCompra] = "Anulación de compra",
        [ConsumoReparacion] = "Consumo en reparación",
    };

    /// <summary>Tipos que el personal puede registrar a mano (no venta, compra, anulación de compra ni consumo: los registra el sistema).</summary>
    public static readonly IReadOnlySet<string> Manuales =
        new HashSet<string>(StringComparer.Ordinal) { Ingreso, AjustePositivo, AjusteNegativo, Devolucion };

    /// <summary>Restan stock: ajuste negativo, venta, anulación de compra y consumo en reparación.</summary>
    public static bool Resta(string tipo) => tipo is AjusteNegativo or Venta or AnulacionCompra or ConsumoReparacion;

    /// <summary>Los ajustes exigen motivo (3 a 200 caracteres).</summary>
    public static bool ExigeMotivo(string tipo) => tipo is AjustePositivo or AjusteNegativo;

    /// <summary>Solo un ingreso, una compra o un consumo en reparación admiten costo unitario.</summary>
    public static bool AdmiteCostoUnitario(string tipo) => tipo is Ingreso or Compra or ConsumoReparacion;
}

/// <summary>
/// Cómo ve la tienda pública el stock: nunca la cantidad exacta. 0 = sin stock, 1 a <see cref="UmbralUltimasUnidades"/>
/// = últimas unidades, más = disponible.
/// </summary>
public static class DisponibilidadDeAccesorio
{
    public const string Disponible = "disponible";
    public const string UltimasUnidades = "ultimas_unidades";
    public const string SinStock = "sin_stock";

    public const int UmbralUltimasUnidades = 3;

    public static string Calcular(int stock) => stock switch
    {
        <= 0 => SinStock,
        <= UmbralUltimasUnidades => UltimasUnidades,
        _ => Disponible,
    };
}
