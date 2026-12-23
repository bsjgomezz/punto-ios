using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.Accesorios.Stock;

/// <summary>Movimiento pedido: <c>Tipo</c> ingreso, ajuste_positivo, ajuste_negativo o devolucion (venta no, todavía).</summary>
public sealed record RegistrarMovimientoCommand(
    Guid ProductoId,
    Guid VarianteId,
    string? Tipo,
    int? Cantidad,
    string? Motivo,
    decimal? CostoUnitario);

/// <summary>
/// Registra un movimiento de stock de una variante: la única forma de cambiar su stock. Corre en una transacción con la
/// fila de la variante bloqueada (<c>FOR NO KEY UPDATE</c>), así dos movimientos simultáneos se atienden de a uno y el stock
/// nunca queda negativo (409 <c>stock_insuficiente</c>) ni, si resta, por debajo de lo reservado en pedidos de la tienda
/// (409 <c>stock_reservado</c>, S23.10). Los ajustes exigen motivo (3 a 200 caracteres); el costo
/// unitario solo va en un ingreso y exige accesorios.ver_costos (403 <c>sin_permiso_costos</c>). Si la variante cruza
/// hacia abajo su mínimo, avisa a quienes gestionan accesorios (una vez por cruce). Queda registrado. Devuelve la ficha.
/// En un repuesto (S29b) mover stock exige repuestos.gestionar (accesorios.stock no alcanza) y el costo unitario
/// repuestos.ver_costos; en cualquier otro tipo, accesorios.stock (403 <c>sin_permiso_repuestos</c> /
/// <c>sin_permiso_accesorios</c>).
/// </summary>
public sealed class RegistrarMovimientoHandler(
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    NotificadorDeStockBajo notificador,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ProductoDto>> HandleAsync(RegistrarMovimientoCommand comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.Tipo) || !TiposDeMovimientoDeStock.Manuales.Contains(comando.Tipo))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.Invalido(
                "tipo_invalido", "Elegí el tipo de movimiento: ingreso, ajuste positivo, ajuste negativo o devolución."));
        }

        var tipo = comando.Tipo;
        if (comando.Cantidad is not { } cantidad || !MovimientoDeStock.CantidadEsValida(cantidad))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.Invalido(
                "cantidad_invalida", $"La cantidad va de 1 a {MovimientoDeStock.CantidadMaxima}."));
        }

        if (!MovimientoDeStock.MotivoEsValido(tipo, comando.Motivo))
        {
            return Resultado<ProductoDto>.Falla(string.IsNullOrWhiteSpace(comando.Motivo)
                ? AccesorioValidacion.Invalido("motivo_obligatorio", "Escribí el motivo del ajuste.")
                : AccesorioValidacion.Invalido(
                    "motivo_invalido",
                    $"El motivo tiene que tener entre {MovimientoDeStock.LargoMinimoMotivo} y {MovimientoDeStock.LargoMaximoMotivo} caracteres."));
        }

        if (!MovimientoDeStock.CostoUnitarioEsValido(tipo, comando.CostoUnitario))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.Invalido(
                "costo_unitario_invalido",
                "El costo unitario solo va en un ingreso; no puede ser negativo y admite hasta 2 decimales."));
        }

        return await productos.EjecutarConVarianteBloqueadaAsync(
            comando.VarianteId, token => RegistrarAsync(comando, tipo, cantidad, token), ct);
    }

    private async Task<Resultado<ProductoDto>> RegistrarAsync(
        RegistrarMovimientoCommand comando, string tipo, int cantidad, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.MoverStock) is { } prohibido)
        {
            return Resultado<ProductoDto>.Falla(prohibido);
        }

        if (comando.CostoUnitario is not null && !FichaDeProducto.PuedeVerCostos(usuarioActual, producto))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.SinPermisoCostos(producto.Tipo));
        }

        var variante = await productos.ObtenerVarianteAsync(producto.Id, comando.VarianteId, ct);
        if (variante is null)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.VarianteInexistente());
        }

        if (!variante.AdmiteMovimiento(tipo, cantidad))
        {
            return Resultado<ProductoDto>.Falla(TiposDeMovimientoDeStock.Resta(tipo)
                ? AccesorioValidacion.StockInsuficiente(variante.StockActual)
                : AccesorioValidacion.Invalido(
                    "cantidad_invalida", $"El stock de una variante no puede superar {VarianteDeProducto.StockMaximo}."));
        }

        if (!variante.RespetaReservas(tipo, cantidad))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.StockReservado(variante.StockReservado));
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var anterior = variante.StockActual;
        var registrado = variante.RegistrarMovimiento(tipo, cantidad, comando.Motivo, comando.CostoUnitario, usuarioId, ahora);
        productos.AgregarMovimiento(registrado.Movimiento);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Producto,
            producto.Id,
            AccionesAuditadas.StockMovido,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("variante", null, variante.Id.ToString()),
                new CambioDeCampo("movimiento", null, tipo),
                new CambioDeCampo("cantidad", null, cantidad.ToString(CultureInfo.InvariantCulture)),
                new CambioDeCampo(
                    "stock",
                    anterior.ToString(CultureInfo.InvariantCulture),
                    variante.StockActual.ToString(CultureInfo.InvariantCulture)),
            ]));

        if (registrado.AvisarStockBajo)
        {
            await notificador.StockBajoAsync(producto, variante, ahora, ct);
        }

        await productos.GuardarCambiosAsync(ct);

        return Resultado<ProductoDto>.Ok(await FichaDeProducto.ArmarAsync(productos, producto, usuarioActual, ct));
    }
}

/// <summary>
/// Movimientos de una variante, del más nuevo al más viejo; el costo unitario solo con accesorios.ver_costos
/// (repuestos.ver_costos en un repuesto). Mismo acceso por sección y tipo que la ficha (<see cref="ConsultarProductos.ObtenerProductoHandler"/>).
/// </summary>
public sealed class ListarMovimientosHandler(
    IProductoRepositorio productos,
    IDirectorioDeUsuarios directorio,
    ICurrentUserAccessor usuarioActual)
{
    public Task<Resultado<PagedResult<MovimientoDto>>> HandleAsync(
        Guid productoId, Guid varianteId, PageRequest pagina, CancellationToken ct) =>
        HandleAsync(productoId, varianteId, pagina, SeccionDeProductos.Accesorios, ct);

    public async Task<Resultado<PagedResult<MovimientoDto>>> HandleAsync(
        Guid productoId, Guid varianteId, PageRequest pagina, SeccionDeProductos seccion, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(productoId, ct);
        if (producto is null || !AccesoPorTipo.EsDeLaSeccion(producto.Tipo, seccion))
        {
            return Resultado<PagedResult<MovimientoDto>>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.Ver) is { } prohibido)
        {
            return Resultado<PagedResult<MovimientoDto>>.Falla(prohibido);
        }

        if (await productos.ObtenerVarianteAsync(productoId, varianteId, ct) is null)
        {
            return Resultado<PagedResult<MovimientoDto>>.Falla(AccesorioValidacion.VarianteInexistente());
        }

        var movimientos = await productos.ListarMovimientosAsync(varianteId, pagina, ct);
        var usuarios = movimientos.Items.Where(m => m.UsuarioId is not null).Select(m => m.UsuarioId!.Value).Distinct().ToList();
        var nombres = usuarios.Count == 0
            ? new Dictionary<Guid, string>()
            : await directorio.ObtenerNombresAsync(usuarios, ct);
        var verCostos = FichaDeProducto.PuedeVerCostos(usuarioActual, producto);

        return Resultado<PagedResult<MovimientoDto>>.Ok(new PagedResult<MovimientoDto>(
            movimientos.Items.Select(m => MovimientoDto.Desde(m, nombres, verCostos)).ToList(),
            movimientos.Page,
            movimientos.PageSize,
            movimientos.TotalCount));
    }
}
