namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Estados de un celular en venta (SDD §5). Toda ficha nace "borrador". Las transiciones que se pueden hacer a mano están
/// en <see cref="MaquinaDeEstadosDeCelular"/>; "reservado" y "vendido" los pone el sistema con las reservas y ventas
/// (Fase 9, <see cref="ReservaDeCelular"/> y <see cref="VentaDeCelular"/>) y con los pedidos de la tienda, nunca a mano.
/// </summary>
public static class EstadosDeCelular
{
    public const string Borrador = "borrador";
    public const string Disponible = "disponible";

    /// <summary>
    /// Lo pone solo el sistema: al reservar con seña (Fase 9; pasa a oculto al cancelar o vencer la reserva) o al confirmarse
    /// un pedido de la tienda (<see cref="CelularEnVenta.ReservadoPorPedidoId"/>; si se cae, pasa a disponible u oculto).
    /// </summary>
    public const string Reservado = "reservado";

    /// <summary>
    /// Lo pone solo el sistema al vender (Fase 9) o al entregar el pedido. Conserva su historial. Su IMEI deja de contar como
    /// repetido: si vuelve al local (recompra o canje) se carga con una ficha nueva.
    /// </summary>
    public const string Vendido = "vendido";

    /// <summary>
    /// Fuera de la tienda: lo ocultó el personal, o el sistema al caerse la venta (reserva cancelada o vencida, o pedido que
    /// canceló el local).
    /// </summary>
    public const string Oculto = "oculto";

    /// <summary>Fuera de uso. Su IMEI deja de contar como repetido; se puede restaurar a borrador.</summary>
    public const string Archivado = "archivado";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Borrador] = "Borrador",
        [Disponible] = "Disponible",
        [Reservado] = "Reservado",
        [Vendido] = "Vendido",
        [Oculto] = "Oculto",
        [Archivado] = "Archivado",
    };

    /// <summary>Estados en los que se pueden editar los datos y las fotos de la ficha.</summary>
    public static bool EsEditable(string estado) => estado is Borrador or Disponible or Oculto;

    /// <summary>Estados en los que se pueden cambiar el costo de compra y los gastos: todos menos vendido y archivado.</summary>
    public static bool AdmiteCambiosDeCostos(string estado) => estado is not (Vendido or Archivado);

    /// <summary>Estados en los que el celular tiene que tener precio de venta (publicado o reservado).</summary>
    public static bool ExigePrecio(string estado) => estado is Disponible or Reservado;

    /// <summary>
    /// Estados que se muestran en el catálogo público (S23): publicado (disponible) y reservado. Nunca borrador, oculto,
    /// vendido ni archivado.
    /// </summary>
    public static bool EsVisibleEnCatalogo(string estado) => estado is Disponible or Reservado;
}

/// <summary>Escala fija del estado físico del equipo (obligatorio en la ficha).</summary>
public static class EstadosFisicos
{
    public const string Sellado = "sellado";
    public const string Excelente = "excelente";
    public const string MuyBueno = "muy_bueno";
    public const string Bueno = "bueno";
    public const string ConDetalles = "con_detalles";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Sellado] = "Sellado",
        [Excelente] = "Excelente",
        [MuyBueno] = "Muy bueno",
        [Bueno] = "Bueno",
        [ConDetalles] = "Con detalles",
    };
}

/// <summary>Accesorios que pueden venir con el celular (catálogo fijo; lo demás va en "otros accesorios").</summary>
public static class AccesoriosDeCelular
{
    public const string Caja = "caja";
    public const string Cargador = "cargador";
    public const string Cable = "cable";
    public const string Funda = "funda";
    public const string VidrioTemplado = "vidrio_templado";
    public const string Auriculares = "auriculares";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Caja] = "Caja",
        [Cargador] = "Cargador",
        [Cable] = "Cable",
        [Funda] = "Funda",
        [VidrioTemplado] = "Vidrio templado",
        [Auriculares] = "Auriculares",
    };
}

/// <summary>
/// Transiciones que el personal puede hacer a mano (S21). Todo lo que no figura acá se rechaza, incluido quedarse en el
/// mismo estado. Hacia o desde "reservado" y "vendido" no hay transiciones manuales: las hace el sistema (Fase 9) al
/// reservar (disponible → reservado), cancelar o vencer la reserva (reservado → oculto) y vender (disponible o
/// reservado → vendido), con <see cref="ReservaDeCelular"/> y <see cref="VentaDeCelular"/>. Un pedido de la tienda también
/// reserva, libera (reservado → disponible si lo canceló el cliente o venció; → oculto si lo canceló el local) y vende.
/// </summary>
public static class MaquinaDeEstadosDeCelular
{
    public static readonly IReadOnlyDictionary<string, string[]> TransicionesManuales = new Dictionary<string, string[]>
    {
        [EstadosDeCelular.Borrador] = [EstadosDeCelular.Disponible, EstadosDeCelular.Archivado],
        [EstadosDeCelular.Disponible] = [EstadosDeCelular.Oculto, EstadosDeCelular.Borrador],
        [EstadosDeCelular.Oculto] = [EstadosDeCelular.Disponible, EstadosDeCelular.Archivado],
        [EstadosDeCelular.Archivado] = [EstadosDeCelular.Borrador],
        [EstadosDeCelular.Reservado] = [],
        [EstadosDeCelular.Vendido] = [],
    };

    public static bool PuedeTransicionar(string desde, string hacia) =>
        TransicionesManuales.TryGetValue(desde, out var permitidos) && permitidos.Contains(hacia);

    /// <summary>Estados a los que se puede pasar a mano desde <paramref name="desde"/> (vacío si no hay ninguno).</summary>
    public static IReadOnlyList<string> SiguientesEstados(string desde) =>
        TransicionesManuales.TryGetValue(desde, out var permitidos) ? permitidos : [];
}
