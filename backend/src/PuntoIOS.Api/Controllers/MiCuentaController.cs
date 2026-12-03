using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.Authentication;
using PuntoIOS.Api.MiCuenta;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.MiCuenta.ActualizarPerfil;
using PuntoIOS.Application.Features.MiCuenta.ConsultarMisReparaciones;
using PuntoIOS.Application.Features.MiCuenta.DesvincularReparaciones;
using PuntoIOS.Application.Features.MiCuenta.FotoDePerfil;
using PuntoIOS.Application.Features.MiCuenta.ListarProvincias;
using PuntoIOS.Application.Features.MiCuenta.ObtenerPerfil;
using PuntoIOS.Application.Features.MiCuenta.ResponderPresupuesto;
using PuntoIOS.Application.Features.MiCuenta.VincularReparaciones;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;

namespace PuntoIOS.Api.Controllers;

/// <summary>Perfil de la cuenta de cliente. Nombre y apellido obligatorios; el resto opcional (vacío = sin dato).</summary>
public sealed record PerfilRequest(
    string? Nombre,
    string? Apellido,
    string? Telefono = null,
    string? Localidad = null,
    string? Provincia = null);

/// <summary>Código de seguimiento para vincular la cuenta. Viaja en el cuerpo, igual que en el portal (nunca en la URL).</summary>
public sealed record VincularRequest(string? Codigo);

/// <summary>
/// Respuesta al presupuesto desde la cuenta: el mismo cuerpo que el portal sin <c>codigo</c>. Todo nullable: un dato
/// faltante lo rechaza el caso de uso con 400 <c>solicitud_invalida</c>.
/// </summary>
public sealed record RespuestaPresupuestoCuentaRequest(long? NumeroOrden, int? VersionPresupuesto, bool? Aprobado);

/// <summary>
/// "Mi cuenta" del cliente (S23.8): perfil, foto, vínculo con la ficha de cliente y sus reparaciones. Pide solamente un
/// token válido (política <see cref="Politicas.SesionValida"/>, como <c>/sesion</c>) y trabaja siempre sobre la cuenta de
/// cliente del uid del token: si no hay una (p. ej. alguien del personal), 404 <c>cuenta_inexistente</c>. Las escrituras
/// comparten el límite por IP de la sección <c>MiCuenta</c> (429 <c>demasiadas_consultas</c> con Retry-After).
/// </summary>
[ApiController]
[Authorize(Policy = Politicas.SesionValida)]
[Route("api/v1/mi-cuenta")]
public sealed class MiCuentaController(
    ObtenerPerfilHandler obtenerPerfil,
    ActualizarPerfilHandler actualizarPerfil,
    ListarProvinciasHandler listarProvincias,
    CambiarFotoDePerfilHandler cambiarFoto,
    QuitarFotoDePerfilHandler quitarFoto,
    ObtenerFotoDePerfilHandler obtenerFoto,
    VincularReparacionesHandler vincular,
    DesvincularReparacionesHandler desvincular,
    ConsultarMisReparacionesHandler consultarReparaciones,
    ResponderPresupuestoDesdeCuentaHandler responderPresupuesto)
    : ControllerBase
{
    /// <summary>
    /// Tope del formulario de la foto: más amplio que el máximo de la foto (5 MB) para que una foto un poco más grande
    /// llegue al caso de uso y reciba el 400 <c>foto_muy_grande</c> con su mensaje, en vez de un error genérico.
    /// </summary>
    private const long MaximoDelFormularioDeFoto = 16 * 1024 * 1024;

    [HttpGet("perfil")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PerfilDto>> Perfil(CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await obtenerPerfil.HandleAsync(uid, ct));
    }

    /// <summary>
    /// Guarda el perfil. 400 con un código por campo: <c>nombre_invalido</c>, <c>apellido_invalido</c>,
    /// <c>telefono_invalido</c>, <c>localidad_invalida</c> o <c>provincia_invalida</c>.
    /// </summary>
    [HttpPut("perfil")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PerfilDto>> ActualizarPerfil(PerfilRequest? request, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await actualizarPerfil.HandleAsync(
            new ActualizarPerfilCommand(
                uid, request?.Nombre, request?.Apellido, request?.Telefono, request?.Localidad, request?.Provincia),
            ct);
        return Responder(resultado);
    }

    /// <summary>Provincias para el selector del perfil, en el orden del catálogo.</summary>
    [HttpGet("provincias")]
    public ActionResult<IReadOnlyList<ProvinciaDto>> Provincias() => Ok(listarProvincias.Handle());

    /// <summary>Sube o reemplaza la foto (campo <c>archivo</c>; JPG, PNG o WebP hasta 5 MB). Devuelve el perfil.</summary>
    [HttpPut("foto")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    [RequestSizeLimit(MaximoDelFormularioDeFoto + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximoDelFormularioDeFoto + 1024 * 1024)]
    public async Task<ActionResult<PerfilDto>> CambiarFoto(IFormFile? archivo, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        if (archivo is null)
        {
            return new Error(TipoError.Validacion, ReglasDeFotoDePerfil.FotoInvalida, "Elegí una foto.").ToProblem();
        }

        await using var contenido = archivo.OpenReadStream();
        return Responder(await cambiarFoto.HandleAsync(uid, contenido, archivo.Length, ct));
    }

    [HttpDelete("foto")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PerfilDto>> QuitarFoto(CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await quitarFoto.HandleAsync(uid, ct));
    }

    /// <summary>
    /// La foto de perfil, con su tipo de contenido. Se cachea en el navegador un día: el frontend la pide con
    /// <c>fotoVersion</c> para que un cambio se vea enseguida. 404 <c>sin_foto</c>.
    /// </summary>
    [HttpGet("foto")]
    public async Task<IActionResult> Foto(CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await obtenerFoto.HandleAsync(uid, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=86400";
        return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
    }

    /// <summary>
    /// Vincula la cuenta con la ficha de cliente del código de seguimiento. Mismos controles que el portal: 404
    /// <c>codigo_invalido</c> (uniforme) y 429 <c>demasiados_intentos</c> con Retry-After. 409 <c>cliente_ya_vinculado</c>
    /// o <c>cuenta_ya_vinculada</c>.
    /// </summary>
    [HttpPost("vincular")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PerfilDto>> Vincular(VincularRequest? request, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await vincular.HandleAsync(new VincularReparacionesCommand(uid, request?.Codigo, IpDelCliente()), ct));
    }

    [HttpDelete("vincular")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PerfilDto>> Desvincular(CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await desvincular.HandleAsync(uid, ct));
    }

    /// <summary>Equipos y reparaciones de la ficha vinculada: el mismo cuerpo que el portal. 404 <c>sin_vincular</c>.</summary>
    [HttpGet("reparaciones")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PortalDto>> Reparaciones(CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await consultarReparaciones.HandleAsync(uid, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Aprueba o rechaza la versión vigente del presupuesto de una de sus órdenes, sin código. Mismas respuestas que el
    /// portal (200 idempotente, 400 <c>solicitud_invalida</c>, 404 <c>orden_inexistente</c>, 409
    /// <c>presupuesto_ya_respondido</c> / <c>presupuesto_desactualizado</c> / <c>fuera_de_esperando_aprobacion</c> /
    /// <c>sin_presupuesto_vigente</c>) más 404 <c>sin_vincular</c>.
    /// </summary>
    [HttpPost("presupuesto/respuesta")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PortalDto>> ResponderPresupuesto(
        RespuestaPresupuestoCuentaRequest? request, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await responderPresupuesto.HandleAsync(
            new ResponderPresupuestoDesdeCuentaCommand(uid, request?.NumeroOrden, request?.VersionPresupuesto, request?.Aprobado),
            ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    private string? Uid() => FirebaseClaims.Leer(User)?.Uid;

    private ActionResult<PerfilDto> Responder(Resultado<PerfilDto> resultado) =>
        resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();

    /// <summary>IP de la conexión, igual que en <see cref="PortalController"/> (clave del control de intentos del portal).</summary>
    private string IpDelCliente()
    {
        var direccion = HttpContext.Connection.RemoteIpAddress;
        if (direccion is null)
        {
            return ConsultarPortalHandler.IpDesconocida;
        }

        return (direccion.IsIPv4MappedToIPv6 ? direccion.MapToIPv4() : direccion).ToString();
    }
}
