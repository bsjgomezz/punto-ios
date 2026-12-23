using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Domain.Comentarios;

namespace PuntoIOS.Application.Features.Comentarios.Puertos;

/// <summary>
/// De quién son las compras: la cuenta (sus pedidos web) y las fichas (sus reparaciones y las ventas a su nombre). Son
/// varias fichas porque al reemplazar una duplicada sus ventas siguen a nombre de la vieja.
/// <c>SoloReparaciones</c>: lo que se ve con el código de seguimiento.
/// </summary>
public sealed record DuenoDeCompras(Guid? CuentaId, IReadOnlyCollection<Guid> Fichas, bool SoloReparaciones);

/// <summary>Un comentario en el panel. <c>CelularId</c>: la ficha del celular vendido, solo en una venta suelta.</summary>
public sealed record ComentarioDelPanel(ComentarioDeCliente Comentario, Guid? CelularId);

/// <summary>Persistencia de los comentarios y de las compras que se pueden comentar. Siempre sobre el local actual.</summary>
public interface IComentarioRepositorio
{
    /// <summary>La ficha vigente que corresponde a la indicada y todas las que reemplazó, directa o indirectamente.</summary>
    Task<IReadOnlyCollection<Guid>> FichasDeLaPersonaAsync(Guid clienteId, CancellationToken ct);

    /// <summary>
    /// Compras y reparaciones entregadas y sin anular del dueño que todavía no tienen comentario, de la más nueva a la más
    /// vieja y hasta <paramref name="maximo"/> por tipo.
    /// </summary>
    Task<IReadOnlyList<CompraComentada>> ListarParaComentarAsync(DuenoDeCompras dueno, int maximo, CancellationToken ct);

    /// <summary>
    /// La compra SOLO si es del dueño, está entregada y no se anuló; si no, null: no se distingue por qué. No mira si ya
    /// tiene comentario.
    /// </summary>
    Task<CompraComentada?> BuscarCompraAsync(DuenoDeCompras dueno, string tipo, Guid id, CancellationToken ct);

    /// <summary>
    /// Los comentarios que escribió la cuenta y los de las compras de sus fichas, del más nuevo al más viejo, sin los que
    /// borró el cliente.
    /// </summary>
    Task<IReadOnlyList<ComentarioDeCliente>> ListarHechosAsync(DuenoDeCompras dueno, CancellationToken ct);

    /// <summary>Uno de <see cref="ListarHechosAsync"/>; null si no existe o es de otra persona.</summary>
    Task<ComentarioDeCliente?> ObtenerHechoAsync(DuenoDeCompras dueno, Guid id, CancellationToken ct);

    /// <summary>Si la compra ya tiene un comentario que no haya borrado el cliente (también uno que quitó el local).</summary>
    Task<bool> TieneComentarioAsync(string tipo, Guid referenciaId, CancellationToken ct);

    /// <summary>
    /// Cuándo escribió la persona cada comentario desde <paramref name="desde"/>, contando los borrados, del más nuevo al
    /// más viejo.
    /// </summary>
    Task<IReadOnlyList<DateTimeOffset>> FechasDeLaPersonaAsync(DuenoDeCompras dueno, DateTimeOffset desde, CancellationToken ct);

    /// <summary>Los que se ven en la web: sin borrar ni quitar y con su compra todavía en pie. El más nuevo primero.</summary>
    Task<PagedResult<ComentarioDeCliente>> ListarPublicosAsync(Guid localId, PageRequest pagina, CancellationToken ct);

    /// <summary>
    /// Para el panel: los que se ven en la web o, con <paramref name="quitados"/>, los que quitó el local (el último quitado
    /// primero). Los que borró el cliente no figuran. <paramref name="buscar"/>: palabras del nombre, el texto o la compra.
    /// </summary>
    Task<PagedResult<ComentarioDelPanel>> ListarDelPanelAsync(
        bool quitados, string? buscar, PageRequest pagina, CancellationToken ct);

    /// <summary>Null si no existe o lo borró el cliente.</summary>
    Task<ComentarioDelPanel?> ObtenerDelPanelAsync(Guid id, CancellationToken ct);

    /// <summary>Ejecuta la operación en una transacción con el comentario bloqueado y nada leído de antes.</summary>
    Task<T> EjecutarConComentarioBloqueadoAsync<T>(Guid id, Func<CancellationToken, Task<T>> operacion, CancellationToken ct);

    void Agregar(ComentarioDeCliente comentario);

    /// <summary>Lanza <c>ConflictoDeComentarioException</c> si la compra ya tenía un comentario (índice único).</summary>
    Task GuardarCambiosAsync(CancellationToken ct);
}
