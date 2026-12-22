using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Features.Panel;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Panel de inicio del personal. Basta con estar registrado y activo (la política por defecto; una cuenta de cliente recibe
/// 403): el caso de uso revisa los permisos de cada renglón.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/panel")]
public sealed class PanelController(ObtenerPendientesHandler pendientes) : ControllerBase
{
    /// <summary>
    /// "Para hacer hoy": <c>{ pendientes: [{ codigo, cantidad }] }</c>, en orden fijo, sin ceros y solo lo que el usuario
    /// puede resolver (vacío si no tiene ninguno de los permisos).
    /// </summary>
    [HttpGet("pendientes")]
    public async Task<ActionResult<PendientesDto>> Pendientes(CancellationToken ct) => Ok(await pendientes.HandleAsync(ct));
}
