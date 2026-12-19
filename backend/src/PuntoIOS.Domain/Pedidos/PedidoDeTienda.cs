using System.Globalization;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Domain.Pedidos;

/// <summary>
/// Un ítem del pedido: copia (snapshot) del producto, la variante y el precio al momento de pedir. No cambia después
/// aunque el accesorio cambie de nombre o de precio. <c>Subtotal</c> = precio unitario × cantidad.
/// <para>
/// <c>CostoUnitario</c>: copia del costo de la variante (el costo promedio del inventario, S29b) en el momento de entregar,
/// que es cuando se descuenta el stock y se reconoce la venta (ADR-0002). Null mientras no se entregó o si la variante no
/// tenía costo. Es interno: nunca viaja en los DTOs del pedido. En pedidos entregados antes de la migración
/// <c>CostoEnLineasDeVenta</c> se rellenó con el costo de la variante al migrar (aproximado) o quedó null si no tenía.
/// </para>
/// </summary>
public sealed record ItemDePedido(
    Guid VarianteId,
    Guid ProductoId,
    string ProductoNombre,
    string VarianteNombre,
    decimal PrecioUnitario,
    int Cantidad,
    decimal Subtotal,
    decimal? CostoUnitario = null)
{
    public static ItemDePedido Crear(
        Guid varianteId, Guid productoId, string productoNombre, string varianteNombre, decimal precioUnitario, int cantidad) =>
        new(varianteId, productoId, productoNombre, varianteNombre, precioUnitario, cantidad, precioUnitario * cantidad);
}

/// <summary>
/// Pedido de la tienda de accesorios (S23.10), por local. Lo hace una cuenta de cliente con su carrito; no se paga online
/// (el pago y la entrega se coordinan por WhatsApp). Al crearlo se reserva el stock de cada variante; entregarlo registra
/// las ventas; cancelarlo (el cliente, el local o el vencimiento de la reserva) libera lo reservado. Los datos del cliente
/// y los precios son una copia del momento en que se pidió.
/// <para>
/// Estados: pendiente → preparado → entregado; pendiente → entregado (venta directa); pendiente/preparado → cancelado
/// (<see cref="MaquinaDeEstadosDePedido"/>). Un pendiente vence en <see cref="VenceEn"/>; un preparado no vence.
/// </para>
/// </summary>
public sealed class PedidoDeTienda
{
    public const string PrefijoNumero = "PED-";
    public const int LargoMaximoNumero = 20;
    public const int MinimoItems = 1;
    public const int MaximoItems = 20;
    public const int CantidadMinimaPorItem = 1;
    public const int CantidadMaximaPorItem = 10;
    public const int LargoMinimoDireccion = 5;
    public const int LargoMaximoDireccion = 200;
    public const int LargoMaximoNota = 500;
    public const int LargoMinimoMotivo = 3;
    public const int LargoMaximoMotivo = 200;

    /// <summary>Nombre y apellido de la cuenta (100 + 1 + 60) con margen.</summary>
    public const int LargoMaximoNombreCliente = 170;

    /// <summary>Largo de la columna de búsqueda del panel (número, nombre y teléfono normalizados).</summary>
    public const int LargoMaximoTextoBusqueda = 400;

    /// <summary>Pedidos activos (pendientes o preparados) que puede tener una cuenta a la vez.</summary>
    public const int MaximoActivosPorCuenta = 3;

    /// <summary>Horas de reserva por defecto (configurable en <c>Pedidos:HorasDeReserva</c>).</summary>
    public const int HorasDeReservaPorDefecto = 48;

    /// <summary>Motivo que queda cuando el vigilante cancela un pedido vencido.</summary>
    public const string MotivoVencimiento = "Venció la reserva";

    /// <summary>Tope del total: numeric(12,2).</summary>
    public const decimal TotalMaximo = 9_999_999_999.99m;

    private PedidoDeTienda()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>"PED-000012": prefijo y 6 dígitos de la secuencia; único por local.</summary>
    public string Numero { get; private set; } = string.Empty;

    public Guid CuentaClienteId { get; private set; }

    /// <summary>Ficha de cliente vinculada a la cuenta al momento de pedir (puede no haber).</summary>
    public Guid? ClienteId { get; private set; }

    public string NombreCliente { get; private set; } = string.Empty;

    public string TelefonoCliente { get; private set; } = string.Empty;

    public string? LocalidadCliente { get; private set; }

    /// <summary>Código del catálogo de provincias (copia del perfil).</summary>
    public string? ProvinciaCliente { get; private set; }

    /// <summary>Código de <see cref="TiposDeEntrega"/>.</summary>
    public string Entrega { get; private set; } = TiposDeEntrega.Retiro;

    /// <summary>Solo con envío (5 a 200 caracteres); null con retiro.</summary>
    public string? Direccion { get; private set; }

    public string? Nota { get; private set; }

    /// <summary>Código de <see cref="EstadosDePedido"/>.</summary>
    public string Estado { get; private set; } = EstadosDePedido.Pendiente;

    /// <summary>Suma de los subtotales, en pesos.</summary>
    public decimal Total { get; private set; }

    public List<ItemDePedido> Items { get; private set; } = [];

    /// <summary>Número, nombre y teléfono (también solo sus dígitos) en minúsculas y sin tildes, para buscar en el panel.</summary>
    public string TextoBusqueda { get; private set; } = string.Empty;

    public DateTimeOffset CreadoEn { get; private set; }

    /// <summary>Hasta cuándo dura la reserva de un pedido pendiente.</summary>
    public DateTimeOffset VenceEn { get; private set; }

    public DateTimeOffset? PreparadoEn { get; private set; }

    public Guid? PreparadoPorUsuarioId { get; private set; }

    public DateTimeOffset? EntregadoEn { get; private set; }

    public Guid? EntregadoPorUsuarioId { get; private set; }

    public DateTimeOffset? CanceladoEn { get; private set; }

    /// <summary>Código de <see cref="OrigenesDeCancelacion"/>, o null si no está cancelado.</summary>
    public string? CanceladoPor { get; private set; }

    public Guid? CanceladoPorUsuarioId { get; private set; }

    public string? MotivoCancelacion { get; private set; }

    public bool EstaActivo => EstadosDePedido.EsActivo(Estado);

    public int CantidadDeUnidades => Items.Sum(i => i.Cantidad);

    /// <summary>"PED-000012" a partir del número de la secuencia.</summary>
    public static string NumeroGenerado(long numero) =>
        PrefijoNumero + numero.ToString("D6", CultureInfo.InvariantCulture);

    /// <summary>
    /// Campos del perfil que faltan para poder pedir (<c>nombre</c>, <c>telefono</c>, en ese orden); vacía si está completo.
    /// </summary>
    public static IReadOnlyList<string> CamposFaltantesDelPerfil(CuentaCliente cuenta)
    {
        var faltan = new List<string>();
        if (string.IsNullOrWhiteSpace(cuenta.Nombre))
        {
            faltan.Add(CamposDelPerfil.Nombre);
        }

        if (string.IsNullOrWhiteSpace(cuenta.Telefono))
        {
            faltan.Add(CamposDelPerfil.Telefono);
        }

        return faltan;
    }

    public static bool EntregaEsValida(string? entrega) => entrega is not null && TiposDeEntrega.Catalogo.ContainsKey(entrega);

    /// <summary>Dirección limpia (sin espacios de más) o null si viene vacía.</summary>
    public static string? NormalizarTexto(string? texto)
    {
        var limpio = Producto.Limpiar(texto);
        return limpio.Length == 0 ? null : limpio;
    }

    /// <summary>Con envío la dirección es obligatoria (5 a 200 caracteres); con retiro no se mira (se descarta).</summary>
    public static bool DireccionEsValida(string entrega, string? direccion)
    {
        if (entrega != TiposDeEntrega.Envio)
        {
            return true;
        }

        var limpia = NormalizarTexto(direccion);
        return limpia is not null && limpia.Length is >= LargoMinimoDireccion and <= LargoMaximoDireccion;
    }

    /// <summary>La nota es opcional; recortada, hasta 500 caracteres (conserva sus renglones).</summary>
    public static bool NotaEsValida(string? nota) => (nota?.Trim().Length ?? 0) <= LargoMaximoNota;

    /// <summary>
    /// Motivo de cancelación: el local lo escribe siempre (3 a 200 caracteres); el del cliente es opcional (hasta 200).
    /// </summary>
    public static bool MotivoEsValido(string origen, string? motivo)
    {
        var limpio = NormalizarTexto(motivo);
        if (origen == OrigenesDeCancelacion.Local)
        {
            return limpio is not null && limpio.Length is >= LargoMinimoMotivo and <= LargoMaximoMotivo;
        }

        return (limpio?.Length ?? 0) <= LargoMaximoMotivo;
    }

    /// <summary>
    /// Crea el pedido pendiente con la copia del perfil de la cuenta y de los ítems (el caso de uso ya reservó el stock).
    /// Lanza <see cref="ArgumentException"/> si algún dato no es válido (perfil incompleto, entrega, dirección, nota o
    /// ítems: de 1 a 20, sin repetir variante, cantidades de 1 a 10, precios positivos y subtotales coherentes).
    /// </summary>
    public static PedidoDeTienda Crear(
        Guid localId,
        long numero,
        CuentaCliente cuenta,
        string entrega,
        string? direccion,
        string? nota,
        IReadOnlyList<ItemDePedido> items,
        DateTimeOffset ahora,
        int horasDeReserva)
    {
        ArgumentNullException.ThrowIfNull(cuenta);
        ArgumentNullException.ThrowIfNull(items);
        if (CamposFaltantesDelPerfil(cuenta).Count > 0)
        {
            throw new ArgumentException("Para pedir hace falta el nombre y el teléfono en el perfil.", nameof(cuenta));
        }

        if (!EntregaEsValida(entrega))
        {
            throw new ArgumentException("La forma de entrega no existe.", nameof(entrega));
        }

        if (!DireccionEsValida(entrega, direccion))
        {
            throw new ArgumentException(
                $"Con envío, la dirección tiene que tener entre {LargoMinimoDireccion} y {LargoMaximoDireccion} caracteres.",
                nameof(direccion));
        }

        if (!NotaEsValida(nota))
        {
            throw new ArgumentException($"La nota admite hasta {LargoMaximoNota} caracteres.", nameof(nota));
        }

        if (horasDeReserva < 1)
        {
            throw new ArgumentException("La reserva tiene que durar al menos una hora.", nameof(horasDeReserva));
        }

        ValidarItems(items);
        var total = items.Sum(i => i.Subtotal);
        if (total > TotalMaximo)
        {
            throw new ArgumentException("El total del pedido es demasiado grande.", nameof(items));
        }

        var nombre = Producto.Limpiar($"{cuenta.Nombre} {cuenta.Apellido}");
        if (nombre.Length > LargoMaximoNombreCliente)
        {
            nombre = nombre[..LargoMaximoNombreCliente].TrimEnd();
        }

        var telefono = cuenta.Telefono!.Trim();
        var pedido = new PedidoDeTienda
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Numero = NumeroGenerado(numero),
            CuentaClienteId = cuenta.Id,
            ClienteId = cuenta.ClienteId,
            NombreCliente = nombre,
            TelefonoCliente = telefono,
            LocalidadCliente = NormalizarTexto(cuenta.Localidad),
            ProvinciaCliente = cuenta.Provincia,
            Entrega = entrega,
            Direccion = entrega == TiposDeEntrega.Envio ? NormalizarTexto(direccion) : null,
            Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim(),
            Estado = EstadosDePedido.Pendiente,
            Total = total,
            Items = items.ToList(),
            CreadoEn = ahora,
            VenceEn = ahora.AddHours(horasDeReserva),
        };
        pedido.TextoBusqueda = ArmarTextoBusqueda(pedido.Numero, nombre, telefono);
        return pedido;
    }

    /// <summary>El pedido pendiente ya pasó su vencimiento (un preparado nunca vence).</summary>
    public bool Vencido(DateTimeOffset ahora) => Estado == EstadosDePedido.Pendiente && ahora >= VenceEn;

    /// <summary>El local lo separó: pendiente → preparado. Lanza <see cref="InvalidOperationException"/> desde otro estado.</summary>
    public void Preparar(Guid? usuarioId, DateTimeOffset ahora)
    {
        ExigirTransicion(EstadosDePedido.Preparado);
        Estado = EstadosDePedido.Preparado;
        PreparadoEn = ahora;
        PreparadoPorUsuarioId = usuarioId;
    }

    /// <summary>
    /// Se entregó (pendiente o preparado → entregado). El caso de uso libera la reserva y registra las ventas en la misma
    /// transacción. <paramref name="costoUnitarioPorVariante"/>: el costo de cada variante en ese momento (con las filas
    /// bloqueadas), que queda copiado en su ítem (null o ausente = sin costo registrado). Lanza
    /// <see cref="InvalidOperationException"/> desde otro estado y <see cref="ArgumentException"/> si un costo no es válido.
    /// </summary>
    public void Entregar(
        Guid? usuarioId, DateTimeOffset ahora, IReadOnlyDictionary<Guid, decimal?>? costoUnitarioPorVariante = null)
    {
        ExigirTransicion(EstadosDePedido.Entregado);
        if (costoUnitarioPorVariante is not null)
        {
            if (costoUnitarioPorVariante.Values.Any(c => c is { } costo && !VarianteDeProducto.CostoEsValido(costo)))
            {
                throw new ArgumentException("El costo de un ítem no es válido.", nameof(costoUnitarioPorVariante));
            }

            Items = Items
                .Select(i => i with { CostoUnitario = costoUnitarioPorVariante.GetValueOrDefault(i.VarianteId) })
                .ToList();
        }

        Estado = EstadosDePedido.Entregado;
        EntregadoEn = ahora;
        EntregadoPorUsuarioId = usuarioId;
    }

    /// <summary>
    /// Cancela el pedido (el caso de uso libera la reserva). El cliente y el vencimiento solo cancelan un pendiente; el
    /// local, un pendiente o un preparado, siempre con motivo (3 a 200). Lanza <see cref="InvalidOperationException"/>
    /// si no se puede desde el estado actual y <see cref="ArgumentException"/> si el origen o el motivo no son válidos.
    /// </summary>
    public void Cancelar(string origen, string? motivo, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (origen is null || !OrigenesDeCancelacion.Todos.Contains(origen))
        {
            throw new ArgumentException("El origen de la cancelación no existe.", nameof(origen));
        }

        ExigirTransicion(EstadosDePedido.Cancelado);
        if (origen != OrigenesDeCancelacion.Local && Estado != EstadosDePedido.Pendiente)
        {
            throw new InvalidOperationException("Solo se puede cancelar así un pedido pendiente.");
        }

        if (!MotivoEsValido(origen, motivo))
        {
            throw new ArgumentException(
                $"El motivo tiene que tener entre {LargoMinimoMotivo} y {LargoMaximoMotivo} caracteres.", nameof(motivo));
        }

        Estado = EstadosDePedido.Cancelado;
        CanceladoEn = ahora;
        CanceladoPor = origen;
        CanceladoPorUsuarioId = usuarioId;
        MotivoCancelacion = NormalizarTexto(motivo);
    }

    /// <summary>
    /// El vigilante cancela un pendiente vencido con el motivo <see cref="MotivoVencimiento"/>. Lanza
    /// <see cref="InvalidOperationException"/> si no está pendiente o todavía no venció.
    /// </summary>
    public void Vencer(DateTimeOffset ahora)
    {
        if (!Vencido(ahora))
        {
            throw new InvalidOperationException("El pedido no está vencido.");
        }

        Cancelar(OrigenesDeCancelacion.Vencimiento, MotivoVencimiento, null, ahora);
    }

    private void ExigirTransicion(string hacia)
    {
        if (!MaquinaDeEstadosDePedido.PuedeTransicionar(Estado, hacia))
        {
            throw new InvalidOperationException($"Un pedido {EstadosDePedido.Nombre(Estado).ToLowerInvariant()} no puede pasar a \"{hacia}\".");
        }
    }

    private static void ValidarItems(IReadOnlyList<ItemDePedido> items)
    {
        if (items.Count is < MinimoItems or > MaximoItems)
        {
            throw new ArgumentException($"Un pedido lleva de {MinimoItems} a {MaximoItems} ítems.", nameof(items));
        }

        if (items.Select(i => i.VarianteId).Distinct().Count() != items.Count)
        {
            throw new ArgumentException("Un pedido no puede repetir una variante.", nameof(items));
        }

        foreach (var item in items)
        {
            if (item.Cantidad is < CantidadMinimaPorItem or > CantidadMaximaPorItem)
            {
                throw new ArgumentException(
                    $"La cantidad de cada ítem va de {CantidadMinimaPorItem} a {CantidadMaximaPorItem}.", nameof(items));
            }

            if (!VarianteDeProducto.PrecioEsValido(item.PrecioUnitario) || item.Subtotal != item.PrecioUnitario * item.Cantidad)
            {
                throw new ArgumentException("El precio de un ítem no es válido.", nameof(items));
            }

            if (string.IsNullOrWhiteSpace(item.ProductoNombre) || string.IsNullOrWhiteSpace(item.VarianteNombre))
            {
                throw new ArgumentException("Cada ítem lleva el nombre del producto y de la variante.", nameof(items));
            }
        }
    }

    private static string ArmarTextoBusqueda(string numero, string nombre, string telefono)
    {
        var digitos = new string(telefono.Where(char.IsAsciiDigit).ToArray());
        var texto = Producto.NormalizarParaBusqueda($"{numero} {nombre} {telefono} {digitos}");
        return texto.Length <= LargoMaximoTextoBusqueda ? texto : texto[..LargoMaximoTextoBusqueda];
    }
}
