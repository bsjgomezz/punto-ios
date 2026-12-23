using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Domain.Celulares;

/// <summary>
/// Estados de una reserva de celular (Fase 9). Nace activa; termina convertida (se vendió), vencida (el vigilante) o
/// cancelada (el personal). Los tres son finales.
/// </summary>
public static class EstadosDeReserva
{
    public const string Activa = "activa";
    public const string Convertida = "convertida";
    public const string Vencida = "vencida";
    public const string Cancelada = "cancelada";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Activa] = "Activa",
        [Convertida] = "Convertida en venta",
        [Vencida] = "Vencida",
        [Cancelada] = "Cancelada",
    };
}

/// <summary>
/// Qué pasa con la seña. Pendiente mientras la reserva está activa; al vencer o cancelar queda por decidir hasta que el
/// local la marca devuelta o retenida (una sola vez); al vender queda aplicada como parte del pago.
/// </summary>
public static class DestinosDeSena
{
    public const string Pendiente = "pendiente";
    public const string PorDecidir = "por_decidir";
    public const string Devuelta = "devuelta";
    public const string Retenida = "retenida";
    public const string Aplicada = "aplicada";

    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [Pendiente] = "Pendiente",
        [PorDecidir] = "Por decidir",
        [Devuelta] = "Devuelta",
        [Retenida] = "Retenida",
        [Aplicada] = "Aplicada a la venta",
    };

    /// <summary>Los destinos que el personal puede elegir para una seña por decidir.</summary>
    public static bool EsDecision(string? destino) => destino is Devuelta or Retenida;
}

/// <summary>
/// Reserva de un celular en venta con seña (Fase 9, S24), por local. Solo la hace el personal: el celular pasa de
/// disponible a reservado en la misma operación, con el precio de ese momento copiado (<see cref="PrecioAcordado"/>). Una
/// sola reserva activa por celular (la base lo garantiza con un índice único filtrado). Montos en pesos.
/// </summary>
public sealed class ReservaDeCelular
{
    public const int LargoMaximoNota = 500;
    public const int LargoMinimoMotivo = 3;
    public const int LargoMaximoMotivo = 200;

    /// <summary>Lo más lejos que puede quedar el vencimiento, contado desde que se creó la reserva.</summary>
    public static readonly TimeSpan DuracionMaxima = TimeSpan.FromDays(30);

    /// <summary>Lo menos que le queda a una reserva cuando se deshace su venta.</summary>
    public static readonly TimeSpan PlazoAlReabrir = TimeSpan.FromHours(24);

    private ReservaDeCelular()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    public Guid CelularId { get; private set; }

    /// <summary>Ficha del cliente que reservó (obligatoria; no anulada al reservar).</summary>
    public Guid ClienteId { get; private set; }

    /// <summary>Copia del precio de venta del celular al reservar.</summary>
    public decimal PrecioAcordado { get; private set; }

    /// <summary>Mayor a cero y hasta el precio acordado.</summary>
    public decimal MontoSena { get; private set; }

    /// <summary>Código de <see cref="MetodosDePago"/>.</summary>
    public string MetodoPagoSena { get; private set; } = string.Empty;

    public DateTimeOffset CreadaEn { get; private set; }

    public Guid? CreadaPorUsuarioId { get; private set; }

    public DateTimeOffset VenceEn { get; private set; }

    public string? Nota { get; private set; }

    /// <summary>Código de <see cref="EstadosDeReserva"/>.</summary>
    public string Estado { get; private set; } = EstadosDeReserva.Activa;

    /// <summary>Código de <see cref="DestinosDeSena"/>.</summary>
    public string DestinoSena { get; private set; } = DestinosDeSena.Pendiente;

    public DateTimeOffset? CanceladaEn { get; private set; }

    public Guid? CanceladaPorUsuarioId { get; private set; }

    public string? MotivoCancelacion { get; private set; }

    /// <summary>Cuándo la venció el vigilante (sin usuario).</summary>
    public DateTimeOffset? VencidaEn { get; private set; }

    /// <summary>Cuándo se convirtió en venta.</summary>
    public DateTimeOffset? ConvertidaEn { get; private set; }

    /// <summary>Cuándo se decidió la seña (devuelta o retenida) y quién.</summary>
    public DateTimeOffset? DecididaEn { get; private set; }

    public Guid? DecididaPorUsuarioId { get; private set; }

    public bool EstaActiva => Estado == EstadosDeReserva.Activa;

    /// <summary>Seña: mayor a cero, hasta 2 decimales y sin superar el precio acordado.</summary>
    public static bool MontoSenaEsValido(decimal monto, decimal precioAcordado) =>
        monto > 0 && decimal.Round(monto, 2) == monto && monto <= precioAcordado;

    public static bool MetodoDePagoEsValido(string? metodo) => metodo is not null && MetodosDePago.Catalogo.ContainsKey(metodo);

    /// <summary>Vencimiento válido: después de <paramref name="ahora"/> y a lo sumo 30 días después de creada.</summary>
    public static bool VencimientoEsValido(DateTimeOffset venceEn, DateTimeOffset creadaEn, DateTimeOffset ahora) =>
        venceEn > ahora && venceEn <= creadaEn + DuracionMaxima;

    public static bool NotaEsValida(string? nota) => (nota?.Trim().Length ?? 0) <= LargoMaximoNota;

    public static bool MotivoEsValido(string? motivo) =>
        motivo?.Trim().Length is >= LargoMinimoMotivo and <= LargoMaximoMotivo;

    /// <summary>
    /// Reserva el celular: tiene que estar disponible y con precio, y pasa a reservado. El vencimiento se guarda en UTC. Lanza
    /// <see cref="InvalidOperationException"/> si el celular no se puede reservar y <see cref="ArgumentException"/> si la
    /// seña, el método de pago, el vencimiento o la nota no son válidos.
    /// </summary>
    public static ReservaDeCelular Crear(
        CelularEnVenta celular,
        Guid clienteId,
        decimal montoSena,
        string metodoPagoSena,
        DateTimeOffset venceEn,
        string? nota,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(celular);
        venceEn = venceEn.ToUniversalTime();
        if (celular.Estado != EstadosDeCelular.Disponible || celular.PrecioVenta is not { } precio)
        {
            throw new InvalidOperationException("Solo se reserva un celular disponible y con precio de venta.");
        }

        if (clienteId == Guid.Empty)
        {
            throw new ArgumentException("El cliente es obligatorio.", nameof(clienteId));
        }

        if (!MontoSenaEsValido(montoSena, precio))
        {
            throw new ArgumentException("La seña tiene que ser mayor a cero y no superar el precio.", nameof(montoSena));
        }

        if (!MetodoDePagoEsValido(metodoPagoSena))
        {
            throw new ArgumentException("El método de pago no existe.", nameof(metodoPagoSena));
        }

        if (!VencimientoEsValido(venceEn, ahora, ahora))
        {
            throw new ArgumentException("El vencimiento tiene que ser futuro y como mucho a 30 días.", nameof(venceEn));
        }

        if (!NotaEsValida(nota))
        {
            throw new ArgumentException($"La nota admite hasta {LargoMaximoNota} caracteres.", nameof(nota));
        }

        celular.MarcarReservado();
        return new ReservaDeCelular
        {
            Id = Guid.CreateVersion7(),
            LocalId = celular.LocalId,
            CelularId = celular.Id,
            ClienteId = clienteId,
            PrecioAcordado = precio,
            MontoSena = montoSena,
            MetodoPagoSena = metodoPagoSena,
            CreadaEn = ahora,
            CreadaPorUsuarioId = usuarioId,
            VenceEn = venceEn,
            Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim(),
            Estado = EstadosDeReserva.Activa,
            DestinoSena = DestinosDeSena.Pendiente,
        };
    }

    /// <summary>La reserva sigue activa pero ya pasó su vencimiento (el vigilante la vence).</summary>
    public bool Vencida(DateTimeOffset ahora) => EstaActiva && VenceEn < ahora;

    /// <summary>
    /// Cambia el vencimiento de una reserva activa (misma regla que al crearla) y devuelve el anterior. Lanza
    /// <see cref="InvalidOperationException"/> si no está activa y <see cref="ArgumentException"/> si el vencimiento no es válido.
    /// </summary>
    public DateTimeOffset Extender(DateTimeOffset venceEn, DateTimeOffset ahora)
    {
        ExigirActiva();
        venceEn = venceEn.ToUniversalTime();
        if (!VencimientoEsValido(venceEn, CreadaEn, ahora))
        {
            throw new ArgumentException("El vencimiento tiene que ser futuro y como mucho a 30 días de la reserva.", nameof(venceEn));
        }

        var anterior = VenceEn;
        VenceEn = venceEn;
        return anterior;
    }

    /// <summary>
    /// El personal cancela la reserva activa (motivo de 3 a 200): la seña queda por decidir y el celular, oculto (fuera de
    /// la tienda) hasta que se vuelva a publicar.
    /// </summary>
    public void Cancelar(CelularEnVenta celular, string motivo, Guid? usuarioId, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(celular);
        ExigirActiva();
        ExigirCelular(celular);
        if (!MotivoEsValido(motivo))
        {
            throw new ArgumentException(
                $"El motivo tiene que tener entre {LargoMinimoMotivo} y {LargoMaximoMotivo} caracteres.", nameof(motivo));
        }

        Estado = EstadosDeReserva.Cancelada;
        DestinoSena = DestinosDeSena.PorDecidir;
        CanceladaEn = ahora;
        CanceladaPorUsuarioId = usuarioId;
        MotivoCancelacion = motivo.Trim();
        if (celular.Estado == EstadosDeCelular.Reservado)
        {
            celular.LiberarReserva();
        }
    }

    /// <summary>
    /// El vigilante vence una reserva activa cuyo vencimiento ya pasó: la seña queda por decidir y el celular, si sigue
    /// reservado, queda oculto hasta que se vuelva a publicar. Lanza <see cref="InvalidOperationException"/> si no está
    /// activa o no venció.
    /// </summary>
    public void Vencer(CelularEnVenta celular, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(celular);
        ExigirCelular(celular);
        if (!Vencida(ahora))
        {
            throw new InvalidOperationException("La reserva no está vencida.");
        }

        Estado = EstadosDeReserva.Vencida;
        DestinoSena = DestinosDeSena.PorDecidir;
        VencidaEn = ahora;
        if (celular.Estado == EstadosDeCelular.Reservado)
        {
            celular.LiberarReserva();
        }
    }

    /// <summary>
    /// El local decide la seña de una reserva vencida o cancelada: devuelta o retenida, una sola vez. Lanza
    /// <see cref="InvalidOperationException"/> si no está por decidir y <see cref="ArgumentException"/> si el destino no es
    /// uno de esos dos.
    /// </summary>
    public void DecidirSena(string destino, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (!DestinosDeSena.EsDecision(destino))
        {
            throw new ArgumentException("La seña solo puede quedar devuelta o retenida.", nameof(destino));
        }

        if (DestinoSena != DestinosDeSena.PorDecidir)
        {
            throw new InvalidOperationException("La seña de esta reserva no está por decidir.");
        }

        DestinoSena = destino;
        DecididaEn = ahora;
        DecididaPorUsuarioId = usuarioId;
    }

    /// <summary>
    /// Se deshizo la venta en la que se había convertido: vuelve a estar activa y la seña, pendiente. Conserva su vencimiento, con
    /// <see cref="PlazoAlReabrir"/> como mínimo: si no, el vigilante la vencería antes de poder venderlo bien.
    /// </summary>
    internal void Reabrir(DateTimeOffset ahora)
    {
        if (Estado != EstadosDeReserva.Convertida)
        {
            throw new InvalidOperationException("La reserva no se había convertido en una venta.");
        }

        Estado = EstadosDeReserva.Activa;
        DestinoSena = DestinosDeSena.Pendiente;
        ConvertidaEn = null;
        var minimo = ahora + PlazoAlReabrir;
        VenceEn = VenceEn < minimo ? minimo : VenceEn;
    }

    /// <summary>Se vendió el celular con esta reserva activa: queda convertida y la seña, aplicada a la venta.</summary>
    internal void Convertir(DateTimeOffset ahora)
    {
        ExigirActiva();
        Estado = EstadosDeReserva.Convertida;
        DestinoSena = DestinosDeSena.Aplicada;
        ConvertidaEn = ahora;
    }

    private void ExigirActiva()
    {
        if (!EstaActiva)
        {
            throw new InvalidOperationException("La reserva no está activa.");
        }
    }

    private void ExigirCelular(CelularEnVenta celular)
    {
        if (celular.Id != CelularId)
        {
            throw new ArgumentException("El celular no es el de la reserva.", nameof(celular));
        }
    }
}
