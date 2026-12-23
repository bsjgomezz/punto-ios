using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Comentarios;

namespace PuntoIOS.Application.Features.Comentarios;

/// <summary>Errores de los comentarios, iguales desde la cuenta, el seguimiento y el panel.</summary>
public static class ErroresDeComentario
{
    public const string EstrellasInvalidas = "estrellas_invalidas";
    public const string TextoInvalido = "texto_invalido";
    public const string TextoConEnlaces = "texto_con_enlaces";
    public const string CompraInexistente = "compra_inexistente";
    public const string YaComentado = "ya_comentado";
    public const string ComentarioInexistente = "comentario_inexistente";
    public const string QuitadoPorElLocal = "quitado_por_el_local";
    public const string EstadoInvalido = "estado_invalido";
    public const string DemasiadasConsultas = "demasiadas_consultas";

    internal static readonly Error Estrellas =
        new(TipoError.Validacion, EstrellasInvalidas, "Elegí de 1 a 5 estrellas.");

    internal static readonly Error Texto = new(
        TipoError.Validacion,
        TextoInvalido,
        $"Contanos cómo te fue: de {TextoDeComentario.LargoMinimo} a {TextoDeComentario.LargoMaximo} caracteres.");

    internal static readonly Error Enlaces =
        new(TipoError.Validacion, TextoConEnlaces, "El comentario no puede llevar enlaces ni emails.");

    /// <summary>El mismo si no existe, si es de otra persona, si no está entregada o si se anuló: no se distingue.</summary>
    internal static readonly Error Compra =
        new(TipoError.NoEncontrado, CompraInexistente, "No encontramos esa compra entre las tuyas.");

    internal static readonly Error Repetido =
        new(TipoError.Conflicto, YaComentado, "Esa compra ya tiene un comentario.");

    /// <summary>El mismo si no existe o es de otra persona.</summary>
    internal static readonly Error Inexistente =
        new(TipoError.NoEncontrado, ComentarioInexistente, "No encontramos ese comentario.");

    internal static readonly Error Quitado =
        new(TipoError.Conflicto, QuitadoPorElLocal, "El local quitó este comentario.");

    internal static readonly Error Estado =
        new(TipoError.Validacion, EstadoInvalido, "El estado tiene que ser visibles o borrados.");

    /// <summary>Cupo diario de la persona: 429 con lo que falta para que se libere un lugar.</summary>
    internal static Error Demasiados(TimeSpan espera) => new(
        TipoError.DemasiadasSolicitudes,
        DemasiadasConsultas,
        "Escribiste muchos comentarios hoy. Probá de nuevo mañana.",
        new Dictionary<string, object?>
        {
            [Error.ClaveReintentarEnSegundos] = Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds)),
        });
}
