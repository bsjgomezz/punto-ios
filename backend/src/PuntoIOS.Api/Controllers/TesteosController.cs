using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Api.Testeos;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Testeos;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Testeos;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Testeo del equipo desde las tres fichas del panel. Verlos pide el permiso de ver la ficha; iniciarlos, el de trabajar con
/// ella. <c>POST</c>: 201 con el código del QR (única vez que se muestra). 404 <c>ficha_inexistente</c>.
/// </summary>
[ApiController]
[Route("api/v1")]
public sealed class TesteosController(IniciarTesteoHandler iniciar, ListarTesteosHandler listar) : ControllerBase
{
    [HttpGet("reparaciones/{id:guid}/testeos")]
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public Task<ActionResult<PagedResult<TesteoDto>>> DeLaOrden(
        Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultPageSize, CancellationToken ct = default) =>
        ListarAsync(OrigenesDeTesteo.Reparacion, id, page, pageSize, ct);

    [HttpPost("reparaciones/{id:guid}/testeos")]
    [Authorize(Policy = Politicas.ReparacionesTestear)]
    public Task<ActionResult<TesteoIniciadoDto>> IniciarEnLaOrden(Guid id, CancellationToken ct) =>
        IniciarAsync(OrigenesDeTesteo.Reparacion, id, ct);

    [HttpGet("canjes/{id:guid}/testeos")]
    [Authorize(Policy = Permisos.CanjesVer)]
    public Task<ActionResult<PagedResult<TesteoDto>>> DelCanje(
        Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultPageSize, CancellationToken ct = default) =>
        ListarAsync(OrigenesDeTesteo.Canje, id, page, pageSize, ct);

    [HttpPost("canjes/{id:guid}/testeos")]
    [Authorize(Policy = Permisos.CanjesGestionar)]
    public Task<ActionResult<TesteoIniciadoDto>> IniciarEnElCanje(Guid id, CancellationToken ct) =>
        IniciarAsync(OrigenesDeTesteo.Canje, id, ct);

    [HttpGet("celulares/{id:guid}/testeos")]
    [Authorize(Policy = Permisos.CelularesVer)]
    public Task<ActionResult<PagedResult<TesteoDto>>> DelCelular(
        Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = PageRequest.DefaultPageSize, CancellationToken ct = default) =>
        ListarAsync(OrigenesDeTesteo.Celular, id, page, pageSize, ct);

    [HttpPost("celulares/{id:guid}/testeos")]
    [Authorize(Policy = Permisos.CelularesGestionar)]
    public Task<ActionResult<TesteoIniciadoDto>> IniciarEnElCelular(Guid id, CancellationToken ct) =>
        IniciarAsync(OrigenesDeTesteo.Celular, id, ct);

    private async Task<ActionResult<PagedResult<TesteoDto>>> ListarAsync(
        string origen, Guid id, int page, int pageSize, CancellationToken ct)
    {
        var resultado = await listar.HandleAsync(origen, id, new PageRequest(page, pageSize), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    private async Task<ActionResult<TesteoIniciadoDto>> IniciarAsync(string origen, Guid id, CancellationToken ct)
    {
        var resultado = await iniciar.HandleAsync(origen, id, ct);
        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : resultado.Error!.ToProblem();
    }
}

/// <summary>El código viaja en el cuerpo (no en la URL) para que no quede en los logs de acceso.</summary>
public sealed record ConsultaTesteoRequest(string? Codigo);

public sealed record CompletarTesteoRequest(string? Codigo, IReadOnlyList<ResultadoDePrueba?>? Resultados, string? Notas);

/// <summary>Lo que usa el iPhone que se está probando, sin ingresar: solo con el código. Con límite por IP (429).</summary>
[ApiController]
[Route("api/v1/publico/testeos")]
[AllowAnonymous]
[EncabezadosDelPortal]
[EnableRateLimiting(LimitesDeTesteos.Pedidos)]
[RequestSizeLimit(16 * 1024)]
public sealed class TesteosPublicoController(ConsultarTesteoHandler consultar, CompletarTesteoHandler completar) : ControllerBase
{
    /// <summary>404 <c>testeo_no_disponible</c>; 409 <c>testeo_ya_guardado</c>.</summary>
    [HttpPost("consulta")]
    public async Task<ActionResult<TesteoPublicoDto>> Consultar(ConsultaTesteoRequest? request, CancellationToken ct)
    {
        var resultado = await consultar.HandleAsync(request?.Codigo, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Guarda el resultado, una sola vez. 400 <c>resultados_invalidos</c>, <c>testeo_vacio</c> o <c>notas_invalidas</c>; 404
    /// <c>testeo_no_disponible</c>; 409 <c>testeo_ya_guardado</c>.
    /// </summary>
    [HttpPost("resultado")]
    public async Task<ActionResult<TesteoPublicoDto>> Completar(CompletarTesteoRequest? request, CancellationToken ct)
    {
        var resultado = await completar.HandleAsync(
            new CompletarTesteoCommand(request?.Codigo, request?.Resultados, request?.Notas), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }
}
