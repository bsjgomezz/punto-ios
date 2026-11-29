using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares;

public sealed record FotoCelularDto(Guid Id, DateTimeOffset CreadoEn)
{
    public static FotoCelularDto Desde(FotoCelular foto) => new(foto.Id, foto.CreadoEn);
}

/// <summary>
/// Ficha completa del celular para el personal. El IMEI va siempre enmascarado (completo solo con
/// POST /celulares/{id}/imei y el permiso celulares.ver_imei). <c>EstadosDisponibles</c>: estados a los que se puede pasar
/// a mano desde el actual. <c>Editable</c>: si se pueden cambiar los datos y las fotos (borrador, disponible u oculto).
/// <c>Fotos</c>: en el orden de carga; la primera es la portada. Es una vista interna: el catálogo público (S23) tendrá
/// su propio DTO.
/// </summary>
public sealed record CelularDto(
    Guid Id,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    string EstadoFisico,
    int? SaludBateria,
    string ImeiEnmascarado,
    string? Defectos,
    IReadOnlyList<string> Accesorios,
    string? OtrosAccesorios,
    string Estado,
    IReadOnlyList<string> EstadosDisponibles,
    bool Editable,
    IReadOnlyList<FotoCelularDto> Fotos,
    DateTimeOffset CreadoEn)
{
    public static CelularDto Desde(CelularEnVenta c, IReadOnlyList<FotoCelular> fotos) =>
        new(
            c.Id,
            c.Marca,
            c.Modelo,
            c.Almacenamiento,
            c.Color,
            c.EstadoFisico,
            c.SaludBateria,
            c.ImeiEnmascarado,
            c.Defectos,
            c.Accesorios.ToList(),
            c.OtrosAccesorios,
            c.Estado,
            MaquinaDeEstadosDeCelular.SiguientesEstados(c.Estado),
            c.EsEditable,
            fotos.Select(FotoCelularDto.Desde).ToList(),
            c.CreadoEn);
}

/// <summary>Fila del listado: datos principales, IMEI enmascarado y la portada (null si todavía no tiene fotos).</summary>
public sealed record CelularResumenDto(
    Guid Id,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    string EstadoFisico,
    string ImeiEnmascarado,
    string Estado,
    Guid? PortadaFotoId,
    int CantidadFotos,
    DateTimeOffset CreadoEn)
{
    public static CelularResumenDto Desde(CelularEnVenta c, PortadaDeCelular? portada) =>
        new(
            c.Id,
            c.Marca,
            c.Modelo,
            c.Almacenamiento,
            c.Color,
            c.EstadoFisico,
            c.ImeiEnmascarado,
            c.Estado,
            portada?.FotoId,
            portada?.CantidadFotos ?? 0,
            c.CreadoEn);
}

/// <summary>Celular que ya tiene el IMEI (va en el 409 <c>imei_duplicado</c>, sin el IMEI).</summary>
public sealed record CelularDuplicadoDto(Guid Id, string Marca, string Modelo, string Almacenamiento, string Estado)
{
    public static CelularDuplicadoDto Desde(CelularEnVenta c) => new(c.Id, c.Marca, c.Modelo, c.Almacenamiento, c.Estado);
}

/// <summary>IMEI completo. Solo se entrega con el permiso celulares.ver_imei y cada consulta queda registrada.</summary>
public sealed record ImeiCelularDto(string Imei);
