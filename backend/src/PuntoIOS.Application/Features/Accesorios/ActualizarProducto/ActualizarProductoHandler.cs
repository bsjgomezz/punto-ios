using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.Accesorios.ActualizarProducto;

public sealed record ActualizarProductoCommand(Guid ProductoId, DatosProductoPedido Datos);

/// <summary>
/// Edita los datos del producto (reemplazo total) y registra qué cambió. No se puede con el producto archivado (409
/// <c>producto_no_editable</c>). Corre con el producto bloqueado.
/// </summary>
public sealed class ActualizarProductoHandler(
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<ProductoDto>> HandleAsync(ActualizarProductoCommand comando, CancellationToken ct) =>
        productos.EjecutarConProductoBloqueadoAsync(comando.ProductoId, token => ActualizarAsync(comando, token), ct);

    private async Task<Resultado<ProductoDto>> ActualizarAsync(ActualizarProductoCommand comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (!producto.EsEditable)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.NoEditable(producto.Estado));
        }

        if (AccesorioValidacion.ValidarProducto(comando.Datos) is { } error)
        {
            return Resultado<ProductoDto>.Falla(error);
        }

        var cambios = producto.Actualizar(comando.Datos.ADominio());
        if (cambios.Count > 0)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Producto,
                producto.Id,
                AccionesAuditadas.Editado,
                usuarioActual.GetCurrentUser()?.UsuarioId,
                reloj.GetUtcNow(),
                cambios));
        }

        // Se guarda siempre: también el texto de búsqueda recalculado (sin cambios no hay nada pendiente y no escribe).
        await productos.GuardarCambiosAsync(ct);

        return Resultado<ProductoDto>.Ok(await FichaDeProducto.ArmarAsync(productos, producto, usuarioActual, ct));
    }
}
