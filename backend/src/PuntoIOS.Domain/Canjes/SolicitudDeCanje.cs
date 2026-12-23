using System.Globalization;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Domain.Canjes;

/// <summary>Imagen que sube el cliente con la solicitud (el caso de uso ya reconoció el formato por su contenido).</summary>
public sealed record ImagenNuevaDeCanje(string Tipo, string Extension, string TipoContenido, long Tamano);

/// <summary>
/// Imagen guardada de la solicitud: la captura del historial (<c>Orden</c> 0) o una foto (<c>Orden</c> 1..n). El archivo
/// vive en el almacén en <see cref="Ruta"/> (<c>canjes/{solicitudId}/{imagenId}.{ext}</c>), que genera siempre el sistema.
/// </summary>
public sealed record ImagenDeCanje(Guid Id, string Tipo, string Ruta, string TipoContenido, long Tamano, int Orden);

/// <summary>
/// Oferta del local por el equipo: monto en pesos, nota y plazo (día de Argentina, inclusive). La vigente es la de mayor
/// número; las anteriores quedan como historial. <c>Respuesta</c> es un código de <see cref="RespuestasDeOferta"/> o null.
/// </summary>
public sealed record OfertaDeCanje(
    int Numero,
    decimal Monto,
    string? Nota,
    DateOnly PlazoHasta,
    DateTimeOffset CreadaEn,
    Guid? CreadaPorUsuarioId,
    string? Respuesta,
    DateTimeOffset? RespondidaEn);

/// <summary>Datos del equipo que carga el cliente. <c>Imei</c> puede venir con espacios o guiones (se normaliza).</summary>
public sealed record DatosDeCanje(
    string Modelo,
    string Almacenamiento,
    int PorcentajeBateria,
    string Imei,
    bool SinHistorialDePiezas,
    string? Comentario);

/// <summary>
/// Solicitud de canje (plan canje), por local: un cliente con cuenta ofrece su iPhone usado como parte de pago y el local
/// lo cotiza a mano. Los datos del cliente son una copia del perfil al momento de pedir. El IMEI completo es obligatorio
/// (15 dígitos con Luhn) y solo lo ven el cliente dueño y el personal con permiso.
/// <para>
/// Estados en <see cref="EstadosDeCanje"/>. Una oferta con el plazo finalizado no cambia el estado (no hay vigilante):
/// solo impide aceptarla. Nada se da de baja solo; el local cierra la solicitud a mano.
/// </para>
/// </summary>
public sealed class SolicitudDeCanje
{
    public const string PrefijoNumero = "CAN-";
    public const int LargoMaximoNumero = 20;
    public const int MaximoFotos = 6;
    public const long TamanoMaximoImagenBytes = 10 * 1024 * 1024;
    public const int LargoMaximoComentario = 500;
    public const int LargoMaximoNota = 500;

    /// <summary>Solicitudes abiertas (nueva, cotizada o aceptada) que puede tener una cuenta a la vez.</summary>
    public const int MaximoAbiertasPorCuenta = 3;

    /// <summary>Solicitudes que puede hacer una cuenta en 24 horas, contando las canceladas: cada una sube hasta 70 MB.</summary>
    public const int MaximoPorDiaPorCuenta = 6;

    /// <summary>El plazo de una oferta va de hoy a hoy + 30 días (días de Argentina).</summary>
    public const int DiasMaximosDePlazo = 30;

    /// <summary>Tope del monto: numeric(12,2).</summary>
    public const decimal MontoMaximo = 9_999_999_999.99m;

    public const int LargoImei = 15;

    /// <summary>Nombre y apellido de la cuenta (100 + 1 + 60) con margen.</summary>
    public const int LargoMaximoNombreCliente = 170;

    /// <summary>
    /// Nombre copiado del iPhone que le interesa: el que muestra la tienda ("iPhone 15 Pro 256 GB Natural"), modelo,
    /// almacenamiento y color de <see cref="CelularEnVenta"/> separados por espacios. Uno más largo se recorta.
    /// </summary>
    public const int LargoMaximoCelularInteresNombre =
        CelularEnVenta.LargoMaximoModelo + 1 + CelularEnVenta.LargoMaximoAlmacenamiento + 1 + CelularEnVenta.LargoMaximoColor;

    /// <summary>Largo de la columna de búsqueda del panel (número, nombre, teléfono e IMEI normalizados).</summary>
    public const int LargoMaximoTextoBusqueda = 400;

    /// <summary>Argentina: UTC−03:00, sin horario de verano. Los plazos se cuentan en sus días.</summary>
    public static readonly TimeSpan HusoHorario = TimeSpan.FromHours(-3);

    private static readonly IReadOnlyDictionary<string, string> TipoContenidoPorExtension = new Dictionary<string, string>
    {
        ["jpg"] = "image/jpeg",
        ["png"] = "image/png",
        ["webp"] = "image/webp",
    };

    private SolicitudDeCanje()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocalId { get; private set; }

    /// <summary>"CAN-000012": prefijo y 6 dígitos de la secuencia; único por local.</summary>
    public string Numero { get; private set; } = string.Empty;

    public Guid CuentaClienteId { get; private set; }

    /// <summary>Ficha de cliente vinculada a la cuenta al momento de pedir (puede no haber).</summary>
    public Guid? ClienteId { get; private set; }

    public string NombreCliente { get; private set; } = string.Empty;

    public string TelefonoCliente { get; private set; } = string.Empty;

    /// <summary>iPhone de la tienda que le interesa (opcional) y su nombre copiado en ese momento.</summary>
    public Guid? CelularInteresId { get; private set; }

    public string? CelularInteresNombre { get; private set; }

    /// <summary>Código de <see cref="ModelosDeIphone"/>.</summary>
    public string Modelo { get; private set; } = string.Empty;

    /// <summary>Capacidad tal como figura en el modelo ("128 GB").</summary>
    public string Almacenamiento { get; private set; } = string.Empty;

    /// <summary>Capacidad máxima de la batería, 0 a 100.</summary>
    public int PorcentajeBateria { get; private set; }

    /// <summary>IMEI normalizado (15 dígitos). Nunca va en un DTO público.</summary>
    public string Imei { get; private set; } = string.Empty;

    /// <summary>El cliente indicó que en su iPhone no aparece "Historial de piezas y servicios" (la captura es opcional).</summary>
    public bool SinHistorialDePiezas { get; private set; }

    public string? Comentario { get; private set; }

    /// <summary>Código de <see cref="EstadosDeCanje"/>.</summary>
    public string Estado { get; private set; } = EstadosDeCanje.Nueva;

    public List<ImagenDeCanje> Imagenes { get; private set; } = [];

    public List<OfertaDeCanje> Ofertas { get; private set; } = [];

    /// <summary>Plazo de la oferta vigente (copia, para filtrar en el panel); null sin ofertas.</summary>
    public DateOnly? PlazoVigenteHasta { get; private set; }

    /// <summary>Código de <see cref="MotivosDeCierre"/>, o null si no está cerrada.</summary>
    public string? MotivoCierre { get; private set; }

    public string? NotaCierre { get; private set; }

    public DateTimeOffset? CerradaEn { get; private set; }

    public Guid? CerradaPorUsuarioId { get; private set; }

    public DateTimeOffset? CanceladaEn { get; private set; }

    public DateTimeOffset CreadaEn { get; private set; }

    public DateTimeOffset ActualizadaEn { get; private set; }

    /// <summary>Número, nombre, teléfono (también solo sus dígitos) e IMEI en minúsculas y sin tildes, para el panel.</summary>
    public string TextoBusqueda { get; private set; } = string.Empty;

    /// <summary>La oferta de mayor número, o null si todavía no hay ofertas.</summary>
    public OfertaDeCanje? OfertaVigente => Ofertas.Count == 0 ? null : Ofertas.MaxBy(o => o.Numero);

    /// <summary>Nombre del modelo ("iPhone 13"), o el código si ya no está en la lista.</summary>
    public string ModeloNombre => ModelosDeIphone.Buscar(Modelo)?.Nombre ?? Modelo;

    /// <summary>"CAN-000012" a partir del número de la secuencia.</summary>
    public static string NumeroGenerado(long numero) =>
        PrefijoNumero + numero.ToString("D6", CultureInfo.InvariantCulture);

    /// <summary>Deja solo los dígitos ("35 693803-5643809" → "356938035643809"). Sin dígitos → null.</summary>
    public static string? NormalizarImei(string? imei)
    {
        var digitos = new string((imei ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        return digitos.Length == 0 ? null : digitos;
    }

    /// <summary>
    /// 15 dígitos (se ignoran espacios, guiones y otros separadores) con el dígito verificador de Luhn. Un texto con letras
    /// no es válido: las letras no se descartan.
    /// </summary>
    public static bool ImeiEsValido(string? imei)
    {
        if (imei is null || imei.Any(char.IsLetter))
        {
            return false;
        }

        var normalizado = NormalizarImei(imei);
        return normalizado is { Length: LargoImei } && Dispositivo.CumpleLuhn(normalizado);
    }

    /// <summary>El día de hoy en Argentina.</summary>
    public static DateOnly Hoy(DateTimeOffset ahora) => DateOnly.FromDateTime(ahora.ToOffset(HusoHorario).DateTime);

    /// <summary>El plazo va de hoy a hoy + <see cref="DiasMaximosDePlazo"/> (días de Argentina, inclusive).</summary>
    public static bool PlazoEsValido(DateOnly plazo, DateTimeOffset ahora)
    {
        var hoy = Hoy(ahora);
        return plazo >= hoy && plazo <= hoy.AddDays(DiasMaximosDePlazo);
    }

    /// <summary>Monto positivo, hasta <see cref="MontoMaximo"/> y con 2 decimales como mucho.</summary>
    public static bool MontoEsValido(decimal monto) => monto > 0 && monto <= MontoMaximo && monto == decimal.Round(monto, 2);

    /// <summary>
    /// Crea la solicitud nueva con la copia del perfil de la cuenta. Lanza <see cref="ArgumentException"/> si algún dato no
    /// es válido: perfil sin nombre o teléfono, modelo o capacidad que no existen, batería fuera de 0–100, IMEI inválido,
    /// comentario de más de 500, captura del historial faltante (salvo <c>SinHistorialDePiezas</c>) o repetida, más de 6
    /// fotos, o una imagen que no es JPG/PNG/WebP o pesa más de 10 MB.
    /// </summary>
    public static SolicitudDeCanje Crear(
        Guid localId,
        long numero,
        CuentaCliente cuenta,
        DatosDeCanje datos,
        IReadOnlyList<ImagenNuevaDeCanje> imagenes,
        (Guid Id, string Nombre)? celularInteres,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(cuenta);
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(imagenes);
        if (PedidoDeTienda.CamposFaltantesDelPerfil(cuenta).Count > 0)
        {
            throw new ArgumentException("Para pedir una cotización hace falta el nombre y el teléfono en el perfil.", nameof(cuenta));
        }

        if (ModelosDeIphone.Buscar(datos.Modelo) is null)
        {
            throw new ArgumentException("El modelo no existe.", nameof(datos));
        }

        if (!ModelosDeIphone.CapacidadValida(datos.Modelo, datos.Almacenamiento))
        {
            throw new ArgumentException("Esa capacidad no existe para el modelo.", nameof(datos));
        }

        if (datos.PorcentajeBateria is < 0 or > 100)
        {
            throw new ArgumentException("El porcentaje de batería va de 0 a 100.", nameof(datos));
        }

        if (!ImeiEsValido(datos.Imei))
        {
            throw new ArgumentException("El IMEI tiene que tener 15 dígitos válidos.", nameof(datos));
        }

        var comentario = string.IsNullOrWhiteSpace(datos.Comentario) ? null : datos.Comentario.Trim();
        if (comentario is { Length: > LargoMaximoComentario })
        {
            throw new ArgumentException($"El comentario admite hasta {LargoMaximoComentario} caracteres.", nameof(datos));
        }

        ValidarImagenes(imagenes, datos.SinHistorialDePiezas);

        string? celularNombre = null;
        if (celularInteres is { } celular)
        {
            celularNombre = Producto.Limpiar(celular.Nombre);
            if (celularNombre.Length == 0)
            {
                throw new ArgumentException("El iPhone que le interesa lleva nombre.", nameof(celularInteres));
            }

            if (celularNombre.Length > LargoMaximoCelularInteresNombre)
            {
                celularNombre = celularNombre[..LargoMaximoCelularInteresNombre].TrimEnd();
            }
        }

        var nombre = Producto.Limpiar($"{cuenta.Nombre} {cuenta.Apellido}");
        if (nombre.Length > LargoMaximoNombreCliente)
        {
            nombre = nombre[..LargoMaximoNombreCliente].TrimEnd();
        }

        var telefono = cuenta.Telefono!.Trim();
        var imei = NormalizarImei(datos.Imei)!;
        var solicitud = new SolicitudDeCanje
        {
            Id = Guid.CreateVersion7(),
            LocalId = localId,
            Numero = NumeroGenerado(numero),
            CuentaClienteId = cuenta.Id,
            ClienteId = cuenta.ClienteId,
            NombreCliente = nombre,
            TelefonoCliente = telefono,
            CelularInteresId = celularInteres?.Id,
            CelularInteresNombre = celularNombre,
            Modelo = datos.Modelo,
            Almacenamiento = datos.Almacenamiento,
            PorcentajeBateria = datos.PorcentajeBateria,
            Imei = imei,
            SinHistorialDePiezas = datos.SinHistorialDePiezas,
            Comentario = comentario,
            Estado = EstadosDeCanje.Nueva,
            CreadaEn = ahora,
            ActualizadaEn = ahora,
        };
        solicitud.Imagenes = ArmarImagenes(solicitud.Id, imagenes);
        solicitud.TextoBusqueda = ArmarTextoBusqueda(solicitud.Numero, nombre, telefono, imei);
        return solicitud;
    }

    /// <summary>
    /// Está cotizada y ya pasó el último día del plazo de la oferta vigente (en días de Argentina). No cambia el estado.
    /// </summary>
    public bool PlazoFinalizado(DateTimeOffset ahora) =>
        Estado == EstadosDeCanje.Cotizada && PlazoVigenteHasta is { } plazo && Hoy(ahora) > plazo;

    /// <summary>
    /// El local manda una oferta (desde nueva, cotizada o rechazada) y la solicitud queda cotizada con ese plazo; las
    /// anteriores quedan como historial. Lanza <see cref="InvalidOperationException"/> desde otro estado y
    /// <see cref="ArgumentException"/> si el monto, la nota o el plazo no son válidos.
    /// </summary>
    public void Ofertar(decimal monto, string? nota, DateOnly plazoHasta, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (Estado is not (EstadosDeCanje.Nueva or EstadosDeCanje.Cotizada or EstadosDeCanje.Rechazada))
        {
            throw new InvalidOperationException(
                $"No se puede mandar una oferta a una solicitud {EstadosDeCanje.Nombre(Estado).ToLowerInvariant()}.");
        }

        if (!MontoEsValido(monto))
        {
            throw new ArgumentException("El monto de la oferta no es válido.", nameof(monto));
        }

        var notaLimpia = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
        if (notaLimpia is { Length: > LargoMaximoNota })
        {
            throw new ArgumentException($"La nota admite hasta {LargoMaximoNota} caracteres.", nameof(nota));
        }

        if (!PlazoEsValido(plazoHasta, ahora))
        {
            throw new ArgumentException(
                $"El plazo tiene que ser entre hoy y dentro de {DiasMaximosDePlazo} días.", nameof(plazoHasta));
        }

        var siguiente = Ofertas.Count == 0 ? 1 : Ofertas.Max(o => o.Numero) + 1;
        Ofertas.Add(new OfertaDeCanje(siguiente, monto, notaLimpia, plazoHasta, ahora, usuarioId, null, null));
        PlazoVigenteHasta = plazoHasta;
        Estado = EstadosDeCanje.Cotizada;
        ActualizadaEn = ahora;
    }

    /// <summary>
    /// El cliente acepta la oferta que vio. Lanza <see cref="InvalidOperationException"/> si no está cotizada, si
    /// <paramref name="ofertaNumero"/> no es la vigente o si el plazo ya finalizó.
    /// </summary>
    public void Aceptar(int ofertaNumero, DateTimeOffset ahora)
    {
        ExigirOfertaVigente(ofertaNumero);
        if (PlazoFinalizado(ahora))
        {
            throw new InvalidOperationException("El plazo de la oferta ya finalizó.");
        }

        Responder(RespuestasDeOferta.Aceptada, ahora);
        Estado = EstadosDeCanje.Aceptada;
    }

    /// <summary>
    /// El cliente rechaza la oferta que vio (aunque el plazo haya finalizado). Lanza
    /// <see cref="InvalidOperationException"/> si no está cotizada o <paramref name="ofertaNumero"/> no es la vigente.
    /// </summary>
    public void Rechazar(int ofertaNumero, DateTimeOffset ahora)
    {
        ExigirOfertaVigente(ofertaNumero);
        Responder(RespuestasDeOferta.Rechazada, ahora);
        Estado = EstadosDeCanje.Rechazada;
    }

    /// <summary>
    /// El cliente la cancela (solo nueva o cotizada). Lanza <see cref="InvalidOperationException"/> desde otro estado. Deja de
    /// tener imágenes y devuelve sus rutas: quien la guarda borra los archivos después.
    /// </summary>
    public IReadOnlyList<string> Cancelar(DateTimeOffset ahora)
    {
        if (Estado is not (EstadosDeCanje.Nueva or EstadosDeCanje.Cotizada))
        {
            throw new InvalidOperationException("Solo se puede cancelar una solicitud nueva o cotizada.");
        }

        Estado = EstadosDeCanje.Cancelada;
        CanceladaEn = ahora;
        ActualizadaEn = ahora;
        var rutas = Imagenes.Select(i => i.Ruta).ToList();
        Imagenes.Clear();
        return rutas;
    }

    /// <summary>
    /// El local la cierra a mano (desde cualquier estado no final) con un motivo de <see cref="MotivosDeCierre"/>. Lanza
    /// <see cref="ArgumentException"/> si el motivo no existe o la nota pasa de 500 y
    /// <see cref="InvalidOperationException"/> si ya está cerrada o cancelada.
    /// </summary>
    public void Cerrar(string motivo, string? nota, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (motivo is null || !MotivosDeCierre.Catalogo.ContainsKey(motivo))
        {
            throw new ArgumentException("El motivo de cierre no existe.", nameof(motivo));
        }

        var notaLimpia = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
        if (notaLimpia is { Length: > LargoMaximoNota })
        {
            throw new ArgumentException($"La nota admite hasta {LargoMaximoNota} caracteres.", nameof(nota));
        }

        if (EstadosDeCanje.EsFinal(Estado))
        {
            throw new InvalidOperationException(
                $"Una solicitud {EstadosDeCanje.Nombre(Estado).ToLowerInvariant()} no se puede cerrar.");
        }

        Estado = EstadosDeCanje.Cerrada;
        MotivoCierre = motivo;
        NotaCierre = notaLimpia;
        CerradaEn = ahora;
        CerradaPorUsuarioId = usuarioId;
        ActualizadaEn = ahora;
    }

    private void ExigirOfertaVigente(int ofertaNumero)
    {
        if (Estado != EstadosDeCanje.Cotizada)
        {
            throw new InvalidOperationException("La solicitud no tiene una oferta para responder.");
        }

        if (OfertaVigente is not { } vigente || vigente.Numero != ofertaNumero)
        {
            throw new InvalidOperationException("La oferta ya no es la vigente.");
        }
    }

    private void Responder(string respuesta, DateTimeOffset ahora)
    {
        var vigente = OfertaVigente!;
        var indice = Ofertas.IndexOf(vigente);
        Ofertas = Ofertas
            .Select((o, i) => i == indice ? o with { Respuesta = respuesta, RespondidaEn = ahora } : o)
            .ToList();
        ActualizadaEn = ahora;
    }

    private static void ValidarImagenes(IReadOnlyList<ImagenNuevaDeCanje> imagenes, bool sinHistorialDePiezas)
    {
        foreach (var imagen in imagenes)
        {
            if (imagen is null || imagen.Tipo is not (TiposDeImagenDeCanje.Historial or TiposDeImagenDeCanje.Foto))
            {
                throw new ArgumentException("El tipo de imagen no existe.", nameof(imagenes));
            }

            if (imagen.Extension is null
                || !TipoContenidoPorExtension.TryGetValue(imagen.Extension, out var tipoContenido)
                || imagen.TipoContenido != tipoContenido)
            {
                throw new ArgumentException("Las imágenes tienen que ser JPG, PNG o WebP.", nameof(imagenes));
            }

            if (imagen.Tamano is <= 0 or > TamanoMaximoImagenBytes)
            {
                throw new ArgumentException("Cada imagen puede pesar hasta 10 MB.", nameof(imagenes));
            }
        }

        var historiales = imagenes.Count(i => i.Tipo == TiposDeImagenDeCanje.Historial);
        if (historiales > 1)
        {
            throw new ArgumentException("Va una sola captura del historial de piezas y servicios.", nameof(imagenes));
        }

        if (historiales == 0 && !sinHistorialDePiezas)
        {
            throw new ArgumentException("Falta la captura del historial de piezas y servicios.", nameof(imagenes));
        }

        if (imagenes.Count(i => i.Tipo == TiposDeImagenDeCanje.Foto) > MaximoFotos)
        {
            throw new ArgumentException($"Se pueden subir hasta {MaximoFotos} fotos.", nameof(imagenes));
        }
    }

    private static List<ImagenDeCanje> ArmarImagenes(Guid solicitudId, IReadOnlyList<ImagenNuevaDeCanje> imagenes)
    {
        var resultado = new List<ImagenDeCanje>();
        if (imagenes.FirstOrDefault(i => i.Tipo == TiposDeImagenDeCanje.Historial) is { } historial)
        {
            resultado.Add(ArmarImagen(solicitudId, historial, 0));
        }

        var orden = 1;
        foreach (var foto in imagenes.Where(i => i.Tipo == TiposDeImagenDeCanje.Foto))
        {
            resultado.Add(ArmarImagen(solicitudId, foto, orden++));
        }

        return resultado;
    }

    private static ImagenDeCanje ArmarImagen(Guid solicitudId, ImagenNuevaDeCanje imagen, int orden)
    {
        var id = Guid.CreateVersion7();
        return new ImagenDeCanje(
            id, imagen.Tipo, $"canjes/{solicitudId}/{id}.{imagen.Extension}", imagen.TipoContenido, imagen.Tamano, orden);
    }

    private static string ArmarTextoBusqueda(string numero, string nombre, string telefono, string imei)
    {
        var digitos = new string(telefono.Where(char.IsAsciiDigit).ToArray());
        var texto = Producto.NormalizarParaBusqueda($"{numero} {nombre} {telefono} {digitos} {imei}");
        return texto.Length <= LargoMaximoTextoBusqueda ? texto : texto[..LargoMaximoTextoBusqueda];
    }
}
