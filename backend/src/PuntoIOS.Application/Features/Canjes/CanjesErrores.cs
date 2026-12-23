using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.Application.Features.Canjes;

/// <summary>
/// Errores del plan canje. El código viaja en <c>codigo</c> del ProblemDetails; los de una imagen llevan además
/// <c>campo</c> (<c>captura</c> o <c>fotos</c>) y el del perfil, <c>campos</c>.
/// </summary>
public static class CanjesErrores
{
    // 404
    public const string CanjeInexistente = "canje_inexistente";
    public const string ImagenInexistente = "imagen_inexistente";

    // 409
    public const string PerfilIncompleto = "perfil_incompleto";
    public const string DemasiadasSolicitudes = "demasiadas_solicitudes";
    /// <summary>429: la cuenta ya hizo todas las solicitudes que se admiten en un día, contando las canceladas.</summary>
    public const string DemasiadasSolicitudesHoy = "demasiadas_solicitudes_hoy";

    public const string TransicionInvalida = "transicion_invalida";
    public const string OfertaDesactualizada = "oferta_desactualizada";
    public const string PlazoFinalizado = "plazo_finalizado";

    // 400
    public const string ModeloInvalido = "modelo_invalido";
    public const string AlmacenamientoInvalido = "almacenamiento_invalido";
    public const string BateriaInvalida = "bateria_invalida";
    public const string ImeiInvalido = "imei_invalido";
    public const string ComentarioInvalido = "comentario_invalido";
    public const string CapturaRequerida = "captura_requerida";
    public const string DemasiadasFotos = "demasiadas_fotos";
    public const string ImagenMuyGrande = "imagen_muy_grande";
    public const string FormatoNoAdmitido = "formato_no_admitido";
    public const string CelularNoDisponible = "celular_no_disponible";
    public const string MontoInvalido = "monto_invalido";
    public const string NotaInvalida = "nota_invalida";
    public const string PlazoInvalido = "plazo_invalido";
    public const string MotivoInvalido = "motivo_invalido";
    public const string EstadoInvalido = "estado_invalido";

    /// <summary>Campo del formulario con la captura del historial de piezas y servicios.</summary>
    public const string CampoCaptura = "captura";

    /// <summary>Campo del formulario con las fotos del equipo.</summary>
    public const string CampoFotos = "fotos";

    internal static Error Inexistente() =>
        new(TipoError.NoEncontrado, CanjeInexistente, "La solicitud de canje no existe.");

    internal static Error ImagenNoEncontrada() =>
        new(TipoError.NoEncontrado, ImagenInexistente, "La imagen no existe.");

    /// <summary><c>campos</c>: los que faltan en el perfil (<c>nombre</c>, <c>telefono</c>).</summary>
    internal static Error Perfil(IReadOnlyList<string> campos) =>
        new(
            TipoError.Conflicto,
            PerfilIncompleto,
            "Para pedir una cotización completá tu nombre y tu teléfono en \"Mis datos\".",
            new Dictionary<string, object?> { ["campos"] = campos });

    internal static Error Demasiadas() =>
        new(
            TipoError.Conflicto,
            DemasiadasSolicitudes,
            $"Ya tenés {SolicitudDeCanje.MaximoAbiertasPorCuenta} solicitudes de canje abiertas. Esperá nuestra oferta o cancelá alguna.");

    internal static Error DemasiadasHoy(TimeSpan espera) =>
        new(
            TipoError.DemasiadasSolicitudes,
            DemasiadasSolicitudesHoy,
            "Ya hiciste muchas solicitudes de canje hoy. Probá mañana o escribinos por WhatsApp.",
            new Dictionary<string, object?> { [Error.ClaveReintentarEnSegundos] = Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds)) });

    internal static Error Transicion(string mensaje) =>
        new(TipoError.Conflicto, TransicionInvalida, mensaje);

    internal static Error Desactualizada() =>
        new(
            TipoError.Conflicto,
            OfertaDesactualizada,
            "La oferta cambió. Te mostramos la nueva.");

    internal static Error Plazo() =>
        new(
            TipoError.Conflicto,
            PlazoFinalizado,
            "El plazo de esta oferta terminó. Escribinos por WhatsApp si te sigue interesando.");

    internal static Error Modelo() =>
        new(TipoError.Validacion, ModeloInvalido, "Elegí el modelo de tu iPhone.");

    internal static Error Almacenamiento() =>
        new(TipoError.Validacion, AlmacenamientoInvalido, "Elegí el almacenamiento de tu iPhone.");

    internal static Error Bateria() =>
        new(TipoError.Validacion, BateriaInvalida, "Escribí el porcentaje de batería, de 0 a 100.");

    internal static Error Imei() =>
        new(
            TipoError.Validacion,
            ImeiInvalido,
            "El IMEI tiene 15 números. Marcá *#06# o andá a Ajustes > General > Información > IMEI.");

    internal static Error Comentario() =>
        new(
            TipoError.Validacion,
            ComentarioInvalido,
            $"El comentario admite hasta {SolicitudDeCanje.LargoMaximoComentario} caracteres.");

    internal static Error Captura() =>
        new(
            TipoError.Validacion,
            CapturaRequerida,
            "Subí la captura del historial de piezas y servicios, o marcá \"No me aparece esa sección\".",
            ConCampo(CampoCaptura));

    internal static Error Fotos() =>
        new(
            TipoError.Validacion,
            DemasiadasFotos,
            $"Podés subir hasta {SolicitudDeCanje.MaximoFotos} fotos.",
            ConCampo(CampoFotos));

    internal static Error MuyGrande(string campo) =>
        new(TipoError.Validacion, ImagenMuyGrande, "Cada imagen puede pesar hasta 10 MB.", ConCampo(campo));

    internal static Error Formato(string campo) =>
        new(TipoError.Validacion, FormatoNoAdmitido, "Las imágenes tienen que ser JPG, PNG o WebP.", ConCampo(campo));

    internal static Error Celular() =>
        new(
            TipoError.Validacion,
            CelularNoDisponible,
            "Ese iPhone ya no está a la venta. Elegí otro o pedí la cotización sin elegir uno.");

    internal static Error Monto() =>
        new(TipoError.Validacion, MontoInvalido, "El monto tiene que ser mayor a cero, con hasta 2 decimales.");

    internal static Error Nota() =>
        new(TipoError.Validacion, NotaInvalida, $"La nota admite hasta {SolicitudDeCanje.LargoMaximoNota} caracteres.");

    internal static Error PlazoDeLaOferta() =>
        new(
            TipoError.Validacion,
            PlazoInvalido,
            $"Elegí un plazo desde hoy hasta dentro de {SolicitudDeCanje.DiasMaximosDePlazo} días.");

    internal static Error Motivo() =>
        new(TipoError.Validacion, MotivoInvalido, "Elegí si el canje se concretó o se cayó la negociación.");

    internal static Error Estado() =>
        new(TipoError.Validacion, EstadoInvalido, "El estado no existe.");

    private static Dictionary<string, object?> ConCampo(string campo) => new() { ["campo"] = campo };
}
