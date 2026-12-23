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
/// celulares.ver_costos. Es una vista interna: el catálogo público (S23) tiene su propio DTO. Fase 9: <c>ReservaActiva</c>
/// (null si no hay), <c>Venta</c> (null si no se vendió) y <c>Reservas</c> (historial corto: las últimas 5, de la más nueva
/// a la más vieja, incluida la activa). <c>Venta</c> es siempre la vigente: una anulada no aparece. <c>VentaCaida</c>: está
/// oculto porque se canceló o venció su última reserva, o se anuló su venta de mostrador, y todavía no se volvió a publicar (falso si el local lo ocultó a propósito). <c>ReservadoPorPedido</c>: el pedido de la
/// tienda que lo tiene reservado (null si no está reservado o si la reserva es con seña). <c>VentaAnterior</c>: el equipo ya
/// se había vendido con otra ficha (mismo IMEI) y volvió al local (null si no).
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
    CostosCelularDto? Costos,
    ReservaDto? ReservaActiva,
    VentaDto? Venta,
    IReadOnlyList<ReservaDto> Reservas,
    bool VentaCaida,
    PedidoDelCelularDto? ReservadoPorPedido,
    VentaAnteriorDto? VentaAnterior = null)
{
    /// <param name="costos">Solo para quien tiene celulares.ver_costos; si no, null.</param>
    public static CelularDto Desde(
        CelularEnVenta c,
        IReadOnlyList<FotoCelular> fotos,
        CostosCelularDto? costos,
        ReservaDto? reservaActiva = null,
        VentaDto? venta = null,
        IReadOnlyList<ReservaDto>? reservas = null,
        bool ventaCaida = false,
        PedidoDelCelularDto? reservadoPorPedido = null,
        VentaAnteriorDto? ventaAnterior = null) =>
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
            costos,
            reservaActiva,
            venta,
            reservas ?? [],
            ventaCaida,
            reservadoPorPedido,
            ventaAnterior);
}

/// <summary>Venta anterior del mismo equipo (mismo IMEI, otra ficha): la ficha con la que se vendió y cuándo.</summary>
public sealed record VentaAnteriorDto(Guid CelularId, DateTimeOffset VendidoEn)
{
    public static VentaAnteriorDto? Desde(VentaDeCelular? venta) => venta is null ? null : new(venta.CelularId, venta.VendidaEn);
}

/// <summary>
/// Cómo se pagó un costo. <c>FormaDePago</c>: efectivo, transferencia, pendiente (todavía no) o sin_plata (canje).
/// <c>MontoPagado</c>: la plata que se puso o, si está pendiente, la que falta poner. <c>PagadoEn</c>: cuándo salió, o null.
/// </summary>
public sealed record PagoDelCostoDto(string FormaDePago, decimal MontoPagado, DateTimeOffset? PagadoEn)
{
    public static PagoDelCostoDto? Desde(PagoDeCosto? pago) =>
        pago is null ? null : new(pago.FormaDePago, pago.Monto, pago.PagadoEn);
}

/// <param name="Pago">Null = sin dato (se cargó antes de que se preguntara).</param>
public sealed record GastoReacondicionamientoDto(
    Guid Id, string Concepto, decimal Monto, DateTimeOffset CreadoEn, PagoDelCostoDto? Pago = null)
{
    public static GastoReacondicionamientoDto Desde(GastoReacondicionamiento g) =>
        new(g.Id, g.Concepto, g.Monto, g.CreadoEn, PagoDelCostoDto.Desde(g.Pago));
}

/// <summary>
/// Costos y rentabilidad estimada del celular, en pesos (solo con celulares.ver_costos). <c>Gastos</c>: del más viejo al más
/// nuevo. <c>CostoTotal</c> = costo de compra (0 si falta) + total de gastos. <c>GananciaEstimada</c> = precio de venta (de un
/// vendido, el precio final de su venta) − costo total (null si falta el precio o el costo de compra).
/// <c>MargenSobreCosto</c>: ganancia sobre el costo total en %, con 1 decimal (null sin ganancia o con costo total 0).
/// <c>Editables</c>: si se pueden cambiar el costo y los gastos (todo menos archivado y vendido, salvo que la venta todavía no
/// tenga costo). <c>PagoCompra</c>: cómo se pagó el equipo (null = sin dato). Los cálculos son del dominio (<see cref="RentabilidadDeCelular"/>).
/// </summary>
public sealed record CostosCelularDto(
    decimal? CostoCompra,
    IReadOnlyList<GastoReacondicionamientoDto> Gastos,
    decimal TotalGastos,
    decimal CostoTotal,
    decimal? GananciaEstimada,
    decimal? MargenSobreCosto,
    bool Editables,
    PagoDelCostoDto? PagoCompra = null)
{
    /// <param name="venta">La venta del celular si está vendido; si no, null.</param>
    public static CostosCelularDto Desde(
        CelularEnVenta c, IReadOnlyList<GastoReacondicionamiento> gastos, VentaDeCelular? venta = null)
    {
        var rentabilidad = RentabilidadDeCelular.Calcular(
            c.CostoCompra, gastos.Select(g => g.Monto), venta?.PrecioFinal ?? c.PrecioVenta);
        return new CostosCelularDto(
            c.CostoCompra,
            gastos.Select(GastoReacondicionamientoDto.Desde).ToList(),
            rentabilidad.TotalGastos,
            rentabilidad.CostoTotal,
            rentabilidad.GananciaEstimada,
            rentabilidad.MargenSobreCosto,
            c.AdmiteCambiosDeCostosCon(venta),
            PagoDelCostoDto.Desde(c.PagoCompra));
    }
}

/// <summary>
/// Arma la ficha completa: los costos (y el costo y la ganancia de la venta) solo si quien consulta tiene el permiso
/// celulares.ver_costos; la reserva activa, la venta, las últimas reservas (Fase 9) y el pedido de la tienda que lo
/// reservó o lo vendió, siempre.
/// </summary>
internal static class FichaDeCelular
{
    /// <summary>Cuántas reservas lleva el historial corto de la ficha.</summary>
    public const int ReservasEnLaFicha = 5;

    public static bool PuedeVerCostos(ICurrentUserAccessor usuarioActual) =>
        usuarioActual.GetCurrentUser()?.Permisos?.Contains(Permisos.CelularesVerCostos) == true;

    /// <summary>La venta vigente de un celular vendido; null en cualquier otro estado.</summary>
    public static async Task<VentaDeCelular?> VentaDeAsync(ICelularRepositorio celulares, CelularEnVenta celular, CancellationToken ct) =>
        celular.Estado == EstadosDeCelular.Vendido ? await celulares.ObtenerVentaAsync(celular.Id, ct) : null;

    public static async Task<CelularDto> ArmarAsync(
        ICelularRepositorio celulares,
        CelularEnVenta celular,
        IReadOnlyList<FotoCelular> fotos,
        ICurrentUserAccessor usuarioActual,
        CancellationToken ct)
    {
        var verCostos = PuedeVerCostos(usuarioActual);
        var venta = await VentaDeAsync(celulares, celular, ct);
        var costos = verCostos
            ? CostosCelularDto.Desde(celular, await celulares.ListarGastosAsync(celular.Id, ct), venta)
            : null;

        // Hay a lo sumo una reserva activa y es siempre la más nueva: mientras está activa no se puede crear otra.
        var reservas = await celulares.ListarUltimasReservasAsync(celular.Id, ReservasEnLaFicha, ct);
        var clienteIds = reservas.Select(r => r.ClienteId).ToList();
        if (venta?.ClienteId is { } clienteDeLaVenta)
        {
            clienteIds.Add(clienteDeLaVenta);
        }

        // El pedido que lo tiene reservado o el que lo vendió: nunca los dos a la vez.
        var numerosDePedido = (celular.ReservadoPorPedidoId ?? venta?.PedidoId) is { } pedidoId
            ? await celulares.ObtenerNumerosDePedidoAsync([pedidoId], ct)
            : new Dictionary<Guid, string>();
        var clientes = clienteIds.Count == 0
            ? new Dictionary<Guid, ClienteDeCelular>()
            : await celulares.ObtenerClientesAsync(clienteIds, ct);
        var reservasDto = reservas.Select(r => ReservaDto.Desde(r, clientes)).ToList();
        var activa = reservas.FirstOrDefault(r => r.EstaActiva);
        var ventaCaida = celular.Estado == EstadosDeCelular.Oculto
            && (await celulares.ObtenerConVentaCaidaAsync([celular.Id], ct)).Contains(celular.Id);
        return CelularDto.Desde(
            celular,
            fotos,
            costos,
            activa is null ? null : reservasDto.First(r => r.Id == activa.Id),
            venta is null ? null : VentaDto.Desde(venta, clientes, numerosDePedido, verCostos),
            reservasDto,
            ventaCaida,
            PedidoDelCelularDto.Desde(celular.ReservadoPorPedidoId, numerosDePedido),
            VentaAnteriorDto.Desde(await celulares.ObtenerVentaAnteriorAsync(celular, ct)));
    }
}

/// <summary>
/// Fila del listado: datos principales, IMEI enmascarado, precio de venta (null = sin precio) y la portada (null si todavía
/// no tiene fotos). Nunca lleva costos. <c>VentaCaida</c>: igual que en la ficha (<see cref="CelularDto"/>).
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
    DateTimeOffset CreadoEn,
    bool VentaCaida)
{
    public static CelularResumenDto Desde(CelularEnVenta c, PortadaDeCelular? portada, bool ventaCaida = false) =>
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
            c.CreadoEn,
            ventaCaida);
}

/// <summary>Celular que ya tiene el IMEI (va en el 409 <c>imei_duplicado</c>, sin el IMEI).</summary>
public sealed record CelularDuplicadoDto(Guid Id, string Marca, string Modelo, string Almacenamiento, string Estado)
{
    public static CelularDuplicadoDto Desde(CelularEnVenta c) => new(c.Id, c.Marca, c.Modelo, c.Almacenamiento, c.Estado);
}

/// <summary>IMEI completo. Solo se entrega con el permiso celulares.ver_imei y cada consulta queda registrada.</summary>
public sealed record ImeiCelularDto(string Imei);
