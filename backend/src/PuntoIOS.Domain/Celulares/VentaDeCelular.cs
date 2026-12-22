using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Venta de un celular (Fase 9, S26), por local y una sola por celular. Directa (celular disponible), desde su reserva
/// activa (celular reservado; la reserva queda convertida) o al entregar el pedido de la tienda que lo reservó
/// (<see cref="PedidoId"/>): esa no se cuenta aparte, el ingreso es el del pedido. La seña de la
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

        var venta = Armar(celular, clienteId, precioFinal, 0m, metodoPago, garantia, costoTotal, usuarioId, ahora);
        venta.PedidoId = pedidoId;
        celular.MarcarVendido();
        return venta;
    }

    /// <summary>
    /// Completa el costo de una venta que quedó sin costo y calcula su ganancia. Una sola vez: lanza
    /// <see cref="InvalidOperationException"/> si ya tiene costo (también si es cero) y <see cref="ArgumentException"/> si el
    /// costo es negativo o tiene más de 2 decimales. No cambia el precio, la fecha ni lo cobrado.
    /// </summary>
    public void CompletarCosto(decimal costoTotal)
    {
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
            GarantiaVenceEn = dias.HasValue ? DateOnly.FromDateTime(ahora.UtcDateTime).AddDays(dias.Value) : null,
            CostoTotalSnapshot = costoTotal,
            GananciaSnapshot = costoTotal is { } costo ? precioFinal - costo : null,
            VendidaEn = ahora,
            VendidaPorUsuarioId = usuarioId,
        };
    }
}
