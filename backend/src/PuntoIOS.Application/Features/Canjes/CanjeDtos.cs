using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.Application.Features.Canjes;

/// <summary>Modelo de iPhone que se puede ofrecer en canje y sus capacidades ("64 GB" … "2 TB"). Dato público.</summary>
public sealed record ModeloDeIphoneDto(string Codigo, string Nombre, IReadOnlyList<string> Capacidades)
{
    public static ModeloDeIphoneDto Desde(ModeloDeIphone m) => new(m.Codigo, m.Nombre, m.Capacidades);
}

/// <summary>Imagen de la solicitud: la captura del historial (<c>historial</c>) o una foto (<c>foto</c>), en orden.</summary>
public sealed record ImagenDeCanjeDto(Guid Id, string Tipo)
{
    public static ImagenDeCanjeDto Desde(ImagenDeCanje i) => new(i.Id, i.Tipo);
}

/// <summary>
/// Oferta del local: monto en pesos, nota, plazo (día de Argentina, inclusive) y la respuesta del cliente
/// (<c>aceptada</c>, <c>rechazada</c> o null). No lleva quién la cargó.
/// </summary>
public sealed record OfertaDeCanjeDto(
    int Numero,
    decimal Monto,
    string? Nota,
    DateOnly PlazoHasta,
    DateTimeOffset CreadaEn,
    string? Respuesta,
    DateTimeOffset? RespondidaEn)
{
    public static OfertaDeCanjeDto Desde(OfertaDeCanje o) =>
        new(o.Numero, o.Monto, o.Nota, o.PlazoHasta, o.CreadaEn, o.Respuesta, o.RespondidaEn);
}

/// <summary>
/// Fila de "Mis canjes". <c>PlazoFinalizado</c>: está cotizada y ya pasó el último día del plazo (no cambia el estado,
/// solo impide aceptar).
/// </summary>
public sealed record SolicitudDeCanjeResumenDto(
    Guid Id,
    string Numero,
    string Estado,
    string Modelo,
    string ModeloNombre,
    string Almacenamiento,
    DateTimeOffset CreadaEn,
    OfertaDeCanjeDto? OfertaVigente,
    bool PlazoFinalizado)
{
    public static SolicitudDeCanjeResumenDto Desde(SolicitudDeCanje s, DateTimeOffset ahora) =>
        new(
            s.Id,
            s.Numero,
            s.Estado,
            s.Modelo,
            s.ModeloNombre,
            s.Almacenamiento,
            s.CreadaEn,
            s.OfertaVigente is { } vigente ? OfertaDeCanjeDto.Desde(vigente) : null,
            s.PlazoFinalizado(ahora));
}

/// <summary>
/// Solicitud completa para su dueño (y para el personal con <c>canjes.ver</c>): el resumen más el IMEI completo, la batería,
/// el comentario, el iPhone que le interesa, las imágenes, todas las ofertas y el cierre o la cancelación. Nunca va en
/// un endpoint público.
/// </summary>
public sealed record SolicitudDeCanjeDto(
    Guid Id,
    string Numero,
    string Estado,
    string Modelo,
    string ModeloNombre,
    string Almacenamiento,
    DateTimeOffset CreadaEn,
    OfertaDeCanjeDto? OfertaVigente,
    bool PlazoFinalizado,
    int PorcentajeBateria,
    string Imei,
    bool SinHistorialDePiezas,
    string? Comentario,
    Guid? CelularInteresId,
    string? CelularInteresNombre,
    IReadOnlyList<ImagenDeCanjeDto> Imagenes,
    IReadOnlyList<OfertaDeCanjeDto> Ofertas,
    string? MotivoCierre,
    DateTimeOffset? CerradaEn,
    DateTimeOffset? CanceladaEn)
{
    public static SolicitudDeCanjeDto Desde(SolicitudDeCanje s, DateTimeOffset ahora) =>
        new(
            s.Id,
            s.Numero,
            s.Estado,
            s.Modelo,
            s.ModeloNombre,
            s.Almacenamiento,
            s.CreadaEn,
            s.OfertaVigente is { } vigente ? OfertaDeCanjeDto.Desde(vigente) : null,
            s.PlazoFinalizado(ahora),
            s.PorcentajeBateria,
            s.Imei,
            s.SinHistorialDePiezas,
            s.Comentario,
            s.CelularInteresId,
            s.CelularInteresNombre,
            s.Imagenes.OrderBy(i => i.Orden).Select(ImagenDeCanjeDto.Desde).ToList(),
            s.Ofertas.OrderBy(o => o.Numero).Select(OfertaDeCanjeDto.Desde).ToList(),
            s.MotivoCierre,
            s.CerradaEn,
            s.CanceladaEn);
}

/// <summary>
/// Cliente de la solicitud para el panel: la cuenta, la ficha vinculada (si había) y la copia del nombre y el teléfono al
/// momento de pedir.
/// </summary>
public sealed record ClienteDelCanjeDto(Guid CuentaClienteId, Guid? ClienteId, string Nombre, string Telefono)
{
    public static ClienteDelCanjeDto Desde(SolicitudDeCanje s) =>
        new(s.CuentaClienteId, s.ClienteId, s.NombreCliente, s.TelefonoCliente);
}

/// <summary>Fila de la sección "Canjes" del panel (sin IMEI: va solo en la ficha).</summary>
public sealed record SolicitudDeCanjePanelResumenDto(
    Guid Id,
    string Numero,
    string Estado,
    string ModeloNombre,
    string Almacenamiento,
    int PorcentajeBateria,
    DateTimeOffset CreadaEn,
    DateTimeOffset ActualizadaEn,
    OfertaDeCanjeDto? OfertaVigente,
    bool PlazoFinalizado,
    ClienteDelCanjeDto Cliente)
{
    public static SolicitudDeCanjePanelResumenDto Desde(SolicitudDeCanje s, DateTimeOffset ahora) =>
        new(
            s.Id,
            s.Numero,
            s.Estado,
            s.ModeloNombre,
            s.Almacenamiento,
            s.PorcentajeBateria,
            s.CreadaEn,
            s.ActualizadaEn,
            s.OfertaVigente is { } vigente ? OfertaDeCanjeDto.Desde(vigente) : null,
            s.PlazoFinalizado(ahora),
            ClienteDelCanjeDto.Desde(s));
}

/// <summary>
/// Ficha del panel (personal con <c>canjes.ver</c>): todo lo de <see cref="SolicitudDeCanjeDto"/> (IMEI completo incluido)
/// más la última actualización, la nota de cierre y el cliente.
/// </summary>
public sealed record SolicitudDeCanjePanelDto(
    Guid Id,
    string Numero,
    string Estado,
    string Modelo,
    string ModeloNombre,
    string Almacenamiento,
    DateTimeOffset CreadaEn,
    OfertaDeCanjeDto? OfertaVigente,
    bool PlazoFinalizado,
    int PorcentajeBateria,
    string Imei,
    bool SinHistorialDePiezas,
    string? Comentario,
    Guid? CelularInteresId,
    string? CelularInteresNombre,
    IReadOnlyList<ImagenDeCanjeDto> Imagenes,
    IReadOnlyList<OfertaDeCanjeDto> Ofertas,
    string? MotivoCierre,
    DateTimeOffset? CerradaEn,
    DateTimeOffset? CanceladaEn,
    DateTimeOffset ActualizadaEn,
    string? NotaCierre,
    ClienteDelCanjeDto Cliente)
{
    public static SolicitudDeCanjePanelDto Desde(SolicitudDeCanje s, DateTimeOffset ahora)
    {
        var d = SolicitudDeCanjeDto.Desde(s, ahora);
        return new(
            d.Id,
            d.Numero,
            d.Estado,
            d.Modelo,
            d.ModeloNombre,
            d.Almacenamiento,
            d.CreadaEn,
            d.OfertaVigente,
            d.PlazoFinalizado,
            d.PorcentajeBateria,
            d.Imei,
            d.SinHistorialDePiezas,
            d.Comentario,
            d.CelularInteresId,
            d.CelularInteresNombre,
            d.Imagenes,
            d.Ofertas,
            d.MotivoCierre,
            d.CerradaEn,
            d.CanceladaEn,
            s.ActualizadaEn,
            s.NotaCierre,
            ClienteDelCanjeDto.Desde(s));
    }
}

/// <summary>Archivo de una imagen de la solicitud, para devolverlo tal cual con su tipo de contenido. Quien lo recibe lo cierra.</summary>
public sealed record ArchivoDeImagenDeCanje(Stream Contenido, string TipoContenido);
