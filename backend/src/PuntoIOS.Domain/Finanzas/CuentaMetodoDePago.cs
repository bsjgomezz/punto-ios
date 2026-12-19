namespace PuntoIOS.Domain.Finanzas;

/// <summary>
/// Mapeo configurable: qué cuenta recibe/paga cada método de pago (por local).
/// Único por (LocalId, MetodoPago).
/// </summary>
public sealed class CuentaMetodoDePago
{
    private CuentaMetodoDePago() { }

    public Guid Id { get; private set; }
    public Guid LocalId { get; private set; }
    /// <summary>Código de <see cref="Reparaciones.MetodosDePago"/>.</summary>
    public string MetodoPago { get; private set; } = string.Empty;
    public Guid CuentaId { get; private set; }

    public static CuentaMetodoDePago Crear(Guid localId, string metodoPago, Guid cuentaId, Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(metodoPago)) throw new ArgumentException("El método de pago es obligatorio.", nameof(metodoPago));
        if (cuentaId == Guid.Empty) throw new ArgumentException("La cuenta es obligatoria.", nameof(cuentaId));
        return new CuentaMetodoDePago
        {
            Id = id ?? Guid.CreateVersion7(),
            LocalId = localId,
            MetodoPago = metodoPago.Trim(),
            CuentaId = cuentaId,
        };
    }

    public void CambiarCuenta(Guid cuentaId)
    {
        if (cuentaId == Guid.Empty) throw new ArgumentException("La cuenta es obligatoria.", nameof(cuentaId));
        CuentaId = cuentaId;
    }
}
