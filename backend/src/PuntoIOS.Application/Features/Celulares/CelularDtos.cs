using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Celulares;

public sealed record FotoCelularDto(Guid Id, DateTimeOffset CreadoEn)
{
    public static FotoCelularDto Desde(FotoCelular foto) => new(foto.Id, foto.CreadoEn);
}

/// <summary>
/// Ficha completa del celular para el personal. El IMEI va siempre enmascarado (completo solo con
/// POST /celulares/{id}/imei y el permiso celulares.ver_imei). <c>EstadosDisponibles</c>: estados a los que se puede pasar
/// a mano desde el actual. <c>Editable</c>: si se pueden cambiar los datos y las fotos (borrador, disponible u oculto).
/// <c>Fotos</c>: en el orden de carga; la primera es la portada. <c>PrecioVenta</c>: en pesos (null = sin precio), lo ve
/// todo el personal. <c>Costos</c>: costo de compra, gastos y rentabilidad; null si quien consulta no tiene el permiso
/// celulares.ver_costos. Es una vista interna: el catálogo público (S23) tendrá su propio DTO.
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
    decimal? PrecioVenta,
    string Estado,
    IReadOnlyList<string> EstadosDisponibles,
    bool Editable,
    IReadOnlyList<FotoCelularDto> Fotos,
    DateTimeOffset CreadoEn,
    CostosCelularDto? Costos)
{
    /// <param name="costos">Solo para quien tiene celulares.ver_costos; si no, null.</param>
    public static CelularDto Desde(CelularEnVenta c, IReadOnlyList<FotoCelular> fotos, CostosCelularDto? costos) =>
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
            c.PrecioVenta,
            c.Estado,
            MaquinaDeEstadosDeCelular.SiguientesEstados(c.Estado),
            c.EsEditable,
            fotos.Select(FotoCelularDto.Desde).ToList(),
            c.CreadoEn,
            costos);
}

public sealed record GastoReacondicionamientoDto(Guid Id, string Concepto, decimal Monto, DateTimeOffset CreadoEn)
{
    public static GastoReacondicionamientoDto Desde(GastoReacondicionamiento g) => new(g.Id, g.Concepto, g.Monto, g.CreadoEn);
}

/// <summary>
/// Costos y rentabilidad estimada del celular, en pesos (solo con celulares.ver_costos). <c>Gastos</c>: del más viejo al más
/// nuevo. <c>CostoTotal</c> = costo de compra (0 si falta) + total de gastos. <c>GananciaEstimada</c> = precio de venta −
/// costo total (null si falta el precio o el costo de compra). <c>MargenSobreCosto</c>: ganancia sobre el costo total en %,
/// con 1 decimal (null sin ganancia o con costo total 0). <c>Editables</c>: si se pueden cambiar el costo y los gastos (todo
/// menos vendido y archivado). Los cálculos son del dominio (<see cref="RentabilidadDeCelular"/>).
/// </summary>
public sealed record CostosCelularDto(
    decimal? CostoCompra,
    IReadOnlyList<GastoReacondicionamientoDto> Gastos,
    decimal TotalGastos,
    decimal CostoTotal,
    decimal? GananciaEstimada,
    decimal? MargenSobreCosto,
    bool Editables)
{
    public static CostosCelularDto Desde(CelularEnVenta c, IReadOnlyList<GastoReacondicionamiento> gastos)
    {
        var rentabilidad = RentabilidadDeCelular.Calcular(c.CostoCompra, gastos.Select(g => g.Monto), c.PrecioVenta);
        return new CostosCelularDto(
            c.CostoCompra,
            gastos.Select(GastoReacondicionamientoDto.Desde).ToList(),
            rentabilidad.TotalGastos,
            rentabilidad.CostoTotal,
            rentabilidad.GananciaEstimada,
            rentabilidad.MargenSobreCosto,
            c.AdmiteCambiosDeCostos);
    }
}

/// <summary>Arma la ficha completa; los costos solo si quien consulta tiene el permiso celulares.ver_costos.</summary>
internal static class FichaDeCelular
{
    public static bool PuedeVerCostos(ICurrentUserAccessor usuarioActual) =>
        usuarioActual.GetCurrentUser()?.Permisos?.Contains(Permisos.CelularesVerCostos) == true;

    public static async Task<CelularDto> ArmarAsync(
        ICelularRepositorio celulares,
        CelularEnVenta celular,
        IReadOnlyList<FotoCelular> fotos,
        ICurrentUserAccessor usuarioActual,
        CancellationToken ct)
    {
        var costos = PuedeVerCostos(usuarioActual)
            ? CostosCelularDto.Desde(celular, await celulares.ListarGastosAsync(celular.Id, ct))
            : null;
        return CelularDto.Desde(celular, fotos, costos);
    }
}

/// <summary>
/// Fila del listado: datos principales, IMEI enmascarado, precio de venta (null = sin precio) y la portada (null si todavía
/// no tiene fotos). Nunca lleva costos.
/// </summary>
public sealed record CelularResumenDto(
    Guid Id,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    string EstadoFisico,
    string ImeiEnmascarado,
    string Estado,
    decimal? PrecioVenta,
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
            c.PrecioVenta,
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
