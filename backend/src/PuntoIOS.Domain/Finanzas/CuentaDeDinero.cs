namespace PuntoIOS.Domain.Finanzas;

/// <summary>
/// Cuenta de dinero del local (Efectivo, Banco, Mercado Pago, etc.). El saldo se calcula desde los movimientos.
/// </summary>
public sealed class CuentaDeDinero
{
    private CuentaDeDinero() { }

    public Guid Id { get; private set; }
    public Guid LocalId { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    /// <summary>Código estable (efectivo, banco, mercado_pago u otro). Único por local.</summary>
    public string Codigo { get; private set; } = string.Empty;
    public bool Activa { get; private set; } = true;
    /// <summary>Si es la cuenta de efectivo (la del cajón: la que se cuenta).</summary>
    public bool EsEfectivo { get; private set; }

    public static CuentaDeDinero Crear(Guid localId, string nombre, string codigo, bool esEfectivo, bool activa = true, Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(nombre)) throw new ArgumentException("El nombre es obligatorio.", nameof(nombre));
        if (string.IsNullOrWhiteSpace(codigo)) throw new ArgumentException("El código es obligatorio.", nameof(codigo));
        var nombreLimpio = nombre.Trim();
        var codigoLimpio = codigo.Trim().ToLowerInvariant();
        if (nombreLimpio.Length > 60) throw new ArgumentException("El nombre es demasiado largo.", nameof(nombre));
        if (codigoLimpio.Length > 40) throw new ArgumentException("El código es demasiado largo.", nameof(codigo));
        return new CuentaDeDinero
        {
            Id = id ?? Guid.CreateVersion7(),
            LocalId = localId,
            Nombre = nombreLimpio,
            Codigo = codigoLimpio,
            EsEfectivo = esEfectivo,
            Activa = activa,
        };
    }

    public void Renombrar(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) throw new ArgumentException("El nombre es obligatorio.", nameof(nombre));
        var limpio = nombre.Trim();
        if (limpio.Length > 60) throw new ArgumentException("El nombre es demasiado largo.", nameof(nombre));
        Nombre = limpio;
    }
}
