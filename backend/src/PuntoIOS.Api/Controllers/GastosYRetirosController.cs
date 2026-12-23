using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Finanzas.Gastos;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <param name="Fecha">Día del gasto (<c>yyyy-MM-dd</c>, Argentina); null = hoy. No puede ser futuro.</param>
/// <param name="OperacionId">Id del envío que genera la pantalla (opcional): repetirlo devuelve lo ya registrado; con otro contenido, 409 <c>operacion_repetida</c>.</param>
public sealed record RegistrarGastoRequest(
    DateOnly? Fecha, Guid? CuentaId, string? Categoria, decimal? Monto, string? Nota, Guid? OperacionId = null);

/// <param name="Fecha">Día del retiro (<c>yyyy-MM-dd</c>, Argentina); null = hoy. No puede ser futuro.</param>
/// <param name="OperacionId">Igual que en un gasto.</param>
public sealed record RegistrarRetiroRequest(
    DateOnly? Fecha, Guid? CuentaId, decimal? Monto, string? Nota, Guid? OperacionId = null);

public sealed record AnularEgresoManualRequest(string? Motivo);

/// <param name="OperacionId">Igual que en un gasto.</param>
public sealed record RegistrarTransferenciaRequest(
    Guid? CuentaOrigenId, Guid? CuentaDestinoId, decimal? Monto, string? Nota, Guid? OperacionId = null);

/// <summary>
/// S32: gastos operativos (<c>finanzas.gastos</c>), retiros personales (<c>finanzas.retiros</c>) y transferencias entre
/// cuentas (<c>finanzas.gastos</c>). El listado de gastos pide <c>finanzas.ver</c>; el de retiros, <c>finanzas.retiros</c>. Anular pide el mismo permiso que cargar.
/// </summary>
[ApiController]
[Route("api/v1/finanzas")]
public sealed class GastosYRetirosController(
    RegistrarGastoHandler registrarGasto,
    RegistrarRetiroHandler registrarRetiro,
    AnularEgresoManualHandler anular,
    ListarEgresosManualesHandler listar,
    RegistrarTransferenciaHandler transferir) : ControllerBase
{
    /// <summary>Catálogo de categorías de gastos operativos.</summary>
    [HttpGet("gastos/categorias")]
    [Authorize(Policy = Permisos.FinanzasGastos)]
    public ActionResult<IReadOnlyList<string>> Categorias() => Ok(CategoriasDeGasto.Todas);

    /// <summary>
    /// Registra un gasto operativo (egreso, origen <c>gasto</c>). 400 <c>cuenta_obligatoria</c>, <c>categoria_invalida</c>,
    /// <c>monto_invalido</c>, <c>nota_invalida</c>, <c>fecha_invalida</c>, <c>cuenta_inexistente</c>; 409 <c>cuenta_inactiva</c>.
    /// </summary>
    [HttpPost("gastos")]
    [Authorize(Policy = Permisos.FinanzasGastos)]
    public async Task<ActionResult<EgresoManualDto>> RegistrarGasto([FromBody] RegistrarGastoRequest request, CancellationToken ct)
    {
        var resultado = await registrarGasto.HandleAsync(
            new RegistrarGastoCommand(
                request.Fecha, request.CuentaId, request.Categoria, request.Monto, request.Nota, request.OperacionId),
            ct);
        return resultado.EsExitoso ? StatusCode(StatusCodes.Status201Created, resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Anula un gasto con motivo (movimiento contrario). 404 <c>gasto_inexistente</c>; 409 <c>gasto_ya_anulado</c>.</summary>
    [HttpPost("gastos/{id:guid}/anular")]
    [Authorize(Policy = Permisos.FinanzasGastos)]
    public Task<ActionResult<EgresoManualDto>> AnularGasto(Guid id, [FromBody] AnularEgresoManualRequest request, CancellationToken ct) =>
        AnularAsync(OrigenesDeMovimientoDeDinero.Gasto, id, request, ct);

    /// <summary>
    /// Gastos paginados (el más nuevo primero) con su anulación. Filtros: <c>desde</c>/<c>hasta</c> (días de Argentina,
    /// inclusive), <c>categoria</c>, <c>cuentaId</c>. 400 <c>rango_invalido</c> o <c>categoria_invalida</c>.
    /// </summary>
    [HttpGet("gastos")]
    [Authorize(Policy = Permisos.FinanzasVer)]
    public Task<ActionResult<PagedResult<EgresoManualDto>>> Gastos(
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] string? categoria,
        [FromQuery] Guid? cuentaId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        ListarAsync(OrigenesDeMovimientoDeDinero.Gasto, desde, hasta, categoria, cuentaId, page, pageSize, ct);

    /// <summary>Registra un retiro por gasto personal (egreso, origen <c>retiro</c>). Mismos errores que el gasto, sin categoría.</summary>
    [HttpPost("retiros")]
    [Authorize(Policy = Permisos.FinanzasRetiros)]
    public async Task<ActionResult<EgresoManualDto>> RegistrarRetiro([FromBody] RegistrarRetiroRequest request, CancellationToken ct)
    {
        var resultado = await registrarRetiro.HandleAsync(
            new RegistrarRetiroCommand(request.Fecha, request.CuentaId, request.Monto, request.Nota, request.OperacionId), ct);
        return resultado.EsExitoso ? StatusCode(StatusCodes.Status201Created, resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Anula un retiro con motivo (movimiento contrario). 404 <c>retiro_inexistente</c>; 409 <c>retiro_ya_anulado</c>.</summary>
    [HttpPost("retiros/{id:guid}/anular")]
    [Authorize(Policy = Permisos.FinanzasRetiros)]
    public Task<ActionResult<EgresoManualDto>> AnularRetiro(Guid id, [FromBody] AnularEgresoManualRequest request, CancellationToken ct) =>
        AnularAsync(OrigenesDeMovimientoDeDinero.Retiro, id, request, ct);

    /// <summary>Retiros paginados (el más nuevo primero) con su anulación. Filtros: <c>desde</c>/<c>hasta</c>, <c>cuentaId</c>.</summary>
    [HttpGet("retiros")]
    [Authorize(Policy = Permisos.FinanzasRetiros)]
    public Task<ActionResult<PagedResult<EgresoManualDto>>> Retiros(
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] Guid? cuentaId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        ListarAsync(OrigenesDeMovimientoDeDinero.Retiro, desde, hasta, null, cuentaId, page, pageSize, ct);

    /// <summary>
    /// Transferencia entre cuentas: egreso en la de origen e ingreso en la de destino con el mismo id. 400
    /// <c>cuenta_obligatoria</c>, <c>cuentas_iguales</c>, <c>monto_invalido</c>, <c>nota_invalida</c>, <c>cuenta_inexistente</c>;
    /// 409 <c>cuenta_inactiva</c>.
    /// </summary>
    [HttpPost("transferencias")]
    [Authorize(Policy = Permisos.FinanzasGastos)]
    public async Task<ActionResult<TransferenciaDto>> Transferir([FromBody] RegistrarTransferenciaRequest request, CancellationToken ct)
    {
        var resultado = await transferir.HandleAsync(
            new RegistrarTransferenciaCommand(
                request.CuentaOrigenId, request.CuentaDestinoId, request.Monto, request.Nota, request.OperacionId),
            ct);
        return resultado.EsExitoso ? StatusCode(StatusCodes.Status201Created, resultado.Valor) : resultado.Error!.ToProblem();
    }

    private async Task<ActionResult<EgresoManualDto>> AnularAsync(
        string origen, Guid id, AnularEgresoManualRequest request, CancellationToken ct)
    {
        var resultado = await anular.HandleAsync(origen, new AnularEgresoManualCommand(id, request.Motivo), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    private async Task<ActionResult<PagedResult<EgresoManualDto>>> ListarAsync(
        string origen, DateOnly? desde, DateOnly? hasta, string? categoria, Guid? cuentaId, int page, int pageSize, CancellationToken ct)
    {
        var resultado = await listar.HandleAsync(
            origen, new ListarEgresosManualesQuery(desde, hasta, categoria, cuentaId, new PageRequest(page, pageSize)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
