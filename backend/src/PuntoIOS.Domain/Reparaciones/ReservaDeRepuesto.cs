namespace PuntoIOS.Domain.Reparaciones;

/// <summary>Estados de una reserva de repuesto (S30a): nace reservada y termina consumida o liberada.</summary>
public static class EstadosDeReservaDeRepuesto
{
    /// <summary>El repuesto está reservado para la reparación.</summary>
    public const string Reservada = "reservada";

    /// <summary>Se consumió en la reparación (movimiento <c>consumo_reparacion</c>).</summary>
    public const string Consumida = "consumida";

    /// <summary>Se liberó: la orden se rechazó, no se realizó, se canceló o se reemplazó el presupuesto.</summary>
    public const string Liberada = "liberada";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Reservada] = "Reservada",
        [Consumida] = "Consumida",
        [Liberada] = "Liberada",
    };

    public static string Nombre(string estado) => Catalogo.GetValueOrDefault(estado, estado);
}

/// <summary>
/// Reserva de un repuesto del stock para una orden (S30a). Al aprobar el presupuesto se crea una reserva por ítem del stock:
/// <see cref="Cantidad"/> es lo que pide la reparación y <see cref="CantidadReservada"/> lo que se pudo apartar del stock
/// (si no alcanzaba, queda <see cref="Faltante"/>). Al terminar la reparación se consume (movimiento
/// <c>consumo_reparacion</c>); si la orden se rechaza, no se realiza, se cancela o se reemplaza el presupuesto, se libera.
/// La descripción es una copia de la del ítem al aprobar: la reserva no cambia aunque el repuesto cambie después.
/// </summary>
public sealed class ReservaDeRepuesto
{
    public const int CantidadMaxima = 20;
    public const int LargoMaximoDescripcion = 200;

    private ReservaDeRepuesto()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid OrdenId { get; private set; }

    public Guid VersionPresupuestoId { get; private set; }

    public Guid VarianteId { get; private set; }

    public Guid ProductoId { get; private set; }

    /// <summary>Descripción del repuesto al aprobar ("Pantalla iPhone 13 · OLED").</summary>
    public string Descripcion { get; private set; } = string.Empty;

    /// <summary>Unidades que pide la reparación (1 a <see cref="CantidadMaxima"/>).</summary>
    public int Cantidad { get; private set; }

    /// <summary>Unidades que se pudieron reservar del stock (0 a <see cref="Cantidad"/>).</summary>
    public int CantidadReservada { get; private set; }

    /// <summary>Código de <see cref="EstadosDeReservaDeRepuesto"/>.</summary>
    public string Estado { get; private set; } = EstadosDeReservaDeRepuesto.Reservada;

    public DateTimeOffset CreadaEn { get; private set; }

    /// <summary>Cuándo se consumió o se liberó; null mientras siga reservada.</summary>
    public DateTimeOffset? CerradaEn { get; private set; }

    /// <summary>No se pudo apartar todo lo que la reparación necesita: falta comprar o ajustar stock.</summary>
    public bool Faltante => CantidadReservada < Cantidad;

    public static ReservaDeRepuesto Crear(
        Guid localId,
        Guid ordenId,
        Guid versionPresupuestoId,
        Guid varianteId,
        Guid productoId,
        string? descripcion,
        int cantidad,
        int cantidadReservada,
        DateTimeOffset ahora)
    {
        if (cantidad is < 1 or > CantidadMaxima)
        {
            throw new ArgumentException($"La cantidad va de 1 a {CantidadMaxima}.", nameof(cantidad));
        }

        if (cantidadReservada < 0 || cantidadReservada > cantidad)
        {
            throw new ArgumentException("Lo reservado no puede ser negativo ni superar lo que pide la reparación.", nameof(cantidadReservada));
        }

        var texto = (descripcion ?? string.Empty).Trim();
        if (texto.Length is 0 or > LargoMaximoDescripcion)
        {
            throw new ArgumentException(
                $"La descripción de la reserva tiene que tener entre 1 y {LargoMaximoDescripcion} caracteres.", nameof(descripcion));
        }

        return new ReservaDeRepuesto
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            OrdenId = ordenId,
            VersionPresupuestoId = versionPresupuestoId,
            VarianteId = varianteId,
            ProductoId = productoId,
            Descripcion = texto,
            Cantidad = cantidad,
            CantidadReservada = cantidadReservada,
            Estado = EstadosDeReservaDeRepuesto.Reservada,
            CreadaEn = ahora,
        };
    }

    /// <summary>Marca la reserva como consumida (el movimiento de stock ya se registró).</summary>
    public void Consumir(DateTimeOffset ahora) => Cerrar(EstadosDeReservaDeRepuesto.Consumida, ahora);

    /// <summary>Marca la reserva como liberada (el stock reservado ya se devolvió).</summary>
    public void Liberar(DateTimeOffset ahora) => Cerrar(EstadosDeReservaDeRepuesto.Liberada, ahora);

    private void Cerrar(string estado, DateTimeOffset ahora)
    {
        if (Estado != EstadosDeReservaDeRepuesto.Reservada)
        {
            throw new InvalidOperationException("Esta reserva de repuesto ya está cerrada.");
        }

        Estado = estado;
        CerradaEn = ahora;
    }
}
