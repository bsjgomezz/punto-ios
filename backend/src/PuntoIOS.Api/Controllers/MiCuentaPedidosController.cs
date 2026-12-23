using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PuntoIOS.Api.Authentication;
using PuntoIOS.Api.MiCuenta;
using PuntoIOS.Api.Pedidos;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Carrito;
using PuntoIOS.Application.Features.Pedidos.CrearPedido;
using PuntoIOS.Application.Features.Pedidos.MisPedidos;
using PuntoIOS.Application.Features.Pedidos.Transferencias;

namespace PuntoIOS.Api.Controllers;

/// <summary>Una variante del carrito y su cantidad (en el <c>PUT</c>, 0 = quitar).</summary>
public sealed record ItemDeCarritoRequest(Guid? VarianteId, int? Cantidad);

/// <summary>
/// Carrito: hasta 20 líneas entre variantes y celulares (lo que sobra se descarta), cantidades de 1 a 10 (se recortan).
/// <c>Celulares</c>: ids de celulares en venta; sin mandarlo, los guardados en la cuenta no se tocan.
/// </summary>
public sealed record CarritoRequest(List<ItemDeCarritoRequest>? Items, List<Guid>? Celulares = null)
{
    public IReadOnlyList<ItemDeCarritoPedido> ADominio() =>
        (Items ?? []).Where(i => i is not null).Select(i => new ItemDeCarritoPedido(i.VarianteId, i.Cantidad)).ToList();
}

/// <summary>
/// Pedido nuevo desde el carrito. <c>Entrega</c>: retiro o envio. <c>Direccion</c>: obligatoria con envío (5 a 200).
/// <c>Nota</c>: opcional (hasta 500). <c>TotalVisto</c>: el total del carrito que vio el cliente, en pesos.
/// <c>FormaDePago</c>: whatsapp (por defecto) o transferencia. <c>CelularesVistos</c>: los ids de los celulares que mostraba
/// la pantalla al confirmar; tienen que ser los del carrito guardado.
/// </summary>
public sealed record CrearPedidoRequest(
    string? Entrega,
    string? Direccion = null,
    string? Nota = null,
    decimal? TotalVisto = null,
    string? FormaDePago = null,
    List<Guid>? CelularesVistos = null);

/// <summary>Motivo opcional de la cancelación (hasta 200 caracteres).</summary>
public sealed record CancelarPedidoRequest(string? Motivo = null);

/// <summary>
/// Carrito y compras de la cuenta de cliente (S23.10), en <c>/api/v1/mi-cuenta</c> como el resto de "Mi cuenta": política
/// <see cref="Politicas.SesionValida"/> y siempre sobre la cuenta del uid del token (sin cuenta de cliente, 404
/// <c>cuenta_inexistente</c>). Crear pedidos tiene su propio límite por IP (sección <c>Pedidos</c>, 10 por minuto);
/// cancelar y subir el comprobante comparten el de las escrituras de "Mi cuenta". Ambos responden 429 <c>demasiadas_consultas</c>.
/// </summary>
[ApiController]
[Authorize(Policy = Politicas.SesionValida)]
[Route("api/v1/mi-cuenta")]
public sealed class MiCuentaPedidosController(
    ObtenerCarritoHandler obtenerCarrito,
    ReemplazarCarritoHandler reemplazarCarrito,
    FusionarCarritoHandler fusionarCarrito,
    ListarMisPedidosHandler listarPedidos,
    ObtenerMiPedidoHandler obtenerPedido,
    CrearPedidoHandler crearPedido,
    CancelarMiPedidoHandler cancelarPedido,
    ObtenerOpcionesDePagoHandler obtenerOpcionesDePago,
    InformarPagoHandler informarPago,
    ObtenerMiComprobanteHandler obtenerComprobante,
    ObtenerFotoDeMiCelularHandler obtenerFotoDeCelular)
    : ControllerBase
{
    /// <summary>
    /// Tope del formulario del comprobante, por encima de los 10 MB que admite el caso de uso para que un archivo grande
    /// responda <c>comprobante_muy_grande</c> (como la foto de perfil).
    /// </summary>
    private const long MaximoDelFormularioDelComprobante = (16 + 1) * 1024 * 1024;

    /// <summary>Carrito guardado con los precios y los problemas actuales.</summary>
    [HttpGet("carrito")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<CarritoDto>> Carrito(CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await obtenerCarrito.HandleAsync(uid, ct));
    }

    /// <summary>
    /// Reemplaza todo el carrito (cantidad 0 = quitar). Ignora las variantes que no existen. <c>celulares</c>: sin mandarlo no
    /// los toca; vacío los quita.
    /// </summary>
    [HttpPut("carrito")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<CarritoDto>> ReemplazarCarrito(CarritoRequest? request, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await reemplazarCarrito.HandleAsync(uid, request?.ADominio(), request?.Celulares, ct));
    }

    /// <summary>
    /// Suma el carrito del navegador al guardado (al iniciar sesión), con los topes de 10 por variante y 20 líneas. Los
    /// celulares se unen.
    /// </summary>
    [HttpPost("carrito/fusionar")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<CarritoDto>> FusionarCarrito(CarritoRequest? request, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await fusionarCarrito.HandleAsync(uid, request?.ADominio(), request?.Celulares, ct));
    }

    /// <summary>Cómo se puede pagar un pedido: la transferencia, solo si el local cargó sus datos bancarios.</summary>
    [HttpGet("opciones-de-pago")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<OpcionesDePagoDto>> OpcionesDePago(CancellationToken ct) =>
        Responder(await obtenerOpcionesDePago.HandleAsync(ct));

    /// <summary>"Mis compras": los pedidos de la cuenta, el más nuevo primero.</summary>
    [HttpGet("pedidos")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PagedResult<PedidoResumenDto>>> Pedidos(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await listarPedidos.HandleAsync(uid, new PageRequest(page, pageSize), ct);
        return resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
    }

    /// <summary>Un pedido de la cuenta. 404 <c>pedido_inexistente</c> si no existe o no es suyo.</summary>
    [HttpGet("pedidos/{id:guid}")]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PedidoDto>> Pedido(Guid id, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await obtenerPedido.HandleAsync(uid, id, ct));
    }

    /// <summary>
    /// Pasa el carrito a pedido: 201 con el pedido. 400 <c>entrega_invalida</c> / <c>direccion_invalida</c> /
    /// <c>nota_invalida</c> / <c>total_invalido</c> / <c>forma_de_pago_invalida</c>; 409
    /// <c>transferencia_no_disponible</c>, <c>perfil_incompleto</c> (con <c>campos</c>), <c>carrito_vacio</c>,
    /// <c>demasiados_pedidos</c>, <c>carrito_desactualizado</c>, <c>demasiados_celulares</c> (con <c>maximo</c>),
    /// <c>celulares_no_disponibles</c> (con <c>celulares</c>), <c>sin_stock_suficiente</c> (con <c>items</c>) o
    /// <c>precios_cambiaron</c>. Con un iPhone, 403 <c>email_sin_confirmar</c> si el token no trae el email verificado (uno
    /// de antes de confirmarlo no alcanza: hay que renovarlo). 429 <c>demasiadas_consultas</c>, o <c>demasiados_pedidos_de_celulares</c> por el tope diario.
    /// </summary>
    [HttpPost("pedidos")]
    [EnableRateLimiting(LimitesDePedidos.Creacion)]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PedidoDto>> CrearPedido(CrearPedidoRequest? request, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await crearPedido.HandleAsync(
            new CrearPedidoCommand(
                uid,
                request?.Entrega,
                request?.Direccion,
                request?.Nota,
                request?.TotalVisto,
                request?.FormaDePago,
                request?.CelularesVistos,
                DireccionDelCliente.Clave(HttpContext),
                FirebaseClaims.Leer(User)?.EmailVerified == true),
            ct);
        return resultado.EsExitoso
            ? CreatedAtAction(nameof(Pedido), new { id = resultado.Valor!.Id }, resultado.Valor)
            : resultado.Error!.ToProblem();
    }

    /// <summary>
    /// Sube el comprobante de la transferencia (campo <c>archivo</c>; JPG, PNG, WebP o PDF hasta 10 MB) y el pago queda
    /// informado. 400 <c>comprobante_invalido</c> / <c>comprobante_muy_grande</c>; 404 <c>pedido_inexistente</c>; 409
    /// <c>transferencia_no_disponible</c>, <c>pedido_vencido</c>, <c>demasiados_comprobantes</c> o
    /// <c>pago_no_admite_comprobante</c>.
    /// </summary>
    [HttpPost("pedidos/{id:guid}/comprobante")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    [RequestSizeLimit(MaximoDelFormularioDelComprobante)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximoDelFormularioDelComprobante)]
    public async Task<ActionResult<PedidoDto>> SubirComprobante(Guid id, IFormFile? archivo, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        if (archivo is null)
        {
            return new Error(TipoError.Validacion, PedidosErrores.ComprobanteInvalido, "Elegí el comprobante.").ToProblem();
        }

        await using var contenido = archivo.OpenReadStream();
        return Responder(await informarPago.HandleAsync(uid, id, contenido, archivo.Length, ct));
    }

    /// <summary>
    /// Un comprobante del pedido, con su tipo de contenido. 404 <c>comprobante_inexistente</c> uniforme, también si el
    /// pedido es ajeno.
    /// </summary>
    [HttpGet("pedidos/{id:guid}/comprobantes/{comprobanteId:guid}")]
    public async Task<IActionResult> Comprobante(Guid id, Guid comprobanteId, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await obtenerComprobante.HandleAsync(uid, id, comprobanteId, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
    }

    /// <summary>
    /// La foto de un celular del pedido, también si el equipo ya no está en la tienda. 404 <c>foto_inexistente</c> uniforme,
    /// también si el pedido es ajeno.
    /// </summary>
    [HttpGet("pedidos/{id:guid}/celulares/{celularId:guid}/foto")]
    public async Task<IActionResult> FotoDeCelular(Guid id, Guid celularId, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        var resultado = await obtenerFotoDeCelular.HandleAsync(uid, id, celularId, ct);
        if (!resultado.EsExitoso)
        {
            return resultado.Error!.ToProblem();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
    }

    /// <summary>
    /// Cancela un pedido pendiente y libera la reserva. 409 <c>transicion_invalida</c> si ya no está pendiente o
    /// <c>pago_en_curso</c> si el pago está informado o pagado.
    /// </summary>
    [HttpPost("pedidos/{id:guid}/cancelar")]
    [EnableRateLimiting(LimitesDeMiCuenta.Escrituras)]
    [EncabezadosDelPortal]
    public async Task<ActionResult<PedidoDto>> CancelarPedido(Guid id, CancelarPedidoRequest? request, CancellationToken ct)
    {
        if (Uid() is not { } uid)
        {
            return Unauthorized();
        }

        return Responder(await cancelarPedido.HandleAsync(uid, id, request?.Motivo, ct));
    }

    private string? Uid() => FirebaseClaims.Leer(User)?.Uid;

    private ActionResult<T> Responder<T>(Resultado<T> resultado) =>
        resultado.EsExitoso ? Ok(resultado.Valor) : resultado.Error!.ToProblem();
}
