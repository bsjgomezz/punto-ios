using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Clientes.CrearCliente;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Application.Features.Reparaciones.ActualizarDatosTecnicos;
using PuntoIOS.Application.Features.Reparaciones.CambiarEstado;
using PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes;
using PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.EliminarPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.EntregarOrden;
using PuntoIOS.Application.Features.Reparaciones.Fotos;
using PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.RecibirEquipo;
using PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Api.Controllers;

/// <summary>Equipo que entra al taller: uno ya registrado (<c>DispositivoId</c>) o uno nuevo (<c>EquipoNuevo</c>).</summary>
public sealed record RecibirEquipoRequest(
    Guid ClienteId,
    Guid? DispositivoId,
    EquipoNuevoRequest? EquipoNuevo,
    string? ProblemaInformado,
    IReadOnlyList<string>? TiposReparacion,
    string? OtroTipoDescripcion = null,
    Guid? TecnicoId = null,
    DateOnly? FechaEstimadaEntrega = null,
    string? DesbloqueoTipo = null,
    string? DesbloqueoValor = null,
    ChecklistRequest? Checklist = null);

/// <summary>Checklist de ingreso: <c>Items</c> es código → true/false (lo no revisado no se manda).</summary>
public sealed record ChecklistRequest(Dictionary<string, bool>? Items, int? SaludBateria, string? Notas);

public sealed record TipoReparacionDto(string Codigo, string Nombre);

public sealed record CambiarEstadoRequest(string? NuevoEstado);

/// <summary>Datos técnicos de la reparación. Reemplaza todos los campos: lo que se manda vacío o null queda vacío.</summary>
public sealed record ActualizarDatosTecnicosRequest(
    string? Pruebas,
    string? Diagnostico,
    string? Mediciones,
    List<string>? ComponentesAfectados,
    string? TrabajoRealizado,
    string? NotasInternas);

/// <summary>
/// Ítem del presupuesto. <c>Tipo</c>: "mano_obra" o "repuesto". Mano de obra: solo el monto (la descripción es opcional;
/// sin ella queda "Mano de obra"), sin marca, calidad ni proveedor. Repuesto: descripción, <c>Marca</c> y
/// <c>ProveedorId</c> (de GET /api/v1/proveedores) obligatorios; <c>Calidad</c> opcional (p. ej. "OLED").
/// </summary>
public sealed record ItemPresupuestoRequest(
    string? Descripcion,
    string? Tipo,
    decimal Monto,
    string? Marca = null,
    string? Calidad = null,
    Guid? ProveedorId = null);

/// <summary>Versión nueva del presupuesto (de 1 a 30 ítems).</summary>
public sealed record CrearVersionPresupuestoRequest(List<ItemPresupuestoRequest>? Items);

/// <summary>Respuesta a la versión vigente del presupuesto: true = aprobado, false = rechazado.</summary>
public sealed record ResponderPresupuestoRequest(bool Aprobado);

/// <summary>Entrega del equipo: código de garantía, monto cobrado y método de pago.</summary>
public sealed record EntregarOrdenRequest(string? GarantiaCodigo, decimal MontoCobrado, string? MetodoPago);

[ApiController]
[Route("api/v1/reparaciones")]
public sealed class ReparacionesController(
    RecibirEquipoHandler recibir,
    ObtenerOrdenHandler obtener,
    ListarOrdenesHandler listar,
    ListarTecnicosHandler tecnicos,
    VerDesbloqueoHandler verDesbloqueo,
    HistorialOrdenHandler historial,
    AgregarFotoHandler agregarFoto,
    ListarFotosHandler listarFotos,
    ObtenerFotoHandler obtenerFoto,
    EliminarFotoHandler eliminarFoto,
    CambiarEstadoOrdenHandler cambiarEstado,
    ActualizarDatosTecnicosHandler actualizarDatosTecnicos,
    CrearVersionPresupuestoHandler crearPresupuesto,
    ListarVersionesPresupuestoHandler listarPresupuestos,
    ResponderPresupuestoHandler responderPresupuesto,
    EliminarPresupuestoHandler eliminarPresupuesto,
    EntregarOrdenHandler entregarOrden) : ControllerBase
{
    /// <summary>
    /// Órdenes de la más nueva a la más vieja. Con <c>clienteId</c>, solo las de ese cliente; con <c>tecnicoId</c>,
    /// solo las asignadas a ese técnico; con <c>soloActivas=true</c>, sin las entregadas ni las canceladas.
    /// Sin <c>soloActivas</c> (o en <c>false</c>) devuelve todas, incluidas las terminadas.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public async Task<ActionResult<PagedResult<OrdenResumenDto>>> Listar(
        [FromQuery] Guid? clienteId,
        [FromQuery] Guid? tecnicoId,
        [FromQuery] bool soloActivas = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default) =>
        Ok(await listar.HandleAsync(new FiltroDeOrdenes(clienteId, tecnicoId, soloActivas), new PageRequest(page, pageSize), ct));

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public async Task<ActionResult<OrdenReparacionDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Recibe un equipo y crea la orden (y el equipo, si es nuevo) en una sola operación.</summary>
    [HttpPost]
    [Authorize(Policy = Permisos.ReparacionesCrear)]
    public async Task<ActionResult<OrdenReparacionDto>> Recibir(RecibirEquipoRequest request, CancellationToken ct)
    {
        var resultado = await recibir.HandleAsync(
            new RecibirEquipoCommand(
                request.ClienteId,
                request.DispositivoId,
                request.EquipoNuevo is { } e ? new EquipoNuevo(e.Marca, e.Modelo, e.Almacenamiento, e.Color, e.ImeiSerie) : null,
                request.ProblemaInformado,
                request.TiposReparacion,
                request.OtroTipoDescripcion,
                request.TecnicoId,
                request.FechaEstimadaEntrega,
                request.DesbloqueoTipo,
                request.DesbloqueoValor,
                request.Checklist is { } c
                    ? new ChecklistIngreso(
                        (c.Items ?? []).Select(i => new ItemChecklist(i.Key, i.Value)).ToList(), c.SaludBateria, c.Notas)
                    : null),
            ct);

        return resultado.EsExitoso
            ? CreatedAtAction(nameof(Obtener), new { id = resultado.Valor!.Id }, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>Tipos de reparación que se pueden marcar al recibir un equipo.</summary>
    [HttpGet("tipos")]
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public ActionResult<IReadOnlyList<TipoReparacionDto>> Tipos() =>
        Ok(TiposDeReparacion.Catalogo.Select(t => new TipoReparacionDto(t.Key, t.Value)).ToList());

    /// <summary>Todos los estados posibles de una orden, con su nombre para mostrar.</summary>
    [HttpGet("estados")]
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public ActionResult<IReadOnlyList<TipoReparacionDto>> Estados() =>
        Ok(EstadosDeReparacion.Catalogo.Select(e => new TipoReparacionDto(e.Key, e.Value)).ToList());

    /// <summary>Personas a las que se les puede asignar una reparación.</summary>
    [HttpGet("tecnicos")]
    [Authorize(Policy = Permisos.ReparacionesCrear)]
    public async Task<ActionResult<IReadOnlyList<UsuarioResumen>>> Tecnicos(CancellationToken ct) =>
        Ok(await tecnicos.HandleAsync(ct));

    /// <summary>Código o patrón de desbloqueo. Es POST porque deja registrado quién lo vio.</summary>
    [HttpPost("{id:guid}/desbloqueo")]
    [Authorize(Policy = Permisos.ReparacionesVerDesbloqueo)]
    public async Task<ActionResult<DesbloqueoDto>> VerDesbloqueo(Guid id, CancellationToken ct)
    {
        var resultado = await verDesbloqueo.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Pasa la orden a otro estado (solo transiciones permitidas). Queda registrado en el historial.</summary>
    [HttpPost("{id:guid}/estado")]
    [Authorize(Policy = Permisos.ReparacionesCambiarEstado)]
    public async Task<ActionResult<OrdenReparacionDto>> CambiarEstado(Guid id, CambiarEstadoRequest request, CancellationToken ct)
    {
        var resultado = await cambiarEstado.HandleAsync(new CambiarEstadoOrdenCommand(id, request.NuevoEstado), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Reemplaza los datos técnicos (pruebas, diagnóstico, mediciones, componentes afectados, trabajo realizado y notas internas).
    /// Solo quien trabaja en reparaciones. Los campos que cambiaron quedan en el historial.
    /// </summary>
    [HttpPut("{id:guid}/datos-tecnicos")]
    [Authorize(Policy = Permisos.ReparacionesReparar)]
    public async Task<ActionResult<OrdenReparacionDto>> ActualizarDatosTecnicos(
        Guid id, ActualizarDatosTecnicosRequest request, CancellationToken ct)
    {
        var resultado = await actualizarDatosTecnicos.HandleAsync(
            new ActualizarDatosTecnicosCommand(
                id, request.Pruebas, request.Diagnostico, request.Mediciones, request.ComponentesAfectados,
                request.TrabajoRealizado, request.NotasInternas),
            ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Crea una versión nueva del presupuesto (nunca se edita una existente). Según el estado, la orden avanza
    /// (por ejemplo, de esperando presupuesto a presupuesto enviado). No se puede en una orden entregada o cancelada.
    /// </summary>
    [HttpPost("{id:guid}/presupuestos")]
    [Authorize(Policy = Permisos.PresupuestosGestionar)]
    public async Task<ActionResult<OrdenReparacionDto>> CrearVersionPresupuesto(
        Guid id, CrearVersionPresupuestoRequest request, CancellationToken ct)
    {
        var resultado = await crearPresupuesto.HandleAsync(
            new CrearVersionPresupuestoCommand(
                id,
                request.Items?
                    .Select(i => new ItemPresupuestoInput(i?.Descripcion, i?.Tipo, i?.Monto ?? 0, i?.Marca, i?.Calidad, i?.ProveedorId))
                    .ToList()),
            ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Elimina la versión vigente del presupuesto (borrado lógico: queda en el historial de versiones como eliminada) y
    /// vuelve a ser vigente la anterior, si hay. No se puede si está aprobada ni en una orden entregada o cancelada. Si la
    /// orden estaba en presupuesto enviado, esperando aprobación o rechazado, vuelve al estado que corresponde a la nueva
    /// vigente (sin ninguna, a esperando presupuesto). Devuelve la orden actualizada.
    /// </summary>
    [HttpDelete("{id:guid}/presupuestos/vigente")]
    [Authorize(Policy = Permisos.PresupuestosGestionar)]
    public async Task<ActionResult<OrdenReparacionDto>> EliminarPresupuesto(Guid id, CancellationToken ct)
    {
        var resultado = await eliminarPresupuesto.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Aprueba o rechaza la versión vigente del presupuesto y mueve el estado de la orden en consecuencia (a aprobado o
    /// presupuesto rechazado). Solo con la orden esperando aprobación, y una sola vez por versión.
    /// </summary>
    [HttpPost("{id:guid}/presupuestos/respuesta")]
    [Authorize(Policy = Permisos.PresupuestosGestionar)]
    public async Task<ActionResult<OrdenReparacionDto>> ResponderPresupuesto(
        Guid id, ResponderPresupuestoRequest request, CancellationToken ct)
    {
        var resultado = await responderPresupuesto.HandleAsync(new ResponderPresupuestoCommand(id, request.Aprobado), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Entrega el equipo: registra la garantía elegida y el cobro, y mueve el estado a "entregado". Solo desde
    /// "listo para retirar", "presupuesto rechazado" o "irreparable".
    /// </summary>
    [HttpPost("{id:guid}/entrega")]
    [Authorize(Policy = Permisos.ReparacionesEntregar)]
    public async Task<ActionResult<OrdenReparacionDto>> Entregar(Guid id, EntregarOrdenRequest request, CancellationToken ct)
    {
        var resultado = await entregarOrden.HandleAsync(
            new EntregarOrdenCommand(id, request.GarantiaCodigo, request.MontoCobrado, request.MetodoPago), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Todas las versiones de presupuesto de la orden, de la más nueva a la más vieja.</summary>
    [HttpGet("{id:guid}/presupuestos")]
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public async Task<ActionResult<IReadOnlyList<VersionDePresupuestoDto>>> ListarVersionesPresupuesto(Guid id, CancellationToken ct)
    {
        var resultado = await listarPresupuestos.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("{id:guid}/historial")]
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public async Task<ActionResult<PagedResult<RegistroHistorialDto>>> Historial(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await historial.HandleAsync(id, new PageRequest(page, pageSize), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Sube una foto del equipo (JPG, PNG o WebP, hasta 10 MB; hasta 10 por orden).</summary>
    [HttpPost("{id:guid}/fotos")]
    [Authorize(Policy = Permisos.ReparacionesCrear)]
    [RequestSizeLimit(FotoOrden.TamanoMaximoBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = FotoOrden.TamanoMaximoBytes + 1024 * 1024)]
    public async Task<ActionResult<FotoDto>> AgregarFoto(Guid id, IFormFile? foto, CancellationToken ct)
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
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public async Task<ActionResult<IReadOnlyList<FotoDto>>> Fotos(Guid id, CancellationToken ct)
    {
        var resultado = await listarFotos.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("{id:guid}/fotos/{fotoId:guid}")]
    [Authorize(Policy = Permisos.ReparacionesVer)]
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

    /// <summary>
    /// Quita una foto (borrado lógico: queda registrado quién y cuándo). Con la orden entregada o cancelada responde 409
    /// <c>fotos_no_editables</c>.
    /// </summary>
    [HttpDelete("{id:guid}/fotos/{fotoId:guid}")]
    [Authorize(Policy = Permisos.ReparacionesCrear)]
    public async Task<IActionResult> EliminarFoto(Guid id, Guid fotoId, CancellationToken ct)
    {
        var resultado = await eliminarFoto.HandleAsync(id, fotoId, ct);
        return resultado.EsExitoso ? NoContent() : resultado.Error!.ToProblem();
    }
}
