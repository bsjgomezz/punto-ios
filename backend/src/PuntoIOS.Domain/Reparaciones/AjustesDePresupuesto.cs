namespace PuntoIOS.Domain.Reparaciones;

/// <summary>
/// Regla de precio de los presupuestos por local (S30a-bis): cada repuesto se cobra a su costo ×
/// <see cref="MultiplicadorRepuesto"/> (el multiplicador incluye el envío) y la mano de obra tiene un monto base. Con
/// <see cref="Bloqueado"/> el backend recalcula y exige el precio de los repuestos: el técnico lo ve pero no lo puede cambiar. Quién
/// escribe la mano de obra no depende de esto, sino de su permiso.
/// Los valores iniciales son los del local: 2.00 y $20.000, sin bloquear.
/// </summary>
public sealed class AjustesDePresupuesto
{
    public const decimal MultiplicadorPorDefecto = 2.00m;
    public const decimal ManoDeObraBasePorDefecto = 20000m;
    public const decimal MultiplicadorMinimo = 1.00m;
    public const decimal MultiplicadorMaximo = 10.00m;

    /// <summary>Tope de la mano de obra base: el mismo de un ítem del presupuesto.</summary>
    public const decimal ManoDeObraBaseMaxima = ItemDePresupuesto.MontoMaximo;

    private AjustesDePresupuesto()
    {
    }

    public Guid LocalId { get; private set; }

    /// <summary>Cuánto se multiplica el costo de cada repuesto (1.00 a 10.00).</summary>
    public decimal MultiplicadorRepuesto { get; private set; } = MultiplicadorPorDefecto;

    /// <summary>Monto base de la mano de obra del presupuesto (0 a <see cref="ManoDeObraBaseMaxima"/>).</summary>
    public decimal ManoDeObraBase { get; private set; } = ManoDeObraBasePorDefecto;

    /// <summary>
    /// Si está bloqueado, el precio de los repuestos se calcula y no se puede cambiar, y los ajustes solo los cambia quien puede
    /// bloquear.
    /// </summary>
    public bool Bloqueado { get; private set; }

    public Guid? ActualizadoPorUsuarioId { get; private set; }

    public DateTimeOffset? ActualizadoEn { get; private set; }

    /// <summary>Los ajustes de un local que todavía no los guardó: los valores iniciales.</summary>
    public static AjustesDePresupuesto PorDefecto(Guid localId) =>
        new()
        {
            LocalId = localId,
            MultiplicadorRepuesto = MultiplicadorPorDefecto,
            ManoDeObraBase = ManoDeObraBasePorDefecto,
            Bloqueado = false,
        };

    /// <summary>Multiplicador válido: de 1.00 a 10.00 y con hasta 2 decimales.</summary>
    public static bool MultiplicadorEsValido(decimal multiplicador) =>
        multiplicador is >= MultiplicadorMinimo and <= MultiplicadorMaximo && MontoEnRango(multiplicador);

    /// <summary>Mano de obra base válida: de 0 al tope y con hasta 2 decimales.</summary>
    public static bool ManoDeObraBaseEsValida(decimal monto) =>
        monto is >= 0 and <= ManoDeObraBaseMaxima && MontoEnRango(monto);

    /// <summary>Precio sugerido de un repuesto: costo × cantidad × multiplicador, redondeado a 2 decimales.</summary>
    public static decimal PrecioSugerido(decimal costoUnitario, int cantidad, decimal multiplicador) =>
        decimal.Round(costoUnitario * cantidad * multiplicador, 2, MidpointRounding.AwayFromZero);

    /// <summary>Reemplaza los valores y deja quién y cuándo. Valida el rango antes de tocar nada.</summary>
    public void Actualizar(
        decimal multiplicadorRepuesto, decimal manoDeObraBase, bool bloqueado, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (!MultiplicadorEsValido(multiplicadorRepuesto))
        {
            throw new ArgumentException(
                $"El multiplicador va de {MultiplicadorMinimo:0.00} a {MultiplicadorMaximo:0.00} y admite hasta 2 decimales.",
                nameof(multiplicadorRepuesto));
        }

        if (!ManoDeObraBaseEsValida(manoDeObraBase))
        {
            throw new ArgumentException(
                $"La mano de obra va de 0 a {ManoDeObraBaseMaxima:0.00} y admite hasta 2 decimales.",
                nameof(manoDeObraBase));
        }

        MultiplicadorRepuesto = multiplicadorRepuesto;
        ManoDeObraBase = manoDeObraBase;
        Bloqueado = bloqueado;
        ActualizadoPorUsuarioId = usuarioId;
        ActualizadoEn = ahora;
    }

    private static bool MontoEnRango(decimal monto) => decimal.Round(monto, 2) == monto;
}
