using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>Una variante del carrito que no alcanza: lo que queda disponible (0 si ya no se vende).</summary>
public sealed record ItemSinStockDto(Guid VarianteId, int Disponible);

/// <summary>Un celular del carrito que ya no se puede comprar, con el nombre para decirle al cliente cuál es.</summary>
public sealed record CelularNoDisponibleDto(Guid CelularId, string Nombre);

/// <summary>Errores del carrito y de los pedidos de la tienda (S23.10). El código viaja en <c>codigo</c> del ProblemDetails.</summary>
public static class PedidosErrores
{
    public const string PedidoInexistente = "pedido_inexistente";
    public const string PerfilIncompleto = "perfil_incompleto";
    public const string CarritoVacio = "carrito_vacio";
    public const string DemasiadosPedidos = "demasiados_pedidos";

    /// <summary>409 al pedir con celulares en el carrito que no son exactamente los que mostraba la pantalla.</summary>
    public const string CarritoDesactualizado = "carrito_desactualizado";

    /// <summary>403 al pedir un celular con el email de la cuenta sin confirmar. No reserva nada.</summary>
    public const string EmailSinConfirmar = "email_sin_confirmar";

    /// <summary>409: con los del carrito superaría los celulares reservados sin pagar que admite una cuenta.</summary>
    public const string DemasiadosCelulares = "demasiados_celulares";

    /// <summary>409: algún celular del carrito ya no se vende (lo reservó o compró otro, se ocultó).</summary>
    public const string CelularesNoDisponibles = "celulares_no_disponibles";

    /// <summary>429: ya se hicieron demasiados pedidos con celulares en el día con ese teléfono o desde esa conexión.</summary>
    public const string DemasiadosPedidosDeCelulares = "demasiados_pedidos_de_celulares";

    public const string SinStockSuficiente = "sin_stock_suficiente";
    public const string PreciosCambiaron = "precios_cambiaron";
    public const string TransicionInvalida = "transicion_invalida";
    public const string MotivoRequerido = "motivo_requerido";
    public const string MotivoInvalido = "motivo_invalido";
    public const string StockInsuficiente = "stock_insuficiente";
    public const string EntregaInvalida = "entrega_invalida";
    public const string DireccionInvalida = "direccion_invalida";
    public const string NotaInvalida = "nota_invalida";
    public const string TotalInvalido = "total_invalido";
    public const string EstadoInvalido = "estado_invalido";

    /// <summary>409 al entregar sin monto cobrado o sin método de pago (S31: entregar = cobrar).</summary>
    public const string CobroRequerido = "cobro_requerido";

    /// <summary>409 al entregar un pedido con celulares sin elegir la garantía de cada uno.</summary>
    public const string GarantiaRequerida = "garantia_requerida";

    /// <summary>409 al entregar: un celular del pedido ya no está reservado a su nombre.</summary>
    public const string CelularNoReservado = "celular_no_reservado";

    /// <summary>400 al guardar los datos bancarios del local con alguno mal (con <c>campos</c>).</summary>
    public const string DatosParaTransferirInvalidos = "datos_para_transferir_invalidos";

    /// <summary>400 al crear un pedido con una forma de pago que no es <c>whatsapp</c> ni <c>transferencia</c>.</summary>
    public const string FormaDePagoInvalida = "forma_de_pago_invalida";

    /// <summary>409: el local no tiene cargados sus datos bancarios.</summary>
    public const string TransferenciaNoDisponible = "transferencia_no_disponible";

    public const string PedidoVencido = "pedido_vencido";
    public const string PagoNoAdmiteComprobante = "pago_no_admite_comprobante";
    public const string DemasiadosComprobantes = "demasiados_comprobantes";
    public const string ComprobanteInvalido = "comprobante_invalido";
    public const string ComprobanteMuyGrande = "comprobante_muy_grande";
    public const string ComprobanteInexistente = "comprobante_inexistente";

    /// <summary>409 cuando el cliente quiere cancelar un pedido con el pago informado o pagado.</summary>
    public const string PagoEnCurso = "pago_en_curso";

    /// <summary>409 al confirmar o rechazar sin un comprobante por revisar.</summary>
    public const string PagoNoInformado = "pago_no_informado";

    /// <summary>400 al confirmar o rechazar sin decir qué comprobante se revisó.</summary>
    public const string ComprobanteRequerido = "comprobante_requerido";

    /// <summary>409 al confirmar o rechazar un comprobante que ya no es el último: el cliente subió otro.</summary>
    public const string ComprobanteDesactualizado = "comprobante_desactualizado";

    /// <summary>409 al registrar a mano un pago que ya está pagado, a devolver o devuelto.</summary>
    public const string PagoYaRegistrado = "pago_ya_registrado";

    /// <summary>409 cuando el local quiere entregar, cancelar o registrar el pago con un comprobante sin revisar.</summary>
    public const string PagoPorRevisar = "pago_por_revisar";

    public const string SinDevolucionPendiente = "sin_devolucion_pendiente";
    public const string MedioInvalido = "medio_invalido";

    /// <summary>400: el filtro <c>pago</c> del listado no es un estado de pago.</summary>
    public const string PagoInvalido = "pago_invalido";

    /// <summary>400: el filtro <c>pendiente</c> del listado no existe.</summary>
    public const string PendienteInvalido = "pendiente_invalido";

    internal static Error Inexistente() =>
        new(TipoError.NoEncontrado, PedidoInexistente, "El pedido no existe.");

    /// <summary><c>campos</c>: los que faltan en el perfil (<c>nombre</c>, <c>telefono</c>).</summary>
    internal static Error Perfil(IReadOnlyList<string> campos) =>
        new(
            TipoError.Conflicto,
            PerfilIncompleto,
            "Para hacer el pedido completá tu nombre y tu teléfono en \"Mis datos\".",
            new Dictionary<string, object?> { ["campos"] = campos });

    internal static Error Vacio() =>
        new(TipoError.Conflicto, CarritoVacio, "Tu carrito está vacío.");

    internal static Error Demasiados() =>
        new(
            TipoError.Conflicto,
            DemasiadosPedidos,
            $"Ya tenés {PedidoDeTienda.MaximoActivosPorCuenta} pedidos en curso. Esperá a retirarlos o cancelá alguno.");

    internal static Error CarritoCambiado() =>
        new(
            TipoError.Conflicto,
            CarritoDesactualizado,
            "Tu carrito cambió. Actualizá la página, revisalo y confirmá de nuevo.");

    internal static Error FaltaConfirmarElEmail() =>
        new(
            TipoError.Prohibido,
            EmailSinConfirmar,
            "Confirmá tu email para reservar el iPhone: abrí el enlace que te mandamos por correo.");

    /// <summary><c>maximo</c>: los celulares reservados sin pagar que admite una cuenta.</summary>
    internal static Error MuchosCelulares() =>
        new(
            TipoError.Conflicto,
            DemasiadosCelulares,
            $"Podés tener hasta {PedidoDeTienda.MaximoCelularesSinPagarPorCuenta} iPhones reservados sin pagar. Sacá uno del carrito, o esperá a que confirmemos el pago del que ya pediste.",
            new Dictionary<string, object?> { ["maximo"] = PedidoDeTienda.MaximoCelularesSinPagarPorCuenta });

    /// <summary>No dice si el tope fue el del teléfono o el de la conexión: a quien lo busca no hay que ayudarlo.</summary>
    internal static Error MuchosPedidosDeCelulares(TimeSpan espera) =>
        new(
            TipoError.DemasiadasSolicitudes,
            DemasiadosPedidosDeCelulares,
            "Por hoy ya se hicieron muchos pedidos de iPhone con tus datos. Escribinos por WhatsApp y te lo reservamos nosotros.",
            new Dictionary<string, object?> { [Error.ClaveReintentarEnSegundos] = Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds)) });

    /// <summary>
    /// <c>celulares</c>: cada uno que ya no se vende, con su nombre. Uno que no se puede nombrar (nunca se publicó o está
    /// archivado) no dice cuál es, como en el carrito.
    /// </summary>
    internal static Error SinCelulares(IReadOnlyList<(Guid CelularId, string? Nombre)> celulares)
    {
        var lista = celulares.Select(c => new CelularNoDisponibleDto(c.CelularId, c.Nombre ?? "un equipo de tu carrito")).ToList();
        var mensaje = celulares switch
        {
            [{ Nombre: { } nombre }] => $"El {nombre} ya no está disponible. Sacalo del carrito para seguir.",
            [_] => "Un equipo de tu carrito ya no está disponible. Sacalo del carrito para seguir.",
            _ => $"Ya no están disponibles: {string.Join(", ", lista.SkipLast(1).Select(c => c.Nombre))} y {lista[^1].Nombre}. Sacalos del carrito para seguir.",
        };
        return new(
            TipoError.Conflicto,
            CelularesNoDisponibles,
            mensaje,
            new Dictionary<string, object?> { ["celulares"] = lista });
    }

    /// <summary><c>items</c>: cada variante que no alcanza con lo que queda disponible.</summary>
    internal static Error SinStock(IReadOnlyList<ItemSinStockDto> items) =>
        new(
            TipoError.Conflicto,
            SinStockSuficiente,
            "Algunos accesorios ya no tienen stock suficiente. Revisá tu carrito.",
            new Dictionary<string, object?> { ["items"] = items });

    /// <summary><c>total</c>: el total actual del carrito.</summary>
    internal static Error Precios(decimal total) =>
        new(
            TipoError.Conflicto,
            PreciosCambiaron,
            "Cambiaron los precios de tu carrito. Revisalo y confirmá de nuevo.",
            new Dictionary<string, object?> { ["total"] = total });

    internal static Error Transicion(string estado, string hacia) =>
        new(
            TipoError.Conflicto,
            TransicionInvalida,
            $"Un pedido {EstadosDePedido.Nombre(estado).ToLowerInvariant()} no se puede pasar a {EstadosDePedido.Nombre(hacia).ToLowerInvariant()}.");

    internal static Error FaltaMotivo() =>
        new(TipoError.Validacion, MotivoRequerido, "Escribí el motivo de la cancelación.");

    internal static Error Motivo() =>
        new(
            TipoError.Validacion,
            MotivoInvalido,
            $"El motivo tiene que tener entre {PedidoDeTienda.LargoMinimoMotivo} y {PedidoDeTienda.LargoMaximoMotivo} caracteres.");

    internal static Error StockReal(string variante, int stockActual) =>
        new(
            TipoError.Conflicto,
            StockInsuficiente,
            $"No hay stock suficiente de {variante}: quedan {stockActual}.",
            new Dictionary<string, object?> { ["stockActual"] = stockActual });

    /// <summary>
    /// <c>celulares</c>: los ids de los que no tienen garantía elegida. Un panel de antes no la pide y muestra este texto:
    /// por eso dice qué hacer.
    /// </summary>
    internal static Error FaltaGarantia(IReadOnlyList<Guid> celulares) =>
        new(
            TipoError.Conflicto,
            GarantiaRequerida,
            "Elegí la garantía de cada iPhone para entregar el pedido. Si no ves la opción, actualizá la página.",
            new Dictionary<string, object?> { ["celulares"] = celulares });

    /// <summary>El iPhone volvió a la venta porque nadie revisó el comprobante y ya no está para este pedido.</summary>
    internal static Error FaltaElIphone() =>
        new(
            TipoError.Conflicto,
            CelularNoReservado,
            "Ese iPhone ya no está disponible para este pedido. Ofrecele otro al cliente o cancelá el pedido.");

    internal static Error SinReserva(string celular) =>
        new(TipoError.Conflicto, CelularNoReservado, $"El {celular} ya no está reservado para este pedido. Revisá su ficha.");

    internal static Error SinTransferencia() =>
        new(
            TipoError.Conflicto,
            TransferenciaNoDisponible,
            "Por ahora no tomamos transferencias desde la web. Elegí coordinar por WhatsApp.");

    internal static Error Vencido() =>
        new(TipoError.Conflicto, PedidoVencido, "La reserva de este pedido venció. Hacé el pedido de nuevo.");

    internal static Error NoAdmiteComprobante() =>
        new(
            TipoError.Conflicto,
            PagoNoAdmiteComprobante,
            "Este pedido ya no admite comprobantes. Si necesitás algo, escribinos por WhatsApp.");

    internal static Error MuchosComprobantes() =>
        new(
            TipoError.Conflicto,
            DemasiadosComprobantes,
            $"Ya subiste {PedidoDeTienda.MaximoComprobantes} comprobantes para este pedido. Escribinos por WhatsApp.");

    internal static Error ComprobanteNoValido() =>
        new(TipoError.Validacion, ComprobanteInvalido, "El comprobante tiene que ser una imagen (JPG, PNG o WebP) o un PDF.");

    internal static Error ComprobanteGrande() =>
        new(TipoError.Validacion, ComprobanteMuyGrande, "El comprobante puede pesar hasta 10 MB.");

    internal static Error ComprobanteNoEncontrado() =>
        new(TipoError.NoEncontrado, ComprobanteInexistente, "El comprobante no existe.");

    internal static Error PagoYaInformado() =>
        new(
            TipoError.Conflicto,
            PagoEnCurso,
            "Ya nos informaste el pago: para cancelar el pedido escribinos por WhatsApp.");

    internal static Error SinPagoInformado() =>
        new(TipoError.Conflicto, PagoNoInformado, "No hay un comprobante para revisar.");

    internal static Error FaltaComprobante() =>
        new(TipoError.Validacion, ComprobanteRequerido, "Falta indicar qué comprobante revisaste.");

    internal static Error ComprobanteViejo() =>
        new(
            TipoError.Conflicto,
            ComprobanteDesactualizado,
            "El cliente subió otro comprobante. Revisalo antes de seguir.");

    internal static Error PagoRegistrado() =>
        new(TipoError.Conflicto, PagoYaRegistrado, "El pago de este pedido ya está registrado.");

    internal static Error PagoSinRevisar() =>
        new(TipoError.Conflicto, PagoPorRevisar, "Revisá el comprobante antes: confirmá o rechazá el pago.");

    internal static Error PagoDeUnCancelado() =>
        new(TipoError.Conflicto, TransicionInvalida, "Este pedido está cancelado: no se puede registrar el pago.");

    internal static Error SinDevolucion() =>
        new(TipoError.Conflicto, SinDevolucionPendiente, "Este pedido no tiene una devolución pendiente.");

    internal static Error MedioNoValido() =>
        new(TipoError.Validacion, MedioInvalido, "Elegí el medio: transferencia, efectivo u otro.");

    internal static Error FaltaMotivoDelRechazo() =>
        new(TipoError.Validacion, MotivoRequerido, "Escribí el motivo del rechazo.");

    /// <summary><c>campos</c>: los que no valen (<c>alias</c>, <c>cbu</c>, <c>titular</c>, <c>banco</c>, <c>cuit</c>).</summary>
    internal static Error DatosParaTransferir(IReadOnlyList<string> campos) =>
        new(
            TipoError.Validacion,
            DatosParaTransferirInvalidos,
            "Revisá los datos marcados.",
            new Dictionary<string, object?> { ["campos"] = campos });
}
