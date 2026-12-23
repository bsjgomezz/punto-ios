using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Auditoria;
using PuntoIOS.Application.Features.Clientes.CrearCliente;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Application.Features.Reparaciones.ActualizarDatosTecnicos;
using PuntoIOS.Application.Features.Reparaciones.AjustesDelPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.CambiarEstado;
using PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes;
using PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.EliminarPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.EntregarOrden;
using PuntoIOS.Application.Features.Reparaciones.EnviarPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.Fotos;
using PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.RecibirEquipo;
using PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Equipo que entra al taller: uno ya registrado (<c>DispositivoId</c>) o uno nuevo (<c>EquipoNuevo</c>).
/// <c>OperacionId</c>: id del envío, para no registrarlo dos veces (opcional; con otro contenido, 409 <c>operacion_repetida</c>).
/// </summary>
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
    ChecklistRequest? Checklist = null,
    Guid? OperacionId = null);

/// <summary>Checklist de ingreso: <c>Items</c> es código → true/false (lo no revisado no se manda).</summary>
public sealed record ChecklistRequest(Dictionary<string, bool>? Items, int? SaludBateria, string? Notas);

public sealed record TipoReparacionDto(string Codigo, string Nombre);

/// <summary>"No realizarlo": informe obligatorio (10 a 2000 caracteres) que verá el cliente.</summary>
public sealed record NoRealizarRequest(string? Informe);

/// <summary>"Reparación terminada": <c>ConfirmaTesteo</c> tiene que venir en true (se volvió a testear el equipo).</summary>
public sealed record TerminarRequest(bool ConfirmaTesteo);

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
/// sin ella queda "Mano de obra"), sin marca, calidad ni proveedor. Repuesto <b>a comprar</b> (sin <c>VarianteId</c>):
/// descripción, <c>Marca</c> y <c>ProveedorId</c> (de GET /api/v1/proveedores) obligatorios; <c>Calidad</c> opcional.
/// Repuesto <b>del stock</b> (S30a): <c>VarianteId</c> + <c>Cantidad</c> (1 a 20); el servidor copia la descripción y el
/// costo del inventario y no exige marca ni proveedor. <c>CostoUnitario</c> es interno (solo lo ve quien tiene
/// <c>repuestos.ver_costos</c>) y lo usa el cálculo del precio sugerido: si lo manda vacío quien no lo ve, se conserva el guardado.
/// </summary>
public sealed record ItemPresupuestoRequest(
    string? Descripcion,
    string? Tipo,
    decimal Monto,
    string? Marca = null,
    string? Calidad = null,
    Guid? ProveedorId = null,
    Guid? VarianteId = null,
    int Cantidad = 1,
    decimal? CostoUnitario = null);

/// <summary>
/// Versión nueva del presupuesto (de 1 a 30 ítems). <c>Enviar</c>: false (por defecto) = "Guardar borrador", que el
/// cliente no ve; true = "Guardar y enviar".
/// </summary>
public sealed record CrearVersionPresupuestoRequest(List<ItemPresupuestoRequest>? Items, bool Enviar = false);

/// <summary>Respuesta a la versión vigente del presupuesto: true = aprobado, false = rechazado.</summary>
public sealed record ResponderPresupuestoRequest(bool Aprobado);

/// <summary>
/// Ajustes del local para el precio del presupuesto (S30a-bis). <c>Bloqueado</c>: null = no cambiarlo (solo quien tiene
/// <c>presupuestos.ajustes_bloquear</c> puede prenderlo o apagarlo). <c>MultiplicadorRepuesto</c>: null = no cambiarlo (solo
/// lo ve y lo cambia quien tiene <c>repuestos.ver_costos</c>).
/// </summary>
public sealed record AjustesDePresupuestoRequest(
    decimal? MultiplicadorRepuesto, decimal ManoDeObraBase, bool? Bloqueado = null);

/// <summary>
/// Entrega del equipo: código de garantía, monto cobrado y método de pago. Reparado (listo para retirar): los tres
/// obligatorios. Devolución sin reparar: sin garantía (null o "sin_garantia") y el cobro opcional (sin monto, sin método).
/// </summary>
public sealed record EntregarOrdenRequest(string? GarantiaCodigo, decimal? MontoCobrado, string? MetodoPago);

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
    EntregarOrdenHandler entregarOrden,
    EnviarPresupuestoHandler enviarPresupuesto,
    ObtenerAjustesDePresupuestoHandler obtenerAjustes,
    ActualizarAjustesDePresupuestoHandler actualizarAjustes) : ControllerBase
{
    /// <summary>
    /// Órdenes de la más nueva a la más vieja. Con <c>clienteId</c>, solo las de ese cliente; con <c>tecnicoId</c>,
    /// solo las asignadas a ese técnico; con <c>soloActivas=true</c>, sin las entregadas ni las canceladas.
    /// Sin <c>soloActivas</c> (o en <c>false</c>) devuelve todas, incluidas las terminadas. Con
    /// <c>plazoVencido=true</c>, solo las que superaron los 30 días de plazo de retiro (S23.5). Con
    /// <c>pendiente=entregar</c>, solo las que esperan retiro: listo para retirar o devolución sin reparar (otro valor, 400
    /// <c>pendiente_invalido</c>).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.ReparacionesVer)]
    public async Task<ActionResult<PagedResult<OrdenResumenDto>>> Listar(
        [FromQuery] Guid? clienteId,
        [FromQuery] Guid? tecnicoId,
        [FromQuery] bool soloActivas = false,
        [FromQuery] bool plazoVencido = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        [FromQuery] string? pendiente = null,
        CancellationToken ct = default)
    {
        var paraEntregar = !string.IsNullOrWhiteSpace(pendiente);
        if (paraEntregar && pendiente!.Trim() != FiltrosDePendienteDeOrden.Entregar)
        {
            return FiltrosDePendienteDeOrden.Invalido().ToProblem();
        }

        return Ok(await listar.HandleAsync(
            new FiltroDeOrdenes(clienteId, tecnicoId, soloActivas, plazoVencido, ParaEntregar: paraEntregar),
            new PageRequest(page, pageSize),
            ct));
    }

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
                    : null,
                request.OperacionId),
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

    /// <summary>Los estados vigentes de una orden (SDD §6), con su nombre para mostrar.</summary>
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

    // Acciones de estado (SDD §6). Una por transición, cada una con su permiso; no hay cambio de estado genérico. Todas
    // corren con la orden bloqueada, quedan en el historial (desde/hacia, quién) y avisan. Una acción que no corresponde al
    // estado actual responde 409: "ya_en_estado" si la orden ya está en el destino (p. ej. un doble clic) o
    // "transicion_invalida".

    /// <summary>"Dispositivo recibido": a la espera de recibir → recibido. Recepción.</summary>
    [HttpPost("{id:guid}/recibir")]
    [Authorize(Policy = Permisos.ReparacionesRecepcion)]
    public Task<ActionResult<OrdenReparacionDto>> MarcarRecibido(Guid id, CancellationToken ct) =>
        EjecutarAccionAsync(new CambiarEstadoOrdenCommand(id, AccionDeEstado.Recibir), ct);

    /// <summary>"Empezar a diagnosticar": recibido → diagnosticando. Técnico.</summary>
    [HttpPost("{id:guid}/diagnostico/iniciar")]
    [Authorize(Policy = Permisos.ReparacionesTrabajoTecnico)]
    public Task<ActionResult<OrdenReparacionDto>> IniciarDiagnostico(Guid id, CancellationToken ct) =>
        EjecutarAccionAsync(new CambiarEstadoOrdenCommand(id, AccionDeEstado.EmpezarDiagnostico), ct);

    /// <summary>
    /// "No realizarlo": diagnosticando → devolución sin reparar, con informe obligatorio (10 a 2000 caracteres; 400
    /// <c>informe_invalido</c>) que verá el cliente. Técnico.
    /// </summary>
    [HttpPost("{id:guid}/no-realizar")]
    [Authorize(Policy = Permisos.ReparacionesTrabajoTecnico)]
    public Task<ActionResult<OrdenReparacionDto>> NoRealizar(Guid id, NoRealizarRequest request, CancellationToken ct) =>
        EjecutarAccionAsync(new CambiarEstadoOrdenCommand(id, AccionDeEstado.NoRealizar, Informe: request.Informe), ct);

    /// <summary>
    /// "Reparación terminada": aprobado → listo para retirar. Exige <c>confirmaTesteo: true</c> (400
    /// <c>confirmacion_requerida</c>). Técnico.
    /// </summary>
    [HttpPost("{id:guid}/terminar")]
    [Authorize(Policy = Permisos.ReparacionesTrabajoTecnico)]
    public Task<ActionResult<OrdenReparacionDto>> Terminar(Guid id, TerminarRequest request, CancellationToken ct) =>
        EjecutarAccionAsync(new CambiarEstadoOrdenCommand(id, AccionDeEstado.Terminar, ConfirmaTesteo: request.ConfirmaTesteo), ct);

    /// <summary>Cancelar: a la espera de recibir o recibido → cancelado. Solo administración.</summary>
    [HttpPost("{id:guid}/cancelar")]
    [Authorize(Policy = Permisos.ReparacionesCancelar)]
    public Task<ActionResult<OrdenReparacionDto>> Cancelar(Guid id, CancellationToken ct) =>
        EjecutarAccionAsync(new CambiarEstadoOrdenCommand(id, AccionDeEstado.Cancelar), ct);

    private async Task<ActionResult<OrdenReparacionDto>> EjecutarAccionAsync(CambiarEstadoOrdenCommand comando, CancellationToken ct)
    {
        var resultado = await cambiarEstado.HandleAsync(comando, ct);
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
    /// Crea una versión nueva del presupuesto (nunca se edita una existente): borrador, o borrador y envío en un paso con
    /// <c>enviar: true</c> (diagnosticando o aprobado → esperando aprobación). Solo con la orden diagnosticando, esperando
    /// aprobación o aprobada (si no, 409 <c>presupuesto_no_editable</c>).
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
                    .Select(i => new ItemPresupuestoInput(
                        i?.Descripcion, i?.Tipo, i?.Monto ?? 0, i?.Marca, i?.Calidad, i?.ProveedorId,
                        i?.VarianteId, i?.Cantidad ?? 1, i?.CostoUnitario))
                    .ToList(),
                request.Enviar),
            ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// "Enviar presupuesto": envía al cliente la versión vigente, que tiene que ser un borrador (409
    /// <c>presupuesto_ya_enviado</c> si ya se envió). Diagnosticando o aprobado → esperando aprobación.
    /// </summary>
    [HttpPost("{id:guid}/presupuestos/vigente/enviar")]
    [Authorize(Policy = Permisos.PresupuestosGestionar)]
    public async Task<ActionResult<OrdenReparacionDto>> EnviarPresupuesto(Guid id, CancellationToken ct)
    {
        var resultado = await enviarPresupuesto.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Elimina la versión vigente del presupuesto (borrado lógico: queda en el historial de versiones como eliminada) y
    /// vuelve a ser vigente la anterior, si hay. No se puede si está aprobada ni fuera de los estados en que se presupuesta.
    /// Eliminar un borrador no cambia el estado; eliminar la enviada con la orden esperando aprobación la lleva a lo que
    /// corresponde según la enviada que queda (ninguna o rechazada: diagnosticando; aprobada: aprobado). Devuelve la orden.
    /// </summary>
    [HttpDelete("{id:guid}/presupuestos/vigente")]
    [Authorize(Policy = Permisos.PresupuestosGestionar)]
    public async Task<ActionResult<OrdenReparacionDto>> EliminarPresupuesto(Guid id, CancellationToken ct)
    {
        var resultado = await eliminarPresupuesto.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Aprueba o rechaza (en nombre del cliente) la versión enviada vigente del presupuesto y mueve el estado de la orden:
    /// a aprobado o a devolución sin reparar. Solo con la orden esperando aprobación, y una sola vez por versión. Un
    /// borrador no se responde.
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
    /// "Dispositivo entregado": registra la garantía y el cobro, y mueve el estado a "entregado". Solo desde "listo para
    /// retirar" (garantía, monto y método obligatorios) o "devolución sin reparar" (sin garantía; cobro opcional).
    /// Recepción.
    /// </summary>
    [HttpPost("{id:guid}/entrega")]
    [Authorize(Policy = Permisos.ReparacionesRecepcion)]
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

    /// <summary>
    /// Ajustes del local para el precio del presupuesto (S30a-bis): multiplicador de los repuestos, mano de obra base y si
    /// los montos están bloqueados. El multiplicador va en null sin <c>repuestos.ver_costos</c>. Si nunca se guardaron, devuelve los valores iniciales (2.00, $20.000, sin bloquear).
    /// </summary>
    [HttpGet("presupuesto/ajustes")]
    [Authorize(Policy = Permisos.PresupuestosGestionar)]
    public async Task<ActionResult<AjustesDePresupuestoDto>> ObtenerAjustes(CancellationToken ct) =>
        Ok(await obtenerAjustes.HandleAsync(ct));

    /// <summary>
    /// Cambia los ajustes del local. <c>presupuestos.ajustes</c> cambia los valores mientras no estén bloqueados;
    /// <c>presupuestos.ajustes_bloquear</c> cambia siempre y prende o apaga el bloqueo.
    /// </summary>
    [HttpPut("presupuesto/ajustes")]
    [Authorize(Policy = Permisos.PresupuestosAjustes)]
    public async Task<ActionResult<AjustesDePresupuestoDto>> ActualizarAjustes(
        AjustesDePresupuestoRequest request, CancellationToken ct)
    {
        var resultado = await actualizarAjustes.HandleAsync(
            new ActualizarAjustesDePresupuestoCommand(
                request.MultiplicadorRepuesto, request.ManoDeObraBase, request.Bloqueado),
            ct);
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
