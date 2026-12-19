namespace PuntoIOS.Domain.Finanzas;

/// <summary>
/// Movimiento de dinero en el libro único (inmutable). El monto siempre es &gt; 0; el signo lo da <see cref="Tipo"/>.
/// Idempotencia/anti doble conteo: único por (Origen, OrigenId, Tipo) en toda la base (índice único
/// <c>IX_movimientos_dinero_origen_unico</c>): el mismo cobro nunca se registra dos veces.
/// </summary>
public sealed class MovimientoDeDinero
{
    private MovimientoDeDinero()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid CuentaId { get; private set; }

    /// <summary>Momento real del movimiento (UTC).</summary>
    public DateTimeOffset Fecha { get; private set; }

    /// <summary>Código de <see cref="TiposDeMovimientoDeDinero"/>.</summary>
    public string Tipo { get; private set; } = string.Empty;

    /// <summary>Categoría de negocio (ej. "Reparación", "Mercadería", "Alquiler").</summary>
    public string Categoria { get; private set; } = string.Empty;

    /// <summary>Monto en pesos, siempre mayor a cero.</summary>
    public decimal Monto { get; private set; }

    /// <summary>Código de <see cref="OrigenesDeMovimientoDeDinero"/>.</summary>
    public string Origen { get; private set; } = string.Empty;

    /// <summary>Id de la entidad origen (orden, venta, compra, gasto, caja, transferencia, etc.).</summary>
    public Guid OrigenId { get; private set; }

    public string? Descripcion { get; private set; }

    public Guid? UsuarioId { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    /// <summary>
    /// Caja diaria a la que pertenece (F11): la que estaba abierta cuando se registró el movimiento en la cuenta de efectivo
    /// de esa caja. Null si es de otra cuenta o no había caja abierta.
    /// </summary>
    public Guid? CajaId { get; private set; }

    /// <summary>Efecto sobre el saldo de la cuenta: +Monto para ingresos/ajuste de cierre sobrante, -Monto para egresos.</summary>
    public decimal EfectoSobreSaldo => Tipo switch
    {
        TiposDeMovimientoDeDinero.Ingreso => Monto,
        TiposDeMovimientoDeDinero.AjusteCierre => Monto,
        TiposDeMovimientoDeDinero.Egreso => -Monto,
        // Transferencia como tipo no se usa en filas (se modela como egreso+ingreso con origen transferencia);
        // se trata como egreso por seguridad si apareciera.
        TiposDeMovimientoDeDinero.Transferencia => -Monto,
        _ => 0m,
    };

    public static MovimientoDeDinero Crear(
        Guid localId,
        Guid cuentaId,
        DateTimeOffset fecha,
        string tipo,
        string categoria,
        decimal monto,
        string origen,
        Guid origenId,
        string? descripcion,
        Guid? usuarioId,
        DateTimeOffset creadoEn,
        Guid? cajaId = null)
    {
        if (cuentaId == Guid.Empty)
            throw new ArgumentException("La cuenta es obligatoria.", nameof(cuentaId));
        if (!TiposDeMovimientoDeDinero.EsValido(tipo))
            throw new ArgumentException("El tipo de movimiento no es válido.", nameof(tipo));
        if (string.IsNullOrWhiteSpace(categoria))
            throw new ArgumentException("La categoría es obligatoria.", nameof(categoria));
        if (monto <= 0 || monto != decimal.Round(monto, 2))
            throw new ArgumentException("El monto debe ser mayor a cero y tener hasta 2 decimales.", nameof(monto));
        if (!OrigenesDeMovimientoDeDinero.EsValido(origen))
            throw new ArgumentException("El origen no es válido.", nameof(origen));
        if (origenId == Guid.Empty)
            throw new ArgumentException("El origen es obligatorio.", nameof(origenId));

        var categoriaLimpia = categoria.Trim();
        if (categoriaLimpia.Length > 60)
            throw new ArgumentException("La categoría es demasiado larga.", nameof(categoria));

        var desc = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        if (desc?.Length > 300)
            throw new ArgumentException("La descripción es demasiado larga.", nameof(descripcion));

        return new MovimientoDeDinero
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            CuentaId = cuentaId,
            Fecha = fecha,
            Tipo = tipo,
            Categoria = categoriaLimpia,
            Monto = decimal.Round(monto, 2),
            Origen = origen,
            OrigenId = origenId,
            Descripcion = desc,
            UsuarioId = usuarioId,
            CreadoEn = creadoEn,
            CajaId = cajaId == Guid.Empty ? null : cajaId,
        };
    }
}
