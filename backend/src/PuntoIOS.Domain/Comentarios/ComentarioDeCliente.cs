using System.Globalization;

namespace PuntoIOS.Domain.Comentarios;

/// <summary>De qué salió el comentario. Un celular vendido en un pedido o en el mostrador se comenta con ellos, no aparte.</summary>
public static class TiposDeCompra
{
    public const string Reparacion = "reparacion";

    /// <summary>Pedido de la tienda web.</summary>
    public const string Pedido = "pedido";

    /// <summary>Venta de mostrador.</summary>
    public const string Venta = "venta";

    /// <summary>Venta de un celular suelta, hecha a mano desde su ficha.</summary>
    public const string Celular = "celular";

    public static readonly IReadOnlySet<string> Todos =
        new HashSet<string>(StringComparer.Ordinal) { Reparacion, Pedido, Venta, Celular };
}

/// <summary>Lo único que se cuenta en la web sobre la compra.</summary>
public static class MotivosDeComentario
{
    public const string Reparacion = "reparacion";
    public const string Compra = "compra";
}

/// <summary>
/// La compra o reparación que se comenta. <c>Numero</c>: el de la orden, el pedido o la venta (un celular suelto no tiene).
/// <c>Titulo</c>: cómo la reconoce el cliente. <c>Equipo</c>: marca y modelo, solo en una reparación. <c>Fecha</c>: cuándo se
/// entregó o se vendió.
/// </summary>
public sealed record CompraComentada(string Tipo, Guid Id, string? Numero, string Titulo, string? Equipo, DateTimeOffset Fecha);

/// <summary>
/// Comentario de un cliente sobre una compra o reparación suya ya entregada, por local. Se publica en el momento y no se
/// edita. Hay uno por compra, sin contar los que borró el propio cliente (índice único), venga de la cuenta o del código de
/// seguimiento. El nombre público, el título, el número y el equipo quedan copiados al comentar.
/// <para>
/// Hay dos formas de que deje de verse, y no se mezclan: lo borra el cliente (no vuelve, y puede escribir otro) o lo quita
/// el local (se puede volver a mostrar, y el cliente no puede escribir otro ni borrarlo). Además, el de una venta que después
/// se anuló no se publica: eso lo mira la consulta.
/// </para>
/// </summary>
public sealed class ComentarioDeCliente
{
    public const int EstrellasMinimas = 1;
    public const int EstrellasMaximas = 5;
    public const int LargoMaximoTitulo = 200;
    public const int LargoMaximoNumero = 20;

    /// <summary>Marca (50), un espacio y modelo (100).</summary>
    public const int LargoMaximoEquipo = 151;

    /// <summary>Comentarios que puede escribir una misma persona en <see cref="VentanaDelMaximo"/>, contando los que borró.</summary>
    public const int MaximoPorPersona = 10;

    public static readonly TimeSpan VentanaDelMaximo = TimeSpan.FromDays(1);

    /// <summary>Argentina, sin horario de verano.</summary>
    private static readonly TimeSpan HusoHorario = TimeSpan.FromHours(-3);

    private ComentarioDeCliente()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>Código de <see cref="TiposDeCompra"/>.</summary>
    public string Tipo { get; private set; } = string.Empty;

    /// <summary>Id de la orden, el pedido, la venta de mostrador o la venta de celular, según <see cref="Tipo"/>.</summary>
    public Guid ReferenciaId { get; private set; }

    public string? Numero { get; private set; }

    public string Titulo { get; private set; } = string.Empty;

    /// <summary>Marca y modelo del equipo reparado; null en una compra.</summary>
    public string? Equipo { get; private set; }

    /// <summary>Cuenta que lo escribió, o null si vino por el código de seguimiento.</summary>
    public Guid? CuentaClienteId { get; private set; }

    /// <summary>Ficha de cliente de quien lo escribió, si tenía.</summary>
    public Guid? ClienteId { get; private set; }

    /// <summary>El nombre tal como se publica (<see cref="NombrePublico"/>).</summary>
    public string Nombre { get; private set; } = string.Empty;

    public int Estrellas { get; private set; }

    /// <summary>Texto plano: quien lo muestre no lo interpreta como HTML.</summary>
    public string Texto { get; private set; } = string.Empty;

    /// <summary>Nombre, texto, título y número en minúsculas y sin tildes, para buscar en el panel.</summary>
    public string TextoBusqueda { get; private set; } = string.Empty;

    public DateTimeOffset CreadoEn { get; private set; }

    public DateTimeOffset? BorradoPorElClienteEn { get; private set; }

    public DateTimeOffset? QuitadoEn { get; private set; }

    public Guid? QuitadoPorUsuarioId { get; private set; }

    public bool FueQuitado => QuitadoEn is not null;

    public bool EstaVisible => QuitadoEn is null && BorradoPorElClienteEn is null;

    public string Motivo => Tipo == TiposDeCompra.Reparacion ? MotivosDeComentario.Reparacion : MotivosDeComentario.Compra;

    /// <summary>El número de la orden en una reparación; null en el resto.</summary>
    public long? NumeroDeOrden => NumeroDeOrdenDe(Tipo, Numero);

    /// <summary>"2026-12": el mes en que se escribió, en hora de Argentina.</summary>
    public string Mes => CreadoEn.ToOffset(HusoHorario).ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public static long? NumeroDeOrdenDe(string tipo, string? numero) =>
        tipo == TiposDeCompra.Reparacion && long.TryParse(numero, NumberStyles.None, CultureInfo.InvariantCulture, out var orden)
            ? orden
            : null;

    public static bool EstrellasSonValidas(decimal? estrellas) =>
        estrellas is >= EstrellasMinimas and <= EstrellasMaximas && decimal.Truncate(estrellas.Value) == estrellas;

    /// <summary>
    /// Publica el comentario. Lanza <see cref="ArgumentException"/> si el tipo de compra no existe, las estrellas no van de 1
    /// a 5 o el texto (ya limpio) no es válido o lleva un enlace: el caso de uso lo revisa antes para responder cada error.
    /// </summary>
    public static ComentarioDeCliente Crear(
        Guid localId,
        CompraComentada compra,
        Guid? cuentaClienteId,
        Guid? clienteId,
        string nombrePublico,
        int estrellas,
        string texto,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(compra);
        if (!TiposDeCompra.Todos.Contains(compra.Tipo))
        {
            throw new ArgumentException("El tipo de compra no existe.", nameof(compra));
        }

        if (!EstrellasSonValidas(estrellas))
        {
            throw new ArgumentException("Las estrellas van de 1 a 5.", nameof(estrellas));
        }

        if (!TextoDeComentario.EsValido(texto) || TextoDeComentario.TieneEnlace(texto))
        {
            throw new ArgumentException("El texto no es válido.", nameof(texto));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(nombrePublico);
        return new ComentarioDeCliente
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Tipo = compra.Tipo,
            ReferenciaId = compra.Id,
            Numero = compra.Numero,
            Titulo = Notificaciones.Notificacion.Recortar(compra.Titulo, LargoMaximoTitulo),
            Equipo = compra.Tipo == TiposDeCompra.Reparacion ? compra.Equipo : null,
            CuentaClienteId = cuentaClienteId,
            ClienteId = clienteId,
            Nombre = nombrePublico,
            Estrellas = estrellas,
            Texto = texto,
            TextoBusqueda = Accesorios.Producto.NormalizarParaBusqueda($"{nombrePublico} {texto} {compra.Titulo} {compra.Numero}"),
            CreadoEn = ahora,
        };
    }

    /// <summary>El cliente borra el suyo: no vuelve y puede escribir otro. No se puede si lo quitó el local.</summary>
    public void BorrarPorElCliente(DateTimeOffset ahora)
    {
        if (!EstaVisible)
        {
            throw new InvalidOperationException("El comentario ya no está publicado.");
        }

        BorradoPorElClienteEn = ahora;
    }

    /// <summary>El local lo saca de la web. Devuelve si cambió algo (repetir no cambia quién ni cuándo).</summary>
    public bool Quitar(Guid? usuarioId, DateTimeOffset ahora)
    {
        ExigirNoBorradoPorElCliente();
        if (FueQuitado)
        {
            return false;
        }

        QuitadoEn = ahora;
        QuitadoPorUsuarioId = usuarioId;
        return true;
    }

    /// <summary>El local deshace <see cref="Quitar"/>. Devuelve si cambió algo.</summary>
    public bool VolverAMostrar()
    {
        ExigirNoBorradoPorElCliente();
        if (!FueQuitado)
        {
            return false;
        }

        QuitadoEn = null;
        QuitadoPorUsuarioId = null;
        return true;
    }

    private void ExigirNoBorradoPorElCliente()
    {
        if (BorradoPorElClienteEn is not null)
        {
            throw new InvalidOperationException("El comentario lo borró el cliente.");
        }
    }
}
