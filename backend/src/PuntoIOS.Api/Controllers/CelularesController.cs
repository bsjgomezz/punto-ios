using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.ActualizarCelular;
using PuntoIOS.Application.Features.Celulares.CambiarEstado;
using PuntoIOS.Application.Features.Celulares.ConsultarCelulares;
using PuntoIOS.Application.Features.Celulares.CrearCelular;
using PuntoIOS.Application.Features.Celulares.Fotos;
using PuntoIOS.Application.Features.Celulares.RevelarImei;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Alta de un celular en venta. <c>EstadoFisico</c>: como_nuevo, excelente, muy_bueno, bueno o con_detalles.
/// <c>SaludBateria</c>: 0 a 100 (opcional). <c>Accesorios</c>: caja, cargador, cable, funda, vidrio_templado o auriculares.
/// </summary>
public sealed record CrearCelularRequest(
    string? Marca,
    string? Modelo,
    string? Almacenamiento,
    string? Color,
    string? EstadoFisico,
    int? SaludBateria,
    string? Imei,
    string? Defectos = null,
    List<string>? Accesorios = null,
    string? OtrosAccesorios = null);

/// <summary>Reemplaza todos los datos de la ficha. <c>ActualizarImei</c> en falso deja el IMEI como está.</summary>
public sealed record ActualizarCelularRequest(
    string? Marca,
    string? Modelo,
    string? Almacenamiento,
    string? Color,
    string? EstadoFisico,
    int? SaludBateria,
    string? Defectos = null,
    List<string>? Accesorios = null,
    string? OtrosAccesorios = null,
    bool ActualizarImei = false,
    string? Imei = null);

public sealed record CambiarEstadoCelularRequest(string? NuevoEstado);

[ApiController]
[Route("api/v1/celulares")]
public sealed class CelularesController(
    ListarCelularesHandler listar,
    ObtenerCelularHandler obtener,
    CrearCelularHandler crear,
    ActualizarCelularHandler actualizar,
    CambiarEstadoCelularHandler cambiarEstado,
    RevelarImeiCelularHandler revelarImei,
    HistorialCelularHandler historial,
    AgregarFotoCelularHandler agregarFoto,
    ListarFotosCelularHandler listarFotos,
    ObtenerFotoCelularHandler obtenerFoto,
    EliminarFotoCelularHandler eliminarFoto) : ControllerBase
{
    /// <summary>
    /// Celulares del más nuevo al más viejo. <c>q</c> busca por marca, modelo o color (4 dígitos también buscan el final
    /// del IMEI); <c>estado</c> filtra por un estado. El IMEI va enmascarado.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.CelularesVer)]
    public async Task<ActionResult<PagedResult<CelularResumenDto>>> Listar(
        [FromQuery] string? q,
        [FromQuery] string? estado,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listar.HandleAsync(q, estado, new PageRequest(page, pageSize), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permisos.CelularesVer)]
    public async Task<ActionResult<CelularDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Carga la ficha (nace en borrador). Un IMEI que ya está en otro celular no archivado responde 409.</summary>
    [HttpPost]
    [Authorize(Policy = Permisos.CelularesGestionar)]
    public async Task<ActionResult<CelularDto>> Crear(CrearCelularRequest request, CancellationToken ct)
    {
        var resultado = await crear.HandleAsync(
            new CrearCelularCommand(
                new DatosCelularPedido(
                    request.Marca,
                    request.Modelo,
                    request.Almacenamiento,
                    request.Color,
                    request.EstadoFisico,
                    request.SaludBateria,
                    request.Defectos,
                    request.Accesorios,
                    request.OtrosAccesorios),
                request.Imei),
            ct);

        return resultado.EsExitoso
            ? CreatedAtAction(nameof(Obtener), new { id = resultado.Valor!.Id }, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permisos.CelularesGestionar)]
    public async Task<ActionResult<CelularDto>> Actualizar(Guid id, ActualizarCelularRequest request, CancellationToken ct)
    {
        var resultado = await actualizar.HandleAsync(
            new ActualizarCelularCommand(
                id,
                new DatosCelularPedido(
                    request.Marca,
                    request.Modelo,
                    request.Almacenamiento,
                    request.Color,
                    request.EstadoFisico,
                    request.SaludBateria,
                    request.Defectos,
                    request.Accesorios,
                    request.OtrosAccesorios),
                request.ActualizarImei,
                request.Imei),
            ct);

        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Cambio de estado manual (publicar, ocultar, archivar, restaurar…). Queda registrado.</summary>
    [HttpPost("{id:guid}/estado")]
    [Authorize(Policy = Permisos.CelularesGestionar)]
    public async Task<ActionResult<CelularDto>> CambiarEstado(Guid id, CambiarEstadoCelularRequest request, CancellationToken ct)
    {
        var resultado = await cambiarEstado.HandleAsync(new CambiarEstadoCelularCommand(id, request.NuevoEstado), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>IMEI completo. Es POST porque deja registrado quién lo consultó.</summary>
    [HttpPost("{id:guid}/imei")]
    [Authorize(Policy = Permisos.CelularesVerImei)]
    public async Task<ActionResult<ImeiCelularDto>> RevelarImei(Guid id, CancellationToken ct)
    {
        var resultado = await revelarImei.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("{id:guid}/historial")]
    [Authorize(Policy = Permisos.CelularesVer)]
    public async Task<ActionResult<PagedResult<RegistroHistorialDto>>> Historial(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await historial.HandleAsync(id, new PageRequest(page, pageSize), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Sube una foto (JPG, PNG o WebP, hasta 10 MB; hasta 6 por celular). La primera es la portada.</summary>
    [HttpPost("{id:guid}/fotos")]
    [Authorize(Policy = Permisos.CelularesGestionar)]
    [RequestSizeLimit(FotoCelular.TamanoMaximoBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = FotoCelular.TamanoMaximoBytes + 1024 * 1024)]
    public async Task<ActionResult<FotoCelularDto>> AgregarFoto(Guid id, IFormFile? foto, CancellationToken ct)
    {
        if (foto is null)
        {
            return new Application.Common.Results.Error(
                Application.Common.Results.TipoError.Validacion, "foto_obligatoria", "Elegí una foto.").ToProblem();
        }

        await using var contenido = foto.OpenReadStream();
        var resultado = await agregarFoto.HandleAsync(id, contenido, foto.Length, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("{id:guid}/fotos")]
    [Authorize(Policy = Permisos.CelularesVer)]
    public async Task<ActionResult<IReadOnlyList<FotoCelularDto>>> Fotos(Guid id, CancellationToken ct)
    {
        var resultado = await listarFotos.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("{id:guid}/fotos/{fotoId:guid}")]
    [Authorize(Policy = Permisos.CelularesVer)]
    public async Task<IActionResult> Foto(Guid id, Guid fotoId, CancellationToken ct)
    {
        var resultado = await obtenerFoto.HandleAsync(id, fotoId, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
    }

    /// <summary>Quita una foto (queda registrado). Un celular publicado no puede quedarse sin fotos.</summary>
    [HttpDelete("{id:guid}/fotos/{fotoId:guid}")]
    [Authorize(Policy = Permisos.CelularesGestionar)]
    public async Task<IActionResult> EliminarFoto(Guid id, Guid fotoId, CancellationToken ct)
    {
        var resultado = await eliminarFoto.HandleAsync(id, fotoId, ct);
        return resultado.EsExitoso ? NoContent() : resultado.Error!.ToProblem();
    }
}
