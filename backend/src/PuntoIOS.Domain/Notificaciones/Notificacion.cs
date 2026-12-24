using System.Text;

namespace PuntoIOS.Domain.Notificaciones;

/// <summary>Qué pasó para que llegue una notificación. El frontend puede elegir ícono o estilo según el tipo.</summary>
public static class TiposDeNotificacion
{
    /// <summary>El cliente aprobó o rechazó el presupuesto desde el portal público.</summary>
    public const string PresupuestoRespondidoPortal = "presupuesto_respondido_portal";

    /// <summary>Se creó una versión nueva del presupuesto (lista para enviarle al cliente).</summary>
    public const string PresupuestoCreado = "presupuesto_creado";

    /// <summary>La orden cambió de estado (si una acción encadena varias transiciones, se avisa solo el estado final).</summary>
    public const string EstadoCambiado = "estado_cambiado";

    /// <summary>Se recibió un equipo y se le asignó a un técnico.</summary>
    public const string EquipoRecibido = "equipo_recibido";

    /// <summary>Llegó un pedido de reparación desde la web (S23.4).</summary>
    public const string PedidoWeb = "pedido_web";

    /// <summary>Venció el plazo de retiro de una orden (S23.5).</summary>
    public const string PlazoVencido = "plazo_vencido";

    /// <summary>Una variante de accesorio cruzó hacia abajo su stock mínimo (S23.9).</summary>
    public const string StockBajo = "stock_bajo";

    /// <summary>Al aprobar un presupuesto no alcanzaba el stock de un repuesto (S30a): hay que comprar o ajustar.</summary>
    public const string RepuestoFaltante = "repuesto_faltante";

    /// <summary>Un cliente hizo un pedido en la tienda (S23.10).</summary>
    public const string PedidoTienda = "pedido_tienda";

    /// <summary>El cliente subió el comprobante de una transferencia: hay que confirmarlo o rechazarlo.</summary>
    public const string PagoInformado = "pago_informado";

    /// <summary>Pasó un día y nadie revisó el comprobante de un pedido.</summary>
    public const string ComprobanteSinRevisar = "comprobante_sin_revisar";

    /// <summary>Nadie revisó el comprobante y el iPhone del pedido volvió a la venta.</summary>
    public const string IphoneLiberado = "iphone_liberado";

    /// <summary>Venció la reserva de un celular (Fase 9): hay que decidir qué hacer con la seña.</summary>
    public const string ReservaVencida = "reserva_vencida";

    /// <summary>Un cliente pidió una cotización de canje (plan canje).</summary>
    public const string CanjeNuevo = "canje_nuevo";

    /// <summary>El cliente aceptó o rechazó la oferta de canje.</summary>
    public const string CanjeRespondido = "canje_respondido";

    /// <summary>Un cliente publicó un comentario en la web.</summary>
    public const string ComentarioNuevo = "comentario_nuevo";

    /// <summary>Un Administrador deshizo una entrega o una venta ya cobrada.</summary>
    public const string EntregaDeshecha = "entrega_deshecha";

    public static readonly IReadOnlySet<string> Todos = new HashSet<string>(StringComparer.Ordinal)
    {
        PresupuestoRespondidoPortal, PresupuestoCreado, EstadoCambiado, EquipoRecibido, PedidoWeb, PlazoVencido, StockBajo,
        PedidoTienda, ReservaVencida, RepuestoFaltante, CanjeNuevo, CanjeRespondido, PagoInformado,
        ComentarioNuevo, EntregaDeshecha, ComprobanteSinRevisar, IphoneLiberado,
    };
}

/// <summary>
/// Aviso interno para un usuario del personal. Se crea en la misma transacción que la acción que la origina, así nunca
/// hay un aviso de algo que no pasó (ni algo que pasó sin su aviso). Cada notificación es de UN destinatario: leerla no
/// afecta a las de los demás.
/// </summary>
public sealed class Notificacion
{
    public const int LargoMaximoTipo = 50;
    public const int LargoMaximoTitulo = 120;
    public const int LargoMaximoTexto = 500;
    public const int LargoMaximoEnlace = 200;

    /// <summary>Se agrega al final de un título o texto recortado, para que se note que sigue.</summary>
    public const string Puntos = "…";

    private Notificacion()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>Destinatario. Cada usuario ve y marca solo las suyas.</summary>
    public Guid UsuarioId { get; private set; }

    /// <summary>Uno de <see cref="TiposDeNotificacion"/>.</summary>
    public string Tipo { get; private set; } = string.Empty;

    public string Titulo { get; private set; } = string.Empty;

    public string Texto { get; private set; } = string.Empty;

    /// <summary>Ruta relativa del frontend a la que lleva el aviso (p. ej. <c>/reparaciones/{id}</c>).</summary>
    public string Enlace { get; private set; } = string.Empty;

    /// <summary>
    /// Entidad de la que habla el aviso (una orden de reparación, el producto en el stock bajo, el pedido de la tienda o el
    /// celular cuya reserva venció).
    /// </summary>
    public Guid? EntidadId { get; private set; }

    public DateTimeOffset CreadaEn { get; private set; }

    /// <summary>Cuándo la leyó el destinatario por primera vez; null si todavía no la leyó.</summary>
    public DateTimeOffset? LeidaEn { get; private set; }

    /// <summary>
    /// Crea el aviso. Título y texto se arman con datos cargados por usuarios (nombres, modelo, problema informado) que
    /// pueden ser largos: si se pasan del máximo se RECORTAN (con "…") en lugar de fallar, porque un aviso nunca debe
    /// hacer fallar la acción que lo origina. Lo que sí es un error de programación (destinatario o local vacíos, tipo
    /// desconocido, título o texto vacíos, enlace que no es una ruta relativa válida) lanza <see cref="ArgumentException"/>.
    /// Los espacios y saltos de línea seguidos se juntan en un solo espacio: el aviso se muestra en una o dos líneas.
    /// </summary>
    public static Notificacion Crear(
        Guid localId,
        Guid usuarioId,
        string tipo,
        string titulo,
        string texto,
        string enlace,
        Guid? entidadId,
        DateTimeOffset ahora)
    {
        if (localId == Guid.Empty)
        {
            throw new ArgumentException("El local es obligatorio.", nameof(localId));
        }

        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El destinatario es obligatorio.", nameof(usuarioId));
        }

        if (tipo is null || !TiposDeNotificacion.Todos.Contains(tipo))
        {
            throw new ArgumentException("El tipo de notificación no existe.", nameof(tipo));
        }

        var tituloLimpio = Recortar(titulo, LargoMaximoTitulo);
        if (tituloLimpio.Length == 0)
        {
            throw new ArgumentException("El título es obligatorio.", nameof(titulo));
        }

        var textoLimpio = Recortar(texto, LargoMaximoTexto);
        if (textoLimpio.Length == 0)
        {
            throw new ArgumentException("El texto es obligatorio.", nameof(texto));
        }

        // Un enlace recortado llevaría a cualquier lado: acá no se recorta, se rechaza. Siempre lo arma el sistema.
        var enlaceLimpio = (enlace ?? string.Empty).Trim();
        if (enlaceLimpio.Length == 0 || enlaceLimpio.Length > LargoMaximoEnlace
            || !enlaceLimpio.StartsWith('/') || enlaceLimpio.StartsWith("//", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"El enlace debe ser una ruta relativa que empiece con \"/\" (hasta {LargoMaximoEnlace} caracteres).", nameof(enlace));
        }

        return new Notificacion
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            UsuarioId = usuarioId,
            Tipo = tipo,
            Titulo = tituloLimpio,
            Texto = textoLimpio,
            Enlace = enlaceLimpio,
            EntidadId = entidadId,
            CreadaEn = ahora,
        };
    }

    /// <summary>Idempotente: si ya estaba leída conserva la hora de la primera lectura.</summary>
    public void MarcarLeida(DateTimeOffset ahora)
    {
        LeidaEn ??= ahora;
    }

    /// <summary>
    /// Junta los espacios en blanco seguidos (incluidos saltos de línea) en uno solo, saca los de los extremos y, si el
    /// resultado se pasa de <paramref name="maximo"/>, lo corta y agrega "…" sin pasarse del máximo. No corta a la mitad
    /// de un carácter compuesto por dos unidades UTF-16 (p. ej. un emoji).
    /// </summary>
    public static string Recortar(string? valor, int maximo)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return string.Empty;
        }

        var compacto = new StringBuilder(valor.Length);
        var espacioPendiente = false;
        foreach (var caracter in valor.Trim())
        {
            if (char.IsWhiteSpace(caracter))
            {
                espacioPendiente = true;
                continue;
            }

            if (espacioPendiente)
            {
                compacto.Append(' ');
                espacioPendiente = false;
            }

            compacto.Append(caracter);
        }

        var limpio = compacto.ToString();
        if (limpio.Length <= maximo)
        {
            return limpio;
        }

        var corte = maximo - Puntos.Length;
        if (corte > 0 && char.IsHighSurrogate(limpio[corte - 1]))
        {
            corte--;
        }

        return limpio[..corte].TrimEnd() + Puntos;
    }
}
