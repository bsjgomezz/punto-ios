using System.Globalization;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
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
/// Comprobante de una transferencia que subió el cliente. El archivo vive en el almacén en <see cref="Ruta"/>, que genera
/// siempre el sistema. <c>Estado</c> es un código de <see cref="EstadosDeComprobante"/>; el motivo es solo del rechazo.
/// </summary>
public sealed record ComprobanteDePago(
    Guid Id,
    string Ruta,
    string TipoContenido,
    long Tamano,
    DateTimeOffset SubidoEn,
    string Estado,
    string? MotivoRechazo = null,
    DateTimeOffset? RevisadoEn = null,
    Guid? RevisadoPorUsuarioId = null)
{
    private static readonly IReadOnlyDictionary<string, string> TipoContenidoPorExtension = new Dictionary<string, string>
    {
        ["jpg"] = "image/jpeg",
        ["png"] = "image/png",
        ["webp"] = "image/webp",
        ["pdf"] = "application/pdf",
    };

    /// <summary>
    /// Comprobante nuevo, pendiente de revisión (el caso de uso ya reconoció el formato por su contenido). Lanza
    /// <see cref="ArgumentException"/> si no es JPG, PNG, WebP o PDF, está vacío o pesa más de 10 MB.
    /// </summary>
    public static ComprobanteDePago Registrar(
        Guid pedidoId, string extension, string tipoContenido, long tamano, DateTimeOffset ahora)
    {
        if (extension is null
            || !TipoContenidoPorExtension.TryGetValue(extension, out var esperado)
            || tipoContenido != esperado)
        {
            throw new ArgumentException("El comprobante tiene que ser JPG, PNG, WebP o PDF.", nameof(extension));
        }

        if (tamano is <= 0 or > PedidoDeTienda.TamanoMaximoComprobanteBytes)
        {
            throw new ArgumentException("El comprobante puede pesar hasta 10 MB.", nameof(tamano));
        }

        var id = Guid.CreateVersion7();
        return new ComprobanteDePago(
            id, $"pedidos/{pedidoId}/comprobantes/{id}.{extension}", tipoContenido, tamano, ahora, EstadosDeComprobante.Pendiente);
    }
}

/// <summary>
/// Pedido de la tienda (S23.10), por local: accesorios (<see cref="Items"/>), iPhones (<see cref="Celulares"/>) o los dos.
/// Lo hace una cuenta de cliente con su carrito; el pago se coordina por WhatsApp o se hace por transferencia (el cliente
/// sube el comprobante y el local lo revisa). Al crearlo se reserva el stock de cada variante y cada celular; entregarlo
/// registra las ventas; cancelarlo (el cliente, el local o el vencimiento de la reserva) libera lo reservado. Los datos del cliente
/// y los precios son una copia del momento en que se pidió.
/// <para>
/// Estados: pendiente → preparado → entregado; pendiente → entregado (venta directa); pendiente/preparado → cancelado
/// (<see cref="MaquinaDeEstadosDePedido"/>). Un pendiente vence en <see cref="VenceEn"/>; un preparado no vence.
/// </para>
/// <para>
/// El pago (<see cref="EstadosDePago"/>) va aparte del estado del pedido: con el pago informado o pagado un pendiente no
/// vence, y rechazar un comprobante deja al menos <see cref="HorasParaSubirOtroComprobante"/> horas. Nada queda pagado sin que alguien del local lo confirme.
/// </para>
/// <para>
/// Un comprobante que nadie revisa no aparta los iPhones para siempre: primero se le recuerda al local
/// (<see cref="AnotarRecordatorio"/>) y bastante después los iPhones de un pendiente vuelven a la venta
/// (<see cref="LiberarCelulares"/>). El pedido sigue igual, con el comprobante por revisar; al revisarlo se intenta apartarlos
/// otra vez (<see cref="VolverAApartar"/>) y los que ya no estén quedan en <see cref="CelularesSinApartar"/>.
/// </para>
/// </summary>
public sealed class PedidoDeTienda
{
    public const string PrefijoNumero = "PED-";
    public const int LargoMaximoNumero = 20;

    /// <summary>Líneas de un pedido como mínimo, sumando accesorios y celulares.</summary>
    public const int MinimoItems = 1;

    /// <summary>Líneas de un pedido como máximo, sumando accesorios y celulares.</summary>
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

    /// <summary>Celulares reservados sin pagar que puede tener una cuenta a la vez, sumando todos sus pedidos activos.</summary>
    public const int MaximoCelularesSinPagarPorCuenta = 2;

    /// <summary>Horas de reserva por defecto (configurable en <c>Pedidos:HorasDeReserva</c>).</summary>
    public const int HorasDeReservaPorDefecto = 12;

    /// <summary>Horas que le quedan como mínimo al cliente para subir otro comprobante después de un rechazo.</summary>
    public const int HorasParaSubirOtroComprobante = 2;

    /// <summary>Horas sin revisar el último comprobante hasta recordárselo al local (<c>Pedidos:HorasParaRecordarComprobante</c>).</summary>
    public const int HorasParaRecordarComprobantePorDefecto = 24;

    /// <summary>
    /// Horas desde ese recordatorio hasta que los iPhones de un pendiente vuelven a la venta
    /// (<c>Pedidos:HorasParaLiberarCelulares</c>).
    /// </summary>
    public const int HorasParaLiberarCelularesPorDefecto = 48;

    public const long TamanoMaximoComprobanteBytes = 10 * 1024 * 1024;

    /// <summary>Comprobantes que admite un pedido, contando los rechazados (se guardan todos).</summary>
    public const int MaximoComprobantes = 10;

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

    /// <summary>Suma de los subtotales de los accesorios y los precios de los celulares, en pesos.</summary>
    public decimal Total { get; private set; }

    /// <summary>Los accesorios; puede estar vacío si el pedido lleva algún celular.</summary>
    public List<ItemDePedido> Items { get; private set; } = [];

    /// <summary>Los celulares, una unidad cada uno; vacío si el pedido es solo de accesorios.</summary>
    public List<CelularDePedido> Celulares { get; private set; } = [];

    /// <summary>Número, nombre y teléfono (también solo sus dígitos) en minúsculas y sin tildes, para buscar en el panel.</summary>
    public string TextoBusqueda { get; private set; } = string.Empty;

    public DateTimeOffset CreadoEn { get; private set; }

    /// <summary>Hasta cuándo dura la reserva de un pedido pendiente.</summary>
    public DateTimeOffset VenceEn { get; private set; }

    public DateTimeOffset? PreparadoEn { get; private set; }

    public Guid? PreparadoPorUsuarioId { get; private set; }

    public DateTimeOffset? EntregadoEn { get; private set; }

    /// <summary>
    /// Id del cobro de la entrega en el libro de dinero desde que se deshizo una; null = el de el pedido. Un movimiento del libro
    /// nunca se borra, así que cada entrega nueva necesita el suyo.
    /// </summary>
    public Guid? CobroId { get; private set; }

    /// <summary>El id con el que el cobro de la entrega (el vigente o el próximo) figura en el libro.</summary>
    public Guid OrigenDelCobro => CobroId ?? Id;

    public Guid? EntregadoPorUsuarioId { get; private set; }

    public DateTimeOffset? CanceladoEn { get; private set; }

    /// <summary>Código de <see cref="OrigenesDeCancelacion"/>, o null si no está cancelado.</summary>
    public string? CanceladoPor { get; private set; }

    public Guid? CanceladoPorUsuarioId { get; private set; }

    public string? MotivoCancelacion { get; private set; }

    /// <summary>Código de <see cref="FormasDePago"/>.</summary>
    public string FormaDePago { get; private set; } = FormasDePago.Whatsapp;

    /// <summary>Código de <see cref="EstadosDePago"/>.</summary>
    public string EstadoDePago { get; private set; } = EstadosDePago.SinPagar;

    /// <summary>Código de <see cref="MediosDePago"/>, o null si nunca se pagó.</summary>
    public string? MedioDePago { get; private set; }

    public DateTimeOffset? PagadoEn { get; private set; }

    /// <summary>Quién del local confirmó el comprobante, registró el pago a mano o lo cobró al entregar.</summary>
    public Guid? PagoRegistradoPorUsuarioId { get; private set; }

    public DateTimeOffset? DevueltoEn { get; private set; }

    public Guid? DevueltoPorUsuarioId { get; private set; }

    /// <summary>Todos los comprobantes en el orden en que se subieron; el último es el que se revisa.</summary>
    public List<ComprobanteDePago> Comprobantes { get; private set; } = [];

    /// <summary>Cuándo se le recordó al local que revise el último comprobante; null si todavía no. Otro comprobante la borra.</summary>
    public DateTimeOffset? RecordatorioDeComprobanteEn { get; private set; }

    /// <summary>Cuándo volvieron a la venta los iPhones porque nadie revisó el comprobante; null si están todos apartados.</summary>
    public DateTimeOffset? CelularesLiberadosEn { get; private set; }

    /// <summary>Ids de los celulares del pedido que ya no están apartados para él. Con alguno no se prepara, no se entrega ni se cobra.</summary>
    public List<Guid> CelularesSinApartar { get; private set; } = [];

    /// <summary>Algún iPhone del pedido no está apartado para él: volvió a la venta y no se recuperó.</summary>
    public bool LeFaltaApartar => CelularesSinApartar.Count > 0;

    /// <summary>El cliente ya informó el pago o el local ya lo dio por pagado.</summary>
    public bool PagoEnCurso => EstadoDePago is EstadosDePago.Informado or EstadosDePago.Pagado;

    public bool EstaActivo => EstadosDePedido.EsActivo(Estado);

    public int CantidadDeUnidades => Items.Sum(i => i.Cantidad) + Celulares.Count;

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
    /// Crea el pedido pendiente con la copia del perfil de la cuenta y de los ítems (el caso de uso reserva el stock y
    /// los celulares). Lanza <see cref="ArgumentException"/> si algún dato no es válido (perfil incompleto, entrega, dirección, nota, forma de
    /// pago o líneas: de 1 a 20 entre ítems y celulares, sin repetir variante ni celular, cantidades de 1 a 10, precios
    /// positivos y subtotales coherentes).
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
        int horasDeReserva,
        string formaDePago = FormasDePago.Whatsapp,
        IReadOnlyList<CelularDePedido>? celulares = null)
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

        if (formaDePago is null || !FormasDePago.Catalogo.ContainsKey(formaDePago))
        {
            throw new ArgumentException("La forma de pago no existe.", nameof(formaDePago));
        }

        celulares ??= [];
        if (items.Count + celulares.Count is < MinimoItems or > MaximoItems)
        {
            throw new ArgumentException($"Un pedido lleva de {MinimoItems} a {MaximoItems} ítems.", nameof(items));
        }

        ValidarItems(items);
        ValidarCelulares(celulares);
        var total = items.Sum(i => i.Subtotal) + celulares.Sum(c => c.Precio);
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
            Celulares = celulares.ToList(),
            CreadoEn = ahora,
            VenceEn = ahora.AddHours(horasDeReserva),
            FormaDePago = formaDePago,
        };
        pedido.TextoBusqueda = ArmarTextoBusqueda(pedido.Numero, nombre, telefono);
        return pedido;
    }

    /// <summary>El pedido pendiente ya pasó su plazo, sin mirar el pago (un preparado nunca vence).</summary>
    public bool ReservaVencida(DateTimeOffset ahora) => Estado == EstadosDePedido.Pendiente && ahora >= VenceEn;

    /// <summary>Se puede cancelar por vencimiento: pasó el plazo y el pago no está informado ni pagado.</summary>
    public bool Vencido(DateTimeOffset ahora) => ReservaVencida(ahora) && EstadosDePago.PuedeVencer(EstadoDePago);

    /// <summary>
    /// El cliente puede subir un comprobante: pedido activo con la reserva vigente, pago sin pagar o rechazado, menos de
    /// <see cref="MaximoComprobantes"/>, por transferencia (uno por WhatsApp puede pasar a transferencia si está pendiente) y
    /// con todos sus iPhones apartados: nunca se cobra uno que ya no está.
    /// </summary>
    public bool AdmiteComprobante(DateTimeOffset ahora) =>
        EstaActivo
        && !LeFaltaApartar
        && EstadosDePago.PuedeVencer(EstadoDePago)
        && !ReservaVencida(ahora)
        && (FormaDePago == FormasDePago.Transferencia || Estado == EstadosDePedido.Pendiente)
        && Comprobantes.Count < MaximoComprobantes;

    /// <summary>
    /// El cliente subió el comprobante: el pago queda informado, la forma de pago pasa a transferencia y los plazos para
    /// revisarlo empiezan de cero. Lanza <see cref="InvalidOperationException"/> si no <see cref="AdmiteComprobante"/>.
    /// </summary>
    public void InformarPago(ComprobanteDePago comprobante, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(comprobante);
        if (!AdmiteComprobante(ahora))
        {
            throw new InvalidOperationException("El pedido no admite comprobantes.");
        }

        Comprobantes.Add(comprobante);
        FormaDePago = FormasDePago.Transferencia;
        EstadoDePago = EstadosDePago.Informado;
        RecordatorioDeComprobanteEn = null;
        CelularesLiberadosEn = null;
    }

    /// <summary>
    /// Hay que recordarle al local que revise el comprobante: pedido activo, pago informado, el último comprobante lleva
    /// <paramref name="horas"/> o más sin revisar y todavía no se avisó por él.
    /// </summary>
    public bool TocaRecordar(DateTimeOffset ahora, int horas) =>
        EstaActivo
        && EstadoDePago == EstadosDePago.Informado
        && RecordatorioDeComprobanteEn is null
        && Comprobantes.Count > 0
        && ahora >= Comprobantes[^1].SubidoEn.AddHours(horas);

    /// <summary>Se le recordó al local. Lanza <see cref="InvalidOperationException"/> si no hay comprobante por revisar o ya se avisó.</summary>
    public void AnotarRecordatorio(DateTimeOffset ahora)
    {
        ExigirPagoInformado();
        if (!EstaActivo || RecordatorioDeComprobanteEn is not null)
        {
            throw new InvalidOperationException("Este comprobante ya se recordó.");
        }

        RecordatorioDeComprobanteEn = ahora;
    }

    /// <summary>
    /// Los iPhones tienen que volver a la venta: pedido pendiente (uno preparado ya se separó) con el pago informado, y pasaron
    /// <paramref name="horas"/> o más desde el RECORDATORIO, no desde el comprobante: nunca se liberan sin haber avisado antes.
    /// </summary>
    public bool TocaLiberarCelulares(DateTimeOffset ahora, int horas) =>
        Estado == EstadosDePedido.Pendiente
        && EstadoDePago == EstadosDePago.Informado
        && Celulares.Count > 0
        && CelularesLiberadosEn is null
        && RecordatorioDeComprobanteEn is { } recordado
        && ahora >= recordado.AddHours(horas);

    /// <summary>
    /// Los iPhones dejan de estar apartados (el caso de uso los libera); el pedido sigue pendiente y con el comprobante por revisar.
    /// Lanza <see cref="InvalidOperationException"/> si no <see cref="TocaLiberarCelulares"/>.
    /// </summary>
    public void LiberarCelulares(DateTimeOffset ahora, int horas)
    {
        if (!TocaLiberarCelulares(ahora, horas))
        {
            throw new InvalidOperationException("Los celulares de este pedido no se liberan todavía.");
        }

        CelularesLiberadosEn = ahora;
        CelularesSinApartar = Celulares.Select(c => c.CelularId).ToList();
    }

    /// <summary>
    /// Estos celulares volvieron a quedar apartados para el pedido (el caso de uso los reservó). Cuando no falta ninguno, el pedido
    /// sigue como si nunca se hubieran liberado. Lanza <see cref="InvalidOperationException"/> si el pedido no está activo.
    /// </summary>
    public void VolverAApartar(IReadOnlyCollection<Guid> celularIds)
    {
        if (!EstaActivo)
        {
            throw new InvalidOperationException("Un pedido terminado no aparta celulares.");
        }

        CelularesSinApartar = CelularesSinApartar.Where(id => !celularIds.Contains(id)).ToList();
        if (!LeFaltaApartar)
        {
            CelularesLiberadosEn = null;
        }
    }

    /// <summary>
    /// El local aceptó el último comprobante: pagado por transferencia. Lanza <see cref="InvalidOperationException"/> si el
    /// pago no está informado.
    /// </summary>
    public void ConfirmarPago(Guid? usuarioId, DateTimeOffset ahora)
    {
        ExigirPagoInformado();
        RevisarUltimoComprobante(EstadosDeComprobante.Aceptado, null, usuarioId, ahora);
        MarcarPagado(MediosDePago.Transferencia, usuarioId, ahora);
    }

    /// <summary>
    /// El local rechazó el último comprobante (queda guardado con el motivo) y el cliente puede subir otro. Si a un
    /// pendiente le quedan menos de <see cref="HorasParaSubirOtroComprobante"/> horas (o ya venció), el plazo se corre hasta
    /// completarlas; si le quedan más, sigue el original. Lanza <see cref="InvalidOperationException"/> si el pago no está informado y
    /// <see cref="ArgumentException"/> si el motivo no tiene de 3 a 200 caracteres.
    /// </summary>
    public void RechazarComprobante(string? motivo, Guid? usuarioId, DateTimeOffset ahora)
    {
        ExigirPagoInformado();
        if (!MotivoEsValido(OrigenesDeCancelacion.Local, motivo))
        {
            throw new ArgumentException(
                $"El motivo tiene que tener entre {LargoMinimoMotivo} y {LargoMaximoMotivo} caracteres.", nameof(motivo));
        }

        RevisarUltimoComprobante(EstadosDeComprobante.Rechazado, NormalizarTexto(motivo), usuarioId, ahora);
        EstadoDePago = EstadosDePago.Rechazado;

        var plazoMinimo = ahora.AddHours(HorasParaSubirOtroComprobante);
        if (Estado == EstadosDePedido.Pendiente && VenceEn < plazoMinimo)
        {
            VenceEn = plazoMinimo;
        }
    }

    /// <summary>
    /// El local registra el pago a mano, sin comprobante. Lanza <see cref="ArgumentException"/> si el medio no existe y
    /// <see cref="InvalidOperationException"/> si el pedido está cancelado o el pago no está sin pagar ni rechazado.
    /// </summary>
    public void RegistrarPago(string medio, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (medio is null || !MediosDePago.Catalogo.ContainsKey(medio))
        {
            throw new ArgumentException("El medio de pago no existe.", nameof(medio));
        }

        if (Estado == EstadosDePedido.Cancelado || !EstadosDePago.PuedeVencer(EstadoDePago))
        {
            throw new InvalidOperationException("No se puede registrar el pago de este pedido.");
        }

        MarcarPagado(medio, usuarioId, ahora);
    }

    /// <summary>
    /// El local ya devolvió el dinero de un pedido pagado que canceló. Lanza <see cref="InvalidOperationException"/> si no
    /// está a devolver.
    /// </summary>
    public void RegistrarDevolucion(Guid? usuarioId, DateTimeOffset ahora)
    {
        if (EstadoDePago != EstadosDePago.ADevolver)
        {
            throw new InvalidOperationException("El pedido no tiene una devolución pendiente.");
        }

        EstadoDePago = EstadosDePago.Devuelto;
        DevueltoEn = ahora;
        DevueltoPorUsuarioId = usuarioId;
    }

    /// <summary>
    /// El local lo separó: pendiente → preparado. Lanza <see cref="InvalidOperationException"/> desde otro estado o si le falta
    /// algún iPhone.
    /// </summary>
    public void Preparar(Guid? usuarioId, DateTimeOffset ahora)
    {
        ExigirTransicion(EstadosDePedido.Preparado);
        ExigirTodoApartado();
        Estado = EstadosDePedido.Preparado;
        PreparadoEn = ahora;
        PreparadoPorUsuarioId = usuarioId;
    }

    /// <summary>
    /// Se entregó (pendiente o preparado → entregado). El caso de uso libera la reserva y registra las ventas en la misma
    /// transacción. <paramref name="costos"/>: el costo de cada variante en ese momento (con las filas
    /// bloqueadas), que queda copiado en su ítem (null o ausente = sin costo registrado).
    /// <paramref name="metodoDeCobro"/> (<c>MetodosDePago</c>): con qué se cobró; si el pago no estaba registrado, queda
    /// pagado con ese medio. Lanza <see cref="InvalidOperationException"/> desde otro estado, con un comprobante sin revisar o si le falta algún iPhone, y <see cref="ArgumentException"/> si un costo no es válido.
    /// </summary>
    public void Entregar(
        Guid? usuarioId,
        DateTimeOffset ahora,
        IReadOnlyDictionary<Guid, decimal?>? costos = null,
        string? metodoDeCobro = null)
    {
        ExigirTransicion(EstadosDePedido.Entregado);
        ExigirSinPagoPorRevisar();
        ExigirTodoApartado();
        if (costos is not null)
        {
            if (costos.Values.Any(c => c is { } costo && !VarianteDeProducto.CostoEsValido(costo)))
            {
                throw new ArgumentException("El costo de un ítem no es válido.", nameof(costos));
            }

            Items = Items
                .Select(i => i with { CostoUnitario = costos.GetValueOrDefault(i.VarianteId) })
                .ToList();
        }

        Estado = EstadosDePedido.Entregado;
        EntregadoEn = ahora;
        EntregadoPorUsuarioId = usuarioId;
        if (metodoDeCobro is not null && EstadoDePago != EstadosDePago.Pagado)
        {
            MarcarPagado(MediosDePago.DesdeMetodoDeCobro(metodoDeCobro), usuarioId, ahora);
        }
    }

    /// <summary>
    /// Deshace la entrega: vuelve a preparado, que no vence (el caso de uso aparta otra vez los celulares y el stock y devuelve la
    /// plata). El pago queda como estaba antes de entregar: el que se registró al entregar se borra y uno confirmado antes sigue.
    /// El próximo cobro va al libro con otro id. Lanza <see cref="InvalidOperationException"/> si no está entregado.
    /// </summary>
    public void DeshacerEntrega(DateTimeOffset ahora)
    {
        if (Estado != EstadosDePedido.Entregado)
        {
            throw new InvalidOperationException("Solo se deshace la entrega de un pedido entregado.");
        }

        if (EstadoDePago == EstadosDePago.Pagado && PagadoEn == EntregadoEn)
        {
            // Al entregar, el pago solo podía estar sin pagar o con el último comprobante rechazado.
            EstadoDePago = Comprobantes.Count > 0 && Comprobantes[^1].Estado == EstadosDeComprobante.Rechazado
                ? EstadosDePago.Rechazado
                : EstadosDePago.SinPagar;
            MedioDePago = null;
            PagadoEn = null;
            PagoRegistradoPorUsuarioId = null;
        }

        Estado = EstadosDePedido.Preparado;
        PreparadoEn ??= ahora;
        EntregadoEn = null;
        EntregadoPorUsuarioId = null;
        Items = Items.Select(i => i with { CostoUnitario = null }).ToList();
        CobroId = Guid.CreateVersion7();
    }

    /// <summary>
    /// Cancela el pedido (el caso de uso libera la reserva). El cliente y el vencimiento solo cancelan un pendiente; el
    /// local, un pendiente o un preparado, siempre con motivo (3 a 200). Con un comprobante sin revisar no
    /// cancela nadie; uno pagado solo lo cancela el local y queda a devolver. Lanza <see cref="InvalidOperationException"/>
    /// si no se puede desde el estado actual (del pedido o del pago) y <see cref="ArgumentException"/> si el origen o el motivo no son válidos.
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

        ExigirSinPagoPorRevisar();
        if (origen != OrigenesDeCancelacion.Local && PagoEnCurso)
        {
            throw new InvalidOperationException("Un pedido pagado solo lo cancela el local.");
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
        if (EstadoDePago == EstadosDePago.Pagado)
        {
            EstadoDePago = EstadosDePago.ADevolver;
        }
    }

    /// <summary>
    /// El vigilante cancela un pendiente vencido con el motivo <see cref="MotivoVencimiento"/>. Lanza
    /// <see cref="InvalidOperationException"/> si no está pendiente, todavía no venció o el pago está en curso.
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

    private void ExigirPagoInformado()
    {
        if (EstadoDePago != EstadosDePago.Informado)
        {
            throw new InvalidOperationException("El pedido no tiene un comprobante para revisar.");
        }
    }

    private void ExigirSinPagoPorRevisar()
    {
        if (EstadoDePago == EstadosDePago.Informado)
        {
            throw new InvalidOperationException("El pedido tiene un comprobante sin revisar.");
        }
    }

    private void ExigirTodoApartado()
    {
        if (LeFaltaApartar)
        {
            throw new InvalidOperationException("Al pedido le falta un celular: ya no está apartado para él.");
        }
    }

    private void RevisarUltimoComprobante(string estado, string? motivo, Guid? usuarioId, DateTimeOffset ahora)
    {
        var ultimo = Comprobantes.Count - 1;
        Comprobantes = Comprobantes
            .Select((c, i) => i == ultimo
                ? c with { Estado = estado, MotivoRechazo = motivo, RevisadoEn = ahora, RevisadoPorUsuarioId = usuarioId }
                : c)
            .ToList();
    }

    private void MarcarPagado(string medio, Guid? usuarioId, DateTimeOffset ahora)
    {
        EstadoDePago = EstadosDePago.Pagado;
        MedioDePago = medio;
        PagadoEn = ahora;
        PagoRegistradoPorUsuarioId = usuarioId;
    }

    private static void ValidarItems(IReadOnlyList<ItemDePedido> items)
    {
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

    private static void ValidarCelulares(IReadOnlyList<CelularDePedido> celulares)
    {
        if (celulares.Select(c => c.CelularId).Distinct().Count() != celulares.Count)
        {
            throw new ArgumentException("Un pedido no puede repetir un celular.", nameof(celulares));
        }

        if (celulares.Any(c => !CelularEnVenta.PrecioEsValido(c.Precio)))
        {
            throw new ArgumentException("El precio de un celular no es válido.", nameof(celulares));
        }
    }

    private static string ArmarTextoBusqueda(string numero, string nombre, string telefono)
    {
        var digitos = new string(telefono.Where(char.IsAsciiDigit).ToArray());
        var texto = Producto.NormalizarParaBusqueda($"{numero} {nombre} {telefono} {digitos}");
        return texto.Length <= LargoMaximoTextoBusqueda ? texto : texto[..LargoMaximoTextoBusqueda];
    }
}
