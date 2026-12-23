using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Accesorios.ActualizarProducto;
using PuntoIOS.Application.Features.Accesorios.CambiarEstado;
using PuntoIOS.Application.Features.Accesorios.ConsultarProductos;
using PuntoIOS.Application.Features.Accesorios.CrearProducto;
using PuntoIOS.Application.Features.Accesorios.Fotos;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Accesorios.Variantes;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Controllers;

/// <summary>
/// Alta o edición de un accesorio. <c>Tipo</c>: cargador, cable, bateria, funda, vidrio, auricular, soporte, otro o
/// repuesto (este exige repuestos.gestionar; al editar no se puede pasar de repuesto a otro tipo ni al revés).
/// <c>Nombre</c>: 2 a 80. <c>Marca</c>: hasta 40 (opcional). <c>Descripcion</c>: hasta 1000 (opcional).
/// <c>ModelosCompatibles</c>: hasta 30 etiquetas de 2 a 40 caracteres; vacía = universal.
/// </summary>
public sealed record ProductoRequest(
    string? Tipo,
    string? Nombre,
    string? Marca = null,
    string? Descripcion = null,
    List<string>? ModelosCompatibles = null);

public sealed record CambiarEstadoProductoRequest(string? Estado);

/// <summary>
/// Variante nueva. <c>Sku</c>: opcional (si falta se genera ACC-000001…). <c>Precio</c>: en pesos, mayor a cero.
/// <c>Costo</c>: opcional, exige accesorios.ver_costos. <c>StockMinimo</c>: 0 a 9999 (por defecto 0), exige accesorios.stock_minimo.
/// <c>StockInicial</c>: mayor a cero registra un ingreso "Stock inicial".
/// </summary>
public sealed record AgregarVarianteRequest(
    string? Nombre,
    string? Sku = null,
    decimal? Precio = null,
    decimal? Costo = null,
    int? StockMinimo = null,
    int? StockInicial = null);

/// <summary>
/// Edición de una variante (sin stock: el stock solo cambia con movimientos). <c>Sku</c> vacío deja el actual;
/// <c>Costo</c> solo se aplica con accesorios.ver_costos; <c>StockMinimo</c> (exige accesorios.stock_minimo) y <c>Activa</c> null dejan los actuales.
/// <c>ActualizarCosto</c> en false: la persona no tocó el costo, queda el que hay ahora (una compra pudo haberlo cambiado).
/// </summary>
public sealed record ActualizarVarianteRequest(
    string? Nombre,
    string? Sku = null,
    decimal? Precio = null,
    decimal? Costo = null,
    int? StockMinimo = null,
    bool? Activa = null,
    bool ActualizarCosto = true);

/// <summary>
/// Movimiento de stock. <c>Tipo</c>: ingreso, ajuste_positivo, ajuste_negativo o devolucion. <c>Cantidad</c>: 1 a 99999.
/// <c>Motivo</c>: obligatorio en los ajustes (3 a 200). <c>CostoUnitario</c>: solo en un ingreso, exige accesorios.ver_costos.
/// </summary>
public sealed record RegistrarMovimientoRequest(
    string? Tipo,
    int? Cantidad,
    string? Motivo = null,
    decimal? CostoUnitario = null);

/// <summary>Ids de todas las fotos sin quitar del accesorio, en el orden nuevo (la primera es la portada).</summary>
public sealed record ReordenarFotosProductoRequest(List<Guid>? FotoIds);

/// <summary>
/// Accesorios de la tienda (S23.9): productos, variantes, movimientos de stock y fotos. Todo queda auditado.
/// <para>
/// Autorización por tipo (S29b): el listado nunca trae repuestos (tienen su sección, <c>/api/v1/repuestos</c>). Los
/// endpoints por id admiten los permisos de las dos secciones y el caso de uso exige el del tipo del producto: sobre un
/// repuesto, ver pide repuestos.ver y todo cambio (datos, estado, variantes, fotos, stock) repuestos.gestionar —
/// accesorios.gestionar y accesorios.stock ya no alcanzan—; sobre cualquier otro tipo, accesorios.*. Sin el permiso del
/// tipo: 403 <c>sin_permiso_repuestos</c> / <c>sin_permiso_accesorios</c> (403 y no 404: el producto existe y la
/// política del endpoint ya admitió a quien llama). Un producto no cambia entre repuesto y otro tipo (409
/// <c>cambio_de_tipo_no_permitido</c>).
/// </para>
/// </summary>
[ApiController]
[Route("api/v1/accesorios")]
public sealed class AccesoriosController(
    ListarProductosHandler listar,
    ObtenerProductoHandler obtener,
    ListarTiposDeAccesorioHandler tipos,
    CrearProductoHandler crear,
    ActualizarProductoHandler actualizar,
    CambiarEstadoProductoHandler cambiarEstado,
    AgregarVarianteHandler agregarVariante,
    ActualizarVarianteHandler actualizarVariante,
    ListarMovimientosHandler listarMovimientos,
    RegistrarMovimientoHandler registrarMovimiento,
    AgregarFotoProductoHandler agregarFoto,
    ListarFotosProductoHandler listarFotos,
    ObtenerFotoProductoHandler obtenerFoto,
    EliminarFotoProductoHandler eliminarFoto,
    ReordenarFotosProductoHandler reordenarFotos) : ControllerBase
{
    /// <summary>
    /// Accesorios del más nuevo al más viejo. <c>buscar</c>: nombre, marca, modelos o SKU (sin distinguir tildes);
    /// <c>tipo</c> y <c>estado</c> filtran por código; <c>stockBajo=true</c>: solo los que tienen alguna variante activa en
    /// su mínimo o por debajo, sin los archivados (salvo con <c>estado=archivado</c>). Nunca trae repuestos, aunque se pida <c>tipo=repuesto</c> (S29b).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Permisos.AccesoriosVer)]
    public async Task<ActionResult<PagedResult<ProductoResumenDto>>> Listar(
        [FromQuery] string? buscar,
        [FromQuery] string? tipo,
        [FromQuery] string? estado,
        [FromQuery] bool? stockBajo,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listar.HandleAsync(
            new ListarProductosQuery(buscar, tipo, estado, stockBajo == true, new PageRequest(page, pageSize)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("tipos")]
    [Authorize(Policy = Permisos.AccesoriosVer)]
    public ActionResult<IReadOnlyList<TipoDeAccesorioDto>> Tipos() => Ok(tipos.Handle());

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Politicas.ProductosVer)]
    public async Task<ActionResult<ProductoDto>> Obtener(Guid id, CancellationToken ct)
    {
        var resultado = await obtener.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Carga un accesorio (nace en borrador). Queda registrado.</summary>
    [HttpPost]
    [Authorize(Policy = Politicas.ProductosGestionar)]
    public async Task<ActionResult<ProductoDto>> Crear(ProductoRequest request, CancellationToken ct)
    {
        var resultado = await crear.HandleAsync(Datos(request), ct);
        return resultado.EsExitoso
            ? CreatedAtAction(nameof(Obtener), new { id = resultado.Valor!.Id }, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politicas.ProductosGestionar)]
    public async Task<ActionResult<ProductoDto>> Actualizar(Guid id, ProductoRequest request, CancellationToken ct)
    {
        var resultado = await actualizar.HandleAsync(new ActualizarProductoCommand(id, Datos(request)), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Publicar, ocultar o archivar. 409 transicion_invalida, faltan_fotos o faltan_variantes.</summary>
    [HttpPost("{id:guid}/estado")]
    [Authorize(Policy = Politicas.ProductosGestionar)]
    public async Task<ActionResult<ProductoDto>> CambiarEstado(Guid id, CambiarEstadoProductoRequest request, CancellationToken ct)
    {
        var resultado = await cambiarEstado.HandleAsync(new CambiarEstadoProductoCommand(id, request.Estado), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpPost("{id:guid}/variantes")]
    [Authorize(Policy = Politicas.ProductosGestionar)]
    public async Task<ActionResult<ProductoDto>> AgregarVariante(Guid id, AgregarVarianteRequest request, CancellationToken ct)
    {
        var resultado = await agregarVariante.HandleAsync(
            new AgregarVarianteCommand(
                id, request.Nombre, request.Sku, request.Precio, request.Costo, request.StockMinimo, request.StockInicial),
            ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpPut("{id:guid}/variantes/{varianteId:guid}")]
    [Authorize(Policy = Politicas.ProductosGestionar)]
    public async Task<ActionResult<ProductoDto>> ActualizarVariante(
        Guid id, Guid varianteId, ActualizarVarianteRequest request, CancellationToken ct)
    {
        var resultado = await actualizarVariante.HandleAsync(
            new ActualizarVarianteCommand(
                id, varianteId, request.Nombre, request.Sku, request.Precio, request.Costo, request.StockMinimo, request.Activa,
                request.ActualizarCosto),
            ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Movimientos de la variante, del más nuevo al más viejo.</summary>
    [HttpGet("{id:guid}/variantes/{varianteId:guid}/movimientos")]
    [Authorize(Policy = Politicas.ProductosVer)]
    public async Task<ActionResult<PagedResult<MovimientoDto>>> Movimientos(
        Guid id,
        Guid varianteId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        var resultado = await listarMovimientos.HandleAsync(id, varianteId, new PageRequest(page, pageSize), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Registra un movimiento de stock y devuelve la ficha (201). 409 stock_insuficiente si dejaría el stock negativo.</summary>
    [HttpPost("{id:guid}/variantes/{varianteId:guid}/movimientos")]
    [Authorize(Policy = Politicas.ProductosStock)]
    public async Task<ActionResult<ProductoDto>> RegistrarMovimiento(
        Guid id, Guid varianteId, RegistrarMovimientoRequest request, CancellationToken ct)
    {
        var resultado = await registrarMovimiento.HandleAsync(
            new RegistrarMovimientoCommand(id, varianteId, request.Tipo, request.Cantidad, request.Motivo, request.CostoUnitario),
            ct);
        return resultado.EsExitoso
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>Sube una foto (JPG, PNG o WebP, hasta 10 MB; hasta 6 por accesorio). La primera es la portada.</summary>
    [HttpPost("{id:guid}/fotos")]
    [Authorize(Policy = Politicas.ProductosGestionar)]
    [RequestSizeLimit(FotoProducto.TamanoMaximoBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = FotoProducto.TamanoMaximoBytes + 1024 * 1024)]
    public async Task<ActionResult<FotoProductoDto>> AgregarFoto(Guid id, IFormFile? foto, CancellationToken ct)
    {
        if (foto is null)
        {
            return new Error(TipoError.Validacion, "foto_obligatoria", "Elegí una foto.").ToProblem();
        }

        await using var contenido = foto.OpenReadStream();
        var resultado = await agregarFoto.HandleAsync(id, contenido, foto.Length, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("{id:guid}/fotos")]
    [Authorize(Policy = Politicas.ProductosVer)]
    public async Task<ActionResult<IReadOnlyList<FotoProductoDto>>> Fotos(Guid id, CancellationToken ct)
    {
        var resultado = await listarFotos.HandleAsync(id, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    [HttpGet("{id:guid}/fotos/{fotoId:guid}")]
    [Authorize(Policy = Politicas.ProductosVer)]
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

    /// <summary>Quita una foto (queda registrado). Un accesorio publicado no puede quedarse sin fotos.</summary>
    [HttpDelete("{id:guid}/fotos/{fotoId:guid}")]
    [Authorize(Policy = Politicas.ProductosGestionar)]
    public async Task<IActionResult> EliminarFoto(Guid id, Guid fotoId, CancellationToken ct)
    {
        var resultado = await eliminarFoto.HandleAsync(id, fotoId, ct);
        return resultado.EsExitoso ? NoContent() : resultado.Error!.ToProblem();
    }

    /// <summary>Reordena las fotos (todas, una vez cada una; si no, 400 orden_de_fotos_invalido). Queda registrado.</summary>
    [HttpPut("{id:guid}/fotos/orden")]
    [Authorize(Policy = Politicas.ProductosGestionar)]
    public async Task<ActionResult<IReadOnlyList<FotoProductoDto>>> ReordenarFotos(
        Guid id, [FromBody] ReordenarFotosProductoRequest? request, CancellationToken ct)
    {
        var resultado = await reordenarFotos.HandleAsync(id, request?.FotoIds, ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    private static DatosProductoPedido Datos(ProductoRequest request) =>
        new(request.Tipo, request.Nombre, request.Marca, request.Descripcion, request.ModelosCompatibles);
}
