using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Celulares.Ventas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>Ajustes de reservas: porcentaje de seña sugerido (0 a 100) y horas por defecto de una reserva (1 a 720).</summary>
public sealed record AjustesDeReservasRequest(int? PorcentajeSena, int? HorasDeReserva);

/// <summary>
/// Reserva con seña. <c>MontoSena</c>: en pesos, mayor a cero y hasta el precio. <c>MetodoPagoSena</c>: efectivo,
/// transferencia_bancaria, tarjeta_debito o tarjeta_credito. <c>VenceEn</c>: opcional (por defecto, ahora + las horas de
/// los ajustes); futuro y hasta 30 días. <c>Nota</c>: opcional, hasta 500.
/// </summary>
public sealed record ReservarCelularRequest(
    Guid? ClienteId, decimal? MontoSena, string? MetodoPagoSena, DateTimeOffset? VenceEn = null, string? Nota = null);

public sealed record ExtenderReservaRequest(DateTimeOffset? VenceEn);

/// <summary>Motivo de la cancelación (3 a 200 caracteres, obligatorio).</summary>
public sealed record CancelarReservaRequest(string? Motivo);

/// <summary>Qué pasó con la seña de una reserva vencida o cancelada: <c>devuelta</c> o <c>retenida</c>.</summary>
public sealed record DecidirSenaRequest(string? Destino);

/// <summary>
/// Venta. <c>ClienteId</c>: opcional (null = consumidor final; con reserva se usa el de la reserva). <c>PrecioFinal</c>: en
/// pesos (null = el precio acordado de la reserva o el precio de venta). <c>MetodoPagoSaldo</c>: obligatorio si queda saldo.
/// <c>Garantia</c>: sin_garantia, 15_dias, 30_dias, 45_dias o 60_dias.
/// </summary>
public sealed record VenderCelularRequest(
    Guid? ClienteId, decimal? PrecioFinal, string? MetodoPagoSaldo, string? Garantia);

/// <summary>El costo total que vio la persona al confirmar, en pesos: si ya es otro, no se recalcula.</summary>
public sealed record RecalcularGananciaRequest(decimal? CostoTotal);

/// <summary>
/// Reservas con seña y ventas de celulares (Fase 9, S24–S26). Solo el personal reserva y vende (celulares.vender); ver
/// reservas y ventas pide celulares.ver; los ajustes de reservas, celulares.vender y celulares.ver_costos; recalcular la
/// ganancia de una venta, celulares.gestionar y celulares.ver_costos, como cargar los costos. Las mutaciones
/// corren con el celular bloqueado: dos reservas o ventas simultáneas del mismo equipo nunca pasan las dos.
/// </summary>
[ApiController]
[Route("api/v1/celulares")]
public sealed class ReservasYVentasCelularesController(
    ObtenerAjustesDeReservasHandler obtenerAjustes,
    CambiarAjustesDeReservasHandler cambiarAjustes,
    ReservarCelularHandler reservar,
    ExtenderReservaHandler extender,
    CancelarReservaHandler cancelar,
    DecidirSenaHandler decidirSena,
    ListarReservasHandler listarReservas,
    VenderCelularHandler vender,
    RecalcularGananciaHandler recalcularGanancia,
    ListarVentasHandler listarVentas) : ControllerBase
{
    [HttpGet("ajustes-reservas")]
    [Authorize(Policy = Permisos.CelularesVer)]
    public async Task<ActionResult<AjustesDeReservasDto>> Ajustes(CancellationToken ct)
    {
        var resultado = await obtenerAjustes.HandleAsync(ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Cambia los ajustes (las dos políticas juntas). 400 <c>porcentaje_sena_invalido</c> o <c>horas_de_reserva_invalidas</c>
    /// con <c>errors</c> por campo (<c>porcentajeSena</c>, <c>horasDeReserva</c>), como un ValidationProblem.
    /// </summary>
    [HttpPut("ajustes-reservas")]
    [Authorize(Policy = Permisos.CelularesVender)]
    [Authorize(Policy = Permisos.CelularesVerCostos)]
    public async Task<ActionResult<AjustesDeReservasDto>> CambiarAjustes(AjustesDeReservasRequest request, CancellationToken ct)
    {
        var resultado = await cambiarAjustes.HandleAsync(
            new CambiarAjustesDeReservasCommand(request.PorcentajeSena, request.HorasDeReserva), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Reserva el celular (pasa a reservado) y devuelve la ficha con la reserva activa. 201.</summary>
    [HttpPost("{id:guid}/reserva")]
    [Authorize(Policy = Permisos.CelularesVender)]
    public async Task<ActionResult<CelularDto>> Reservar(Guid id, ReservarCelularRequest request, CancellationToken ct)
    {
        var resultado = await reservar.HandleAsync(
            new ReservarCelularCommand(id, request.ClienteId, request.MontoSena, request.MetodoPagoSena, request.VenceEn, request.Nota),
            ct);
        return resultado.EsExitoso ? Created($"/api/v1/celulares/{id}", resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpPut("{id:guid}/reserva/vencimiento")]
    [Authorize(Policy = Permisos.CelularesVender)]
    public async Task<ActionResult<CelularDto>> Extender(Guid id, ExtenderReservaRequest request, CancellationToken ct)
    {
        var resultado = await extender.HandleAsync(new ExtenderReservaCommand(id, request.VenceEn), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Cancela la reserva activa: el celular queda oculto (hasta volver a publicarlo) y la seña, por decidir.</summary>
    [HttpPost("{id:guid}/reserva/cancelar")]
    [Authorize(Policy = Permisos.CelularesVender)]
    public async Task<ActionResult<CelularDto>> Cancelar(Guid id, CancelarReservaRequest request, CancellationToken ct)
    {
        var resultado = await cancelar.HandleAsync(new CancelarReservaCommand(id, request.Motivo), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Marca la seña de una reserva vencida o cancelada como devuelta o retenida (una sola vez).</summary>
    [HttpPost("reservas/{reservaId:guid}/sena")]
    [Authorize(Policy = Permisos.CelularesVender)]
    public async Task<ActionResult<ReservaDto>> DecidirSena(Guid reservaId, DecidirSenaRequest request, CancellationToken ct)
    {
        var resultado = await decidirSena.HandleAsync(new DecidirSenaCommand(reservaId, request.Destino), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Vende el celular (directo o desde su reserva activa) y devuelve la ficha con la venta. 201.</summary>
    [HttpPost("{id:guid}/venta")]
    [Authorize(Policy = Permisos.CelularesVender)]
    public async Task<ActionResult<CelularDto>> Vender(Guid id, VenderCelularRequest request, CancellationToken ct)
    {
        var resultado = await vender.HandleAsync(
            new VenderCelularCommand(id, request.ClienteId, request.PrecioFinal, request.MetodoPagoSaldo, request.Garantia), ct);
        return resultado.EsExitoso ? Created($"/api/v1/celulares/{id}", resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Copia el costo cargado después de vender en una venta que quedó sin costo, una sola vez (las dos políticas juntas), y
    /// devuelve la ficha. 409 <c>sin_venta</c>, <c>ganancia_ya_calculada</c>, <c>costo_sin_cargar</c> o <c>costo_cambio</c>.
    /// </summary>
    [HttpPost("{id:guid}/venta/recalcular-ganancia")]
    [Authorize(Policy = Permisos.CelularesGestionar)]
    [Authorize(Policy = Permisos.CelularesVerCostos)]
    public async Task<ActionResult<CelularDto>> RecalcularGanancia(Guid id, RecalcularGananciaRequest request, CancellationToken ct)
    {
        var resultado = await recalcularGanancia.HandleAsync(new RecalcularGananciaCommand(id, request.CostoTotal), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Reservas: <c>estado</c> = <c>activas</c> (por defecto; la que vence primero adelante), <c>por_decidir</c> o
    /// <c>todas</c>. 400 <c>estado_invalido</c>.
    /// </summary>
    [HttpGet("reservas")]
    [Authorize(Policy = Permisos.CelularesVer)]
    public async Task<ActionResult<PagedResult<ReservaResumenDto>>> Reservas(
        [FromQuery] string? estado,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listarReservas.HandleAsync(estado, new PageRequest(page, pageSize), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Ventas, la más nueva primero. <c>desde</c> y <c>hasta</c>: días <c>yyyy-MM-dd</c> de Argentina, inclusive (opcionales).
    /// 400 <c>rango_invalido</c>. Costo y ganancia solo con celulares.ver_costos.
    /// </summary>
    [HttpGet("ventas")]
    [Authorize(Policy = Permisos.CelularesVer)]
    public async Task<ActionResult<PagedResult<VentaResumenDto>>> Ventas(
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listarVentas.HandleAsync(new ListarVentasQuery(desde, hasta, new PageRequest(page, pageSize)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
