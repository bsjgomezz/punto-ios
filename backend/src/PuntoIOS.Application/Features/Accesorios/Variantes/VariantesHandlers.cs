using System.Globalization;
using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.Accesorios.Variantes;

/// <param name="StockInicial">Mayor a cero: se registra un movimiento "ingreso" con motivo "Stock inicial".</param>
public sealed record AgregarVarianteCommand(
    Guid ProductoId,
    string? Nombre,
    string? Sku,
    decimal? Precio,
    decimal? Costo,
    int? StockMinimo,
    int? StockInicial);

/// <param name="Sku">Null o vacío: queda el SKU actual.</param>
/// <param name="Precio">Cambiarlo exige precios.definir (403 <c>precio_no_permitido</c>); sin el permiso, null deja el que está.</param>
/// <param name="Costo">
/// Solo se aplica con accesorios.ver_costos (repuestos.ver_costos en un repuesto); sin el permiso, el costo queda como está.
/// </param>
/// <param name="StockMinimo">Null: queda el actual. Mandarlo exige accesorios.stock_minimo.</param>
/// <param name="Activa">Null: queda como está.</param>
/// <param name="ActualizarCosto">
/// Falso: la persona no tocó el costo y queda el que hay ahora, aunque <paramref name="Costo"/> venga con otro (una compra pudo
/// haberlo cambiado mientras la pantalla estaba abierta).
/// </param>
public sealed record ActualizarVarianteCommand(
    Guid ProductoId,
    Guid VarianteId,
    string? Nombre,
    string? Sku,
    decimal? Precio,
    decimal? Costo,
    int? StockMinimo,
    bool? Activa,
    bool ActualizarCosto = true);

/// <summary>
/// Agrega una variante al producto. El SKU es opcional: si falta se genera <c>ACC-</c> + 6 dígitos de una secuencia; si
/// viene, tiene que ser único en el local (409 <c>sku_duplicado</c>). El nombre es único dentro del producto sin
/// distinguir mayúsculas (409 <c>variante_duplicada</c>). Exige precios.definir (403 <c>precio_no_permitido</c>), el permiso de gestión del tipo del producto (S29b); cargar
/// el costo exige accesorios.ver_costos o, en un repuesto, repuestos.ver_costos (403 <c>sin_permiso_costos</c>); el stock
/// mínimo, accesorios.stock_minimo (403 <c>sin_permiso_stock_minimo</c>; sin mandarlo queda en 0). Con <c>StockInicial</c> &gt; 0 registra un ingreso "Stock inicial" (el stock nunca se
/// escribe a mano). No se puede con el producto archivado. Corre con el producto bloqueado. Devuelve la ficha.
/// </summary>
public sealed class AgregarVarianteHandler(
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    /// <summary>Intentos de generar un SKU libre (solo choca si alguien cargó a mano uno con el formato generado).</summary>
    private const int IntentosDeSkuGenerado = 5;

    public async Task<Resultado<ProductoDto>> HandleAsync(AgregarVarianteCommand comando, CancellationToken ct)
    {
        if (AccesorioValidacion.ValidarVariante(
                comando.Nombre,
                comando.Sku,
                comando.Precio,
                comando.Costo,
                comando.StockMinimo,
                exigirPrecio: ReglaDePrecios.PuedeDefinir(usuarioActual))
            is { } error)
        {
            return Resultado<ProductoDto>.Falla(error);
        }

        if (comando.StockInicial is < 0 or > MovimientoDeStock.CantidadMaxima)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.Invalido(
                "stock_inicial_invalido", $"El stock inicial va de 0 a {MovimientoDeStock.CantidadMaxima}."));
        }

        try
        {
            return await productos.EjecutarConProductoBloqueadoAsync(comando.ProductoId, token => AgregarAsync(comando, token), ct);
        }
        catch (ConflictoDeSkuException)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.SkuDuplicado());
        }
    }

    private async Task<Resultado<ProductoDto>> AgregarAsync(AgregarVarianteCommand comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.Gestionar) is { } prohibido)
        {
            return Resultado<ProductoDto>.Falla(prohibido);
        }

        if (comando.Costo is not null && !FichaDeProducto.PuedeVerCostos(usuarioActual, producto))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.SinPermisoCostos(producto.Tipo));
        }

        if (comando.StockMinimo is not null && !FichaDeProducto.PuedeConfigurarStockMinimo(usuarioActual))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.SinPermisoStockMinimo());
        }

        if (!producto.EsEditable)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.NoEditable(producto.Estado));
        }

        // Una variante siempre tiene precio: quien no los pone no la puede crear.
        if (!ReglaDePrecios.PuedeDefinir(usuarioActual))
        {
            return Resultado<ProductoDto>.Falla(ReglaDePrecios.NoPermitido());
        }

        var existentes = await productos.ListarVariantesAsync(producto.Id, ct);
        if (existentes.Count >= Producto.MaximoVariantes)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.MaximoVariantes());
        }

        var nombre = VarianteDeProducto.NormalizarNombre(comando.Nombre)!;
        if (existentes.Any(v => string.Equals(v.Nombre, nombre, StringComparison.OrdinalIgnoreCase)))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.VarianteDuplicada());
        }

        string sku;
        if (VarianteDeProducto.NormalizarSku(comando.Sku) is { } pedido)
        {
            if (await productos.ExisteSkuAsync(pedido, null, ct))
            {
                return Resultado<ProductoDto>.Falla(AccesorioValidacion.SkuDuplicado());
            }

            sku = pedido;
        }
        else if (await GenerarSkuAsync(ct) is { } generado)
        {
            sku = generado;
        }
        else
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.SkuDuplicado());
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var variante = VarianteDeProducto.Crear(
            local.LocalId, producto.Id, nombre, sku, comando.Precio!.Value, comando.Costo, comando.StockMinimo ?? 0, ahora);
        productos.AgregarVariante(variante);

        var cambios = new List<CambioDeCampo>
        {
            new("variante", null, variante.Id.ToString()),
            new("nombre", null, variante.Nombre),
            new("sku", null, variante.Sku),
            new("precio", null, VarianteDeProducto.FormatearMonto(variante.Precio)),
            new("stock_minimo", null, Entero(variante.StockMinimo)),
        };
        if (variante.Costo is { } costo)
        {
            cambios.Add(new CambioDeCampo("costo", null, VarianteDeProducto.FormatearMonto(costo)));
        }

        if (comando.StockInicial is { } inicial && inicial > 0)
        {
            var registrado = variante.RegistrarMovimiento(
                TiposDeMovimientoDeStock.Ingreso, inicial, MovimientoDeStock.MotivoStockInicial, null, usuarioId, ahora);
            productos.AgregarMovimiento(registrado.Movimiento);
            cambios.Add(new CambioDeCampo("stock", "0", Entero(variante.StockActual)));
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId, EntidadesAuditadas.Producto, producto.Id, AccionesAuditadas.VarianteAgregada, usuarioId, ahora, cambios));
        await productos.GuardarCambiosAsync(ct);

        return Resultado<ProductoDto>.Ok(await FichaDeProducto.ArmarAsync(productos, producto, usuarioActual, ct));
    }

    /// <summary>SKU generado que no esté en uso, o null si tras varios intentos todos estaban tomados.</summary>
    private async Task<string?> GenerarSkuAsync(CancellationToken ct)
    {
        for (var intento = 0; intento < IntentosDeSkuGenerado; intento++)
        {
            var sku = VarianteDeProducto.SkuGenerado(await productos.ReservarNumeroSkuAsync(ct));
            if (!await productos.ExisteSkuAsync(sku, null, ct))
            {
                return sku;
            }
        }

        return null;
    }

    private static string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Edita una variante (nunca su stock: el stock solo cambia con movimientos). El nombre sigue siendo único en el producto
/// y el SKU en el local. Exige el permiso de gestión del tipo del producto (S29b). Sin accesorios.ver_costos
/// (repuestos.ver_costos en un repuesto) el costo queda como está, y mandar uno da 403 <c>sin_permiso_costos</c>. Un producto publicado no puede quedarse sin variantes activas (409 <c>faltan_variantes</c>).
/// No se puede con el producto archivado. Corre con el producto y la variante bloqueados (así no se cruza con un
/// movimiento de stock). Devuelve la ficha.
/// </summary>
public sealed class ActualizarVarianteHandler(
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ProductoDto>> HandleAsync(ActualizarVarianteCommand comando, CancellationToken ct)
    {
        if (AccesorioValidacion.ValidarVariante(
                comando.Nombre,
                comando.Sku,
                comando.Precio,
                comando.Costo,
                comando.StockMinimo,
                exigirPrecio: ReglaDePrecios.PuedeDefinir(usuarioActual))
            is { } error)
        {
            return Resultado<ProductoDto>.Falla(error);
        }

        try
        {
            return await productos.EjecutarConProductoBloqueadoAsync(
                comando.ProductoId, token => ActualizarAsync(comando, token), ct);
        }
        catch (ConflictoDeSkuException)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.SkuDuplicado());
        }
    }

    private async Task<Resultado<ProductoDto>> ActualizarAsync(ActualizarVarianteCommand comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.Gestionar) is { } prohibido)
        {
            return Resultado<ProductoDto>.Falla(prohibido);
        }

        var verCostos = FichaDeProducto.PuedeVerCostos(usuarioActual, producto);
        if (comando.Costo is not null && !verCostos)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.SinPermisoCostos(producto.Tipo));
        }

        if (comando.StockMinimo is not null && !FichaDeProducto.PuedeConfigurarStockMinimo(usuarioActual))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.SinPermisoStockMinimo());
        }

        await productos.BloquearVarianteAsync(comando.VarianteId, ct);
        var variante = await productos.ObtenerVarianteAsync(producto.Id, comando.VarianteId, ct);
        if (variante is null)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.VarianteInexistente());
        }

        if (ReglaDePrecios.Exigir(usuarioActual, comando.Precio, variante.Precio, ("varianteId", variante.Id)) is { } sinPermiso)
        {
            return Resultado<ProductoDto>.Falla(sinPermiso);
        }

        if (!producto.EsEditable)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.NoEditable(producto.Estado));
        }

        var variantes = await productos.ListarVariantesAsync(producto.Id, ct);
        var otras = variantes.Where(v => v.Id != variante.Id).ToList();
        var nombre = VarianteDeProducto.NormalizarNombre(comando.Nombre)!;
        if (otras.Any(v => string.Equals(v.Nombre, nombre, StringComparison.OrdinalIgnoreCase)))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.VarianteDuplicada());
        }

        var sku = VarianteDeProducto.NormalizarSku(comando.Sku) ?? variante.Sku;
        if (sku != variante.Sku && await productos.ExisteSkuAsync(sku, variante.Id, ct))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.SkuDuplicado());
        }

        var activa = comando.Activa ?? variante.Activa;
        if (variante.Activa && !activa && !producto.PuedeQuedarSinVariantesActivas && !otras.Any(v => v.Activa))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.UltimaVarianteActiva());
        }

        var cambios = variante.Actualizar(
            nombre,
            sku,
            comando.Precio ?? variante.Precio,
            actualizarCosto: verCostos && comando.ActualizarCosto,
            comando.Costo,
            comando.StockMinimo ?? variante.StockMinimo,
            activa);
        if (cambios.Count > 0)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Producto,
                producto.Id,
                AccionesAuditadas.VarianteEditada,
                usuarioActual.GetCurrentUser()?.UsuarioId,
                reloj.GetUtcNow(),
                [new CambioDeCampo("variante", null, variante.Id.ToString()), .. cambios]));
        }

        await productos.GuardarCambiosAsync(ct);

        return Resultado<ProductoDto>.Ok(FichaDeProducto.Desde(
            producto, await productos.ListarFotosAsync(producto.Id, ct), variantes, usuarioActual));
    }
}
