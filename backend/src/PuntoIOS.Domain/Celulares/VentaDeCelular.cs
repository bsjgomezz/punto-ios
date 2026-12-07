using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Venta de un celular (Fase 9, S26), por local y una sola por celular. Directa (celular disponible) o desde su reserva
/// activa (celular reservado; la reserva queda convertida). La seña de la reserva se aplica como parte del pago y NO se
/// vuelve a contar como ingreso: lo nuevo que entra es el <see cref="Saldo"/>. La garantía, el costo y la ganancia quedan
/// copiados al vender (snapshot): un cambio posterior en los costos o en el catálogo de garantías no altera la venta.
/// Montos en pesos.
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

    /// <summary>Costo de compra + gastos al vender; null si el costo de compra no estaba cargado. Sensible.</summary>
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

        var dias = OpcionesDeGarantia.Duraciones[garantia];
        var venta = new VentaDeCelular
        {
            Id = Guid.CreateVersion7(),
            LocalId = celular.LocalId,
            CelularId = celular.Id,
            ClienteId = reserva?.ClienteId ?? clienteId,
            ReservaId = reserva?.Id,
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

        reserva?.Convertir(ahora);
        celular.MarcarVendido();
        return venta;
    }
}
