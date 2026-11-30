using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.Authentication;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Api.Sesion;
using PuntoIOS.Application.Features.Identidad.ObtenerSesion;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Sesión de cualquier cuenta con token válido: personal activo o cuenta de cliente. No usa la política por defecto
/// porque esa exige un usuario local registrado y las cuentas de cliente no lo tienen.
/// </summary>
[ApiController]
[Authorize(Policy = Politicas.SesionValida)]
[EnableRateLimiting(LimitesDeSesion.Consultas)]
[Route("api/v1/sesion")]
public sealed class SesionController(ObtenerSesionHandler handler) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SesionDto>> Get(CancellationToken ct)
    {
        var identidad = FirebaseClaims.Leer(User);
        if (identidad is null)
        {
            return Unauthorized();
        }

        return Ok(await handler.HandleAsync(identidad, ct));
    }
}
