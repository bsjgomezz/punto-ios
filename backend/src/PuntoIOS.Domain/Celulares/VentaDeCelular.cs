using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Venta de un celular (Fase 9, S26), por local y una sola sin anular por celular. Directa (celular disponible), desde su
/// reserva activa (celular reservado; la reserva queda convertida), al entregar el pedido de la tienda que lo reservó
/// (<see cref="PedidoId"/>) o dentro de una venta de mostrador (<see cref="VentaMostradorId"/>): estas dos no se cuentan
/// aparte, el ingreso es el del pedido o el de la venta de mostrador. Una anulada (<see cref="AnuladaEn"/>) no cuenta en
/// ningún lado: quien lee las ventas tiene que dejarla afuera. La seña de la
/// reserva se aplica como parte del pago y NO se vuelve a contar como ingreso: lo nuevo que entra es el
/// <see cref="Saldo"/>. La garantía, el costo y la ganancia quedan copiados al vender (snapshot): un cambio posterior en
/// los costos o en el catálogo de garantías no altera la venta. Si al vender no había costo, se completa después una sola
/// vez (<see cref="CompletarCosto"/>). Montos en pesos.
/// </summary>
public sealed class VentaDeCelular
{
    private VentaDeCelular()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid CelularId { get; private set; }

    /// <summary>Null = consumidor final. Si viene de una reserva, es siempre el cliente de la reserva.</summary>
    public Guid? ClienteId { get; private set; }

    /// <summary>La reserva que se convirtió en esta venta (null en una venta directa).</summary>
    public Guid? ReservaId { get; private set; }

    /// <summary>
    /// El pedido de la tienda que lo vendió, o null en una venta a mano. Con pedido, la plata ya está en el movimiento del
    /// pedido: la venta no escribe en el libro.
    /// </summary>
    public Guid? PedidoId { get; private set; }

    /// <summary>
    /// La venta de mostrador que lo llevó, o null. Con ella, la plata ya está en el movimiento de esa venta: esta no escribe
    /// en el libro.
    /// </summary>
    public Guid? VentaMostradorId { get; private set; }

    public decimal PrecioFinal { get; private set; }

    /// <summary>Seña de la reserva aplicada al pago (0 sin reserva).</summary>
    public decimal SenaAplicada { get; private set; }

    /// <summary><see cref="PrecioFinal"/> − <see cref="SenaAplicada"/> (cero o más): lo que se cobra al vender.</summary>
    public decimal Saldo { get; private set; }

    /// <summary>Código de <see cref="MetodosDePago"/>; obligatorio si hay saldo, null si el saldo es cero.</summary>
    public string? MetodoPagoSaldo { get; private set; }

    /// <summary>Código de <see cref="OpcionesDeGarantia"/>.</summary>
    public string Garantia { get; private set; } = OpcionesDeGarantia.SinGarantia;

    /// <summary>Días de garantía elegidos (null = sin garantía).</summary>
    public int? GarantiaDias { get; private set; }

    /// <summary>Último día de garantía (fecha de la venta + días), o null sin garantía. Como la entrega de reparaciones.</summary>
    public DateOnly? GarantiaVenceEn { get; private set; }

    /// <summary>
    /// Costo de compra + gastos al vender, o los que se completaron después; null mientras no haya costo de compra. Sensible.
    /// </summary>
    public decimal? CostoTotalSnapshot { get; private set; }

    /// <summary>Precio final − costo total; null sin costo. Sensible.</summary>
    public decimal? GananciaSnapshot { get; private set; }

    public DateTimeOffset VendidaEn { get; private set; }

    public Guid? VendidaPorUsuarioId { get; private set; }

    /// <summary>
    /// Cuándo se anuló (con su venta de mostrador, al deshacer la entrega de su pedido o desde la ficha), o null si está vigente.
    /// </summary>
    public DateTimeOffset? AnuladaEn { get; private set; }

    public bool EstaAnulada => AnuladaEn is not null;

    public static bool PrecioFinalEsValido(decimal precio) => CelularEnVenta.PrecioEsValido(precio);

    public static bool GarantiaEsValida(string? garantia) => garantia is not null && OpcionesDeGarantia.Catalogo.ContainsKey(garantia);

    /// <summary>
    /// Vende el celular. Sin reserva el celular tiene que estar disponible; con reserva, reservado y con esa reserva activa
    /// (queda convertida y el cliente es el de la reserva). El celular pasa a vendido. <paramref name="costoTotal"/>: costo
    /// de compra + gastos al momento de vender, o null si el costo de compra no está cargado. Lanza
    /// <see cref="InvalidOperationException"/> si el celular o la reserva no lo permiten y <see cref="ArgumentException"/>
    /// si el precio, el saldo, el método de pago o la garantía no son válidos.
    /// </summary>
    public static VentaDeCelular Vender(
        CelularEnVenta celular,
        ReservaDeCelular? reserva,
        Guid? clienteId,
        decimal precioFinal,
        string? metodoPagoSaldo,
        string garantia,
        decimal? costoTotal,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(celular);
        if (reserva is null && celular.Estado != EstadosDeCelular.Disponible)
        {
            throw new InvalidOperationException("Sin reserva solo se vende un celular disponible.");
        }

        if (reserva is not null
            && (celular.Estado != EstadosDeCelular.Reservado || !reserva.EstaActiva || reserva.CelularId != celular.Id))
        {
            throw new InvalidOperationException("Con reserva, el celular tiene que estar reservado con esa reserva activa.");
        }

        if (!PrecioFinalEsValido(precioFinal))
        {
            throw new ArgumentException("El precio final tiene que ser mayor a cero y admite hasta 2 decimales.", nameof(precioFinal));
        }

        var sena = reserva?.MontoSena ?? 0m;
        var saldo = precioFinal - sena;
        if (saldo < 0)
        {
            throw new ArgumentException("El precio final no puede ser menor que la seña.", nameof(precioFinal));
        }

        if (saldo > 0 && !ReservaDeCelular.MetodoDePagoEsValido(metodoPagoSaldo))
        {
            throw new ArgumentException("Con saldo a cobrar, el método de pago es obligatorio.", nameof(metodoPagoSaldo));
        }

        if (!GarantiaEsValida(garantia))
        {
            throw new ArgumentException("La garantía elegida no existe.", nameof(garantia));
        }

        var venta = Armar(
            celular, reserva?.ClienteId ?? clienteId, precioFinal, sena, metodoPagoSaldo, garantia, costoTotal, usuarioId, ahora);
        venta.ReservaId = reserva?.Id;
        reserva?.Convertir(ahora);
        celular.MarcarVendido();
        return venta;
    }

    /// <summary>
    /// Vende el celular al entregar el pedido de la tienda que lo tiene reservado: sin seña (el saldo es todo el precio) y
    /// con la garantía, el costo y la ganancia copiados como en <see cref="Vender"/>. El celular pasa a vendido.
    /// <paramref name="precioFinal"/>: el precio congelado en el pedido. Lanza <see cref="InvalidOperationException"/> si
    /// el celular no está reservado por ese pedido y <see cref="ArgumentException"/> si el precio, el método de pago o la
    /// garantía no son válidos.
    /// </summary>
    public static VentaDeCelular VenderPorPedido(
        CelularEnVenta celular,
        Guid pedidoId,
        Guid? clienteId,
        decimal precioFinal,
        string metodoPago,
        string garantia,
        decimal? costoTotal,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(celular);
        if (celular.Estado != EstadosDeCelular.Reservado || celular.ReservadoPorPedidoId != pedidoId)
        {
            throw new InvalidOperationException("El celular tiene que estar reservado por ese pedido.");
        }

        ValidarSinSena(precioFinal, metodoPago, garantia);
        var venta = Armar(celular, clienteId, precioFinal, 0m, metodoPago, garantia, costoTotal, usuarioId, ahora);
        venta.PedidoId = pedidoId;
        celular.MarcarVendido();
        return venta;
    }

    /// <summary>
    /// Vende el celular dentro de una venta de mostrador: tiene que estar disponible y con precio de venta, va sin seña y con
    /// la garantía, el costo y la ganancia copiados como en <see cref="Vender"/>. El celular pasa a vendido. Lanza
    /// <see cref="InvalidOperationException"/> si no se puede vender y <see cref="ArgumentException"/> si el precio, el método
    /// de pago o la garantía no son válidos.
    /// </summary>
    public static VentaDeCelular VenderEnMostrador(
        CelularEnVenta celular,
        Guid ventaMostradorId,
        Guid? clienteId,
        decimal precioFinal,
        string metodoPago,
        string garantia,
        decimal? costoTotal,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(celular);
        if (!celular.SeVendeEnMostrador)
        {
            throw new InvalidOperationException("En el mostrador solo se vende un celular disponible y con precio de venta.");
        }

        ValidarSinSena(precioFinal, metodoPago, garantia);
        var venta = Armar(celular, clienteId, precioFinal, 0m, metodoPago, garantia, costoTotal, usuarioId, ahora);
        venta.VentaMostradorId = ventaMostradorId;
        celular.MarcarVendido();
        return venta;
    }

    /// <summary>
    /// Anula la venta junto con su venta de mostrador: queda guardada pero no cuenta más, y el celular pasa a oculto para
    /// volver a publicarlo. Lanza <see cref="InvalidOperationException"/> si no salió de una venta de mostrador, si ya estaba
    /// anulada o si el celular no es el suyo o no está vendido.
    /// </summary>
    public void Anular(CelularEnVenta celular, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(celular);
        if (VentaMostradorId is null || EstaAnulada || celular.Id != CelularId)
        {
            throw new InvalidOperationException("Solo se anula una vez la venta de un celular hecha en el mostrador.");
        }

        celular.DeshacerVenta();
        AnuladaEn = ahora;
    }

    /// <summary>
    /// Anula la venta al deshacer la entrega del pedido que la hizo: el celular vuelve a quedar reservado por ese pedido. Lanza
    /// <see cref="InvalidOperationException"/> si no salió de un pedido, ya estaba anulada o el celular no es el suyo o no está
    /// vendido.
    /// </summary>
    public void DeshacerDelPedido(CelularEnVenta celular, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(celular);
        if (PedidoId is null || EstaAnulada || celular.Id != CelularId)
        {
            throw new InvalidOperationException("Solo se deshace una vez la venta de un celular hecha por un pedido.");
        }

        celular.VolverAReservado(PedidoId);
        AnuladaEn = ahora;
    }

    /// <summary>
    /// Anula una venta hecha desde la ficha. Directa: el celular queda oculto para volver a publicarlo. Con reserva
    /// (<paramref name="reserva"/>, la suya): la reserva vuelve a estar activa, con la seña como antes de vender, y el celular,
    /// reservado para ese cliente. Lanza <see cref="InvalidOperationException"/> si salió de un pedido o del mostrador, ya estaba
    /// anulada, la reserva no es la suya o el celular no es el suyo o no está vendido.
    /// </summary>
    public void DeshacerDeLaFicha(CelularEnVenta celular, ReservaDeCelular? reserva, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(celular);
        if (PedidoId is not null || VentaMostradorId is not null || EstaAnulada || celular.Id != CelularId || reserva?.Id != ReservaId)
        {
            throw new InvalidOperationException("Solo se deshace una vez la venta de un celular hecha desde su ficha.");
        }

        if (reserva is null)
        {
            celular.DeshacerVenta();
        }
        else
        {
            celular.VolverAReservado(null);
            reserva.Reabrir(ahora);
        }

        AnuladaEn = ahora;
    }

    /// <summary>
    /// Completa el costo de una venta que quedó sin costo y calcula su ganancia. Una sola vez: lanza
    /// <see cref="InvalidOperationException"/> si ya tiene costo (también si es cero) o está anulada, y
    /// <see cref="ArgumentException"/> si el costo es negativo o tiene más de 2 decimales. No cambia el precio, la fecha ni lo
    /// cobrado.
    /// </summary>
    public void CompletarCosto(decimal costoTotal)
    {
        if (EstaAnulada)
        {
            throw new InvalidOperationException("La venta está anulada: no lleva ganancia.");
        }

        if (CostoTotalSnapshot is not null)
        {
            throw new InvalidOperationException("La venta ya tiene costo: no se cambia.");
        }

        if (costoTotal < 0 || decimal.Round(costoTotal, 2) != costoTotal)
        {
            throw new ArgumentException("El costo total no puede ser negativo y admite hasta 2 decimales.", nameof(costoTotal));
        }

        CostoTotalSnapshot = costoTotal;
        GananciaSnapshot = PrecioFinal - costoTotal;
    }

    /// <summary>Precio, método de pago y garantía de una venta sin seña (pedido o mostrador).</summary>
    private static void ValidarSinSena(decimal precioFinal, string metodoPago, string garantia)
    {
        if (!PrecioFinalEsValido(precioFinal))
        {
            throw new ArgumentException("El precio final tiene que ser mayor a cero y admite hasta 2 decimales.", nameof(precioFinal));
        }

        if (!ReservaDeCelular.MetodoDePagoEsValido(metodoPago))
        {
            throw new ArgumentException("El método de pago no existe.", nameof(metodoPago));
        }

        if (!GarantiaEsValida(garantia))
        {
            throw new ArgumentException("La garantía elegida no existe.", nameof(garantia));
        }
    }

    /// <summary>La venta con sus copias (saldo, garantía, costo y ganancia); los datos ya vienen validados.</summary>
    private static VentaDeCelular Armar(
        CelularEnVenta celular,
        Guid? clienteId,
        decimal precioFinal,
        decimal sena,
        string? metodoPagoSaldo,
        string garantia,
        decimal? costoTotal,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        var saldo = precioFinal - sena;
        var dias = OpcionesDeGarantia.Duraciones[garantia];
        return new VentaDeCelular
        {
            Id = Guid.CreateVersion7(),
            LocalId = celular.LocalId,
            CelularId = celular.Id,
            ClienteId = clienteId,
            PrecioFinal = precioFinal,
            SenaAplicada = sena,
            Saldo = saldo,
            MetodoPagoSaldo = saldo > 0 ? metodoPagoSaldo : null,
            Garantia = garantia,
            GarantiaDias = dias,
            GarantiaVenceEn = OpcionesDeGarantia.VenceEn(dias, ahora),
            CostoTotalSnapshot = costoTotal,
            GananciaSnapshot = costoTotal is { } costo ? precioFinal - costo : null,
            VendidaEn = ahora,
            VendidaPorUsuarioId = usuarioId,
        };
    }
}
