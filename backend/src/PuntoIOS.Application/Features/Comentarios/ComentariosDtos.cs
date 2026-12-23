using PuntoIOS.Domain.Comentarios;

namespace PuntoIOS.Application.Features.Comentarios;

/// <summary>
/// Un comentario en la web, para cualquiera. Es un record propio a propósito: no lleva apellido, contacto, IMEI, números,
/// montos, falla ni nada que diga de qué compra salió. <c>Mes</c>: "2026-12". <c>Equipo</c>: solo en una reparación.
/// </summary>
public sealed record ComentarioPublicoDto(
    Guid Id, string Nombre, int Estrellas, string Texto, string Mes, string Motivo, string? Equipo)
{
    public static ComentarioPublicoDto Desde(ComentarioDeCliente c) =>
        new(c.Id, c.Nombre, c.Estrellas, c.Texto, c.Mes, c.Motivo, c.Equipo);
}

/// <summary>
/// Lo que ve su dueño: cómo va a aparecer su nombre, lo que puede comentar y lo que ya comentó. El mismo cuerpo desde la
/// cuenta y desde el seguimiento (ahí, solo reparaciones).
/// </summary>
public sealed record MisComentariosDto(
    string NombrePublico, IReadOnlyList<CompraParaComentarDto> ParaComentar, IReadOnlyList<MiComentarioDto> Hechos);

/// <summary><c>Numero</c>: el de la orden, solo en una reparación.</summary>
public sealed record CompraParaComentarDto(string Tipo, Guid Id, string Titulo, DateTimeOffset Fecha, long? Numero)
{
    public static CompraParaComentarDto Desde(CompraComentada c) =>
        new(c.Tipo, c.Id, c.Titulo, c.Fecha, ComentarioDeCliente.NumeroDeOrdenDe(c.Tipo, c.Numero));
}

/// <summary><c>ReferenciaId</c>: el id de la compra. <c>Numero</c>: el de la orden, solo en una reparación.</summary>
public sealed record MiComentarioDto(
    Guid Id,
    string Tipo,
    Guid ReferenciaId,
    string Titulo,
    int Estrellas,
    string Texto,
    DateTimeOffset Fecha,
    bool QuitadoPorElLocal,
    long? Numero)
{
    public static MiComentarioDto Desde(ComentarioDeCliente c) =>
        new(c.Id, c.Tipo, c.ReferenciaId, c.Titulo, c.Estrellas, c.Texto, c.CreadoEn, c.FueQuitado, c.NumeroDeOrden);
}
