namespace PuntoIOS.Application.Common.Results;

public enum TipoError
{
    Validacion,
    NoEncontrado,
    Conflicto,

    /// <summary>La solicitud está bien formada pero no se puede procesar con los datos indicados (HTTP 422).</summary>
    EntidadNoProcesable,

    /// <summary>
    /// Se superó un límite de solicitudes o quien llama está bloqueado temporalmente (HTTP 429). Si en
    /// <see cref="Error.Datos"/> viene <c>reintentarEnSegundos</c> (int), la API lo devuelve también en el encabezado Retry-After.
    /// </summary>
    DemasiadasSolicitudes,

    /// <summary>
    /// Quien llama tiene sesión y puede usar el endpoint, pero le falta un permiso que exige un dato puntual del pedido
    /// (HTTP 403; p. ej. <c>anularClienteId</c> al crear un cliente sin <c>clientes.anular</c>).
    /// </summary>
    Prohibido,
}

/// <summary>Error de negocio. <c>Datos</c> agrega información útil para quien consume la API (p. ej. coincidencias).</summary>
public sealed record Error(
    TipoError Tipo,
    string Codigo,
    string Mensaje,
    IReadOnlyDictionary<string, object?>? Datos = null)
{
    /// <summary>
    /// Clave de <see cref="Datos"/> con los segundos que hay que esperar antes de reintentar (int). Con
    /// <see cref="TipoError.DemasiadasSolicitudes"/> la API la copia al encabezado Retry-After.
    /// </summary>
    public const string ClaveReintentarEnSegundos = "reintentarEnSegundos";
}

/// <summary>Resultado de un caso de uso: un valor o un error de negocio (sin usar excepciones para el flujo normal).</summary>
public sealed class Resultado<T>
{
    private Resultado(T? valor, Error? error)
    {
        Valor = valor;
        Error = error;
    }

    public T? Valor { get; }

    public Error? Error { get; }

    public bool EsExitoso => Error is null;

    public static Resultado<T> Ok(T valor) => new(valor, null);

    public static Resultado<T> Falla(Error error) => new(default, error);

    public static Resultado<T> Falla(TipoError tipo, string codigo, string mensaje) =>
        new(default, new Error(tipo, codigo, mensaje));
}
